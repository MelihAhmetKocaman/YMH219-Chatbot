using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Chatbot.Models;

namespace Chatbot.Services;

/// <summary>Kullanıcıya gösterilebilecek, anlaşılır mesaj taşıyan sohbet hatası.</summary>
public class ChatException : Exception
{
    public ChatException(string mesaj, Exception ic = null) : base(mesaj, ic) { }
}

/// <summary>
/// Yerel Ollama sunucusundaki bir dil modeliyle sohbeti yöneten servis.
/// - Konuşma geçmişini bir listede tutar ve her istekte modele gönderir (bağlam korunur).
/// - İstek: POST {adres}/api/chat, gövde: { model, messages[], stream }
/// - Cevap akış (stream) olarak satır satır gelir; her parça geldikçe arayüze bildirilir.
/// Form yalnızca bu sınıfın metotlarını çağırır; HTTP ve JSON ayrıntıları burada kapsüllenir.
/// </summary>
public class ChatServisi
{
    /// <summary>Modele gönderilecek en fazla geçmiş mesaj sayısı (sistem talimatı hariç).</summary>
    public const int EnFazlaBaglamMesaji = 30;

    private static readonly HttpClient Istemci = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
    private static readonly TimeSpan CevapBeklemeSuresi = TimeSpan.FromMinutes(3);

    private readonly List<ChatMesaji> _gecmis = new List<ChatMesaji>();
    private readonly string _adres;

    public ChatServisi(string ollamaAdresi = "http://localhost:11434")
    {
        _adres = string.IsNullOrWhiteSpace(ollamaAdresi) ? "http://localhost:11434" : ollamaAdresi.TrimEnd('/');
    }

    /// <summary>Kullanılacak model adı (ör. "llama3.1").</summary>
    public string Model { get; set; }

    /// <summary>Bota verilen sistem talimatı (rol). Boş olabilir.</summary>
    public string SistemTalimati { get; set; }

    public string Adres => _adres;

    /// <summary>Konuşma geçmişi (salt okunur görünüm).</summary>
    public IReadOnlyList<ChatMesaji> Gecmis => _gecmis;

    public void GecmisiTemizle() => _gecmis.Clear();

    /// <summary>Dosyadan yüklenen bir geçmişi mevcut geçmişin yerine koyar.</summary>
    public void GecmisiYukle(IEnumerable<ChatMesaji> mesajlar)
    {
        _gecmis.Clear();
        _gecmis.AddRange(mesajlar.Where(m => m.Rol == ChatMesaji.RolKullanici || m.Rol == ChatMesaji.RolBot));
    }

    /// <summary>Ollama'da yüklü modellerin adlarını getirir (GET /api/tags).</summary>
    public async Task<List<string>> ModelleriGetirAsync(CancellationToken iptal = default)
    {
        using var zamanAsimi = CancellationTokenSource.CreateLinkedTokenSource(iptal);
        zamanAsimi.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            using HttpResponseMessage cevap = await Istemci.GetAsync(_adres + "/api/tags", zamanAsimi.Token);
            cevap.EnsureSuccessStatusCode();
            using JsonDocument belge = JsonDocument.Parse(await cevap.Content.ReadAsStringAsync(zamanAsimi.Token));

            var modeller = new List<string>();
            foreach (JsonElement m in belge.RootElement.GetProperty("models").EnumerateArray())
                modeller.Add(m.GetProperty("name").GetString().Replace(":latest", ""));
            return modeller;
        }
        catch (Exception ex) when (!iptal.IsCancellationRequested)
        {
            throw HatayiCevir(ex);
        }
    }

    /// <summary>
    /// Kullanıcı mesajını geçmişe ekler, tüm geçmişle birlikte modele gönderir ve cevabı döndürür.
    /// Cevabın parçaları geldikçe <paramref name="parcaGeldi"/> ile bildirilir (yazıyormuş gibi görünür).
    /// Hata veya iptal olursa kullanıcı mesajı geçmişten geri alınır; böylece geçmiş tutarlı kalır.
    /// </summary>
    public async Task<ChatMesaji> MesajGonderAsync(string metin, Action<string> parcaGeldi, CancellationToken iptal)
    {
        if (string.IsNullOrWhiteSpace(metin))
            throw new ChatException("Boş mesaj gönderilemez.");
        if (string.IsNullOrWhiteSpace(Model))
            throw new ChatException("Lütfen bir model seçin. Model listesi boşsa Ollama'da en az bir model yüklü olmalı (ör. ollama pull llama3.1).");

        var kullaniciMesaji = new ChatMesaji(ChatMesaji.RolKullanici, metin.Trim());
        _gecmis.Add(kullaniciMesaji);

        try
        {
            string cevapMetni = await IstekGonderAsync(parcaGeldi, iptal);
            var botMesaji = new ChatMesaji(ChatMesaji.RolBot, cevapMetni);
            _gecmis.Add(botMesaji);
            return botMesaji;
        }
        catch
        {
            _gecmis.Remove(kullaniciMesaji);
            throw;
        }
    }

    private async Task<string> IstekGonderAsync(Action<string> parcaGeldi, CancellationToken iptal)
    {
        // 1) JSON gövdesi: sistem talimatı + son N mesaj (bağlam)
        var mesajlar = new List<object>();
        if (!string.IsNullOrWhiteSpace(SistemTalimati))
            mesajlar.Add(new { role = ChatMesaji.RolSistem, content = SistemTalimati });
        foreach (ChatMesaji m in _gecmis.TakeLast(EnFazlaBaglamMesaji))
            mesajlar.Add(new { role = m.Rol, content = m.Icerik });

        var govde = new { model = Model, messages = mesajlar, stream = true, think = false };
        string json = JsonSerializer.Serialize(govde);

        using var zamanAsimi = CancellationTokenSource.CreateLinkedTokenSource(iptal);
        zamanAsimi.CancelAfter(CevapBeklemeSuresi);

        try
        {
            // 2) POST isteği; ResponseHeadersRead sayesinde cevap tamamlanmadan okumaya başlanır
            using var istek = new HttpRequestMessage(HttpMethod.Post, _adres + "/api/chat")
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
            using HttpResponseMessage cevap = await Istemci.SendAsync(istek, HttpCompletionOption.ResponseHeadersRead, zamanAsimi.Token);

            if (!cevap.IsSuccessStatusCode)
                throw new ChatException(HttpHatasi(cevap.StatusCode, await cevap.Content.ReadAsStringAsync(zamanAsimi.Token)));

            // 3) Akış: her satır ayrı bir JSON nesnesi { message: { content }, done }
            var tamMetin = new StringBuilder();
            using Stream akis = await cevap.Content.ReadAsStreamAsync(zamanAsimi.Token);
            using var okuyucu = new StreamReader(akis, Encoding.UTF8);
            string satir;
            while ((satir = await okuyucu.ReadLineAsync(zamanAsimi.Token)) != null)
            {
                if (string.IsNullOrWhiteSpace(satir)) continue;
                using JsonDocument parca = JsonDocument.Parse(satir);
                JsonElement kok = parca.RootElement;

                if (kok.TryGetProperty("error", out JsonElement hata))
                    throw new ChatException("Model hata döndürdü: " + hata.GetString());

                if (kok.TryGetProperty("message", out JsonElement mesaj) &&
                    mesaj.TryGetProperty("content", out JsonElement icerik))
                {
                    string metin = icerik.GetString();
                    if (!string.IsNullOrEmpty(metin))
                    {
                        tamMetin.Append(metin);
                        parcaGeldi?.Invoke(metin); // await'ler arayüz bağlamına döndüğü için UI iş parçacığında çalışır
                    }
                }

                if (kok.TryGetProperty("done", out JsonElement bitti) && bitti.GetBoolean())
                    break;
            }

            if (tamMetin.Length == 0)
                throw new ChatException("Model boş bir cevap döndürdü. Tekrar deneyin veya başka bir model seçin.");
            return tamMetin.ToString().Trim();
        }
        catch (OperationCanceledException) when (iptal.IsCancellationRequested)
        {
            throw; // Kullanıcı "Durdur"a bastı
        }
        catch (ChatException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw HatayiCevir(ex);
        }
    }

    /// <summary>Teknik hataları kullanıcının anlayacağı Türkçe mesajlara çevirir.</summary>
    private ChatException HatayiCevir(Exception ex)
    {
        switch (ex)
        {
            case OperationCanceledException:
                return new ChatException("Model zamanında cevap vermedi (zaman aşımı). Daha kısa bir soru deneyin veya daha küçük bir model seçin.", ex);
            case HttpRequestException hre when hre.InnerException is SocketException:
                return new ChatException(
                    $"Ollama sunucusuna bağlanılamadı ({_adres}).\n\n" +
                    "Ollama çalışmıyor olabilir. Ollama uygulamasını açın veya komut satırında 'ollama serve' çalıştırın, sonra tekrar deneyin.", ex);
            case HttpRequestException hre:
                return new ChatException("Sohbet servisine erişilemedi: " + hre.Message, ex);
            case JsonException:
                return new ChatException("Servisten beklenmeyen (geçersiz JSON) bir cevap geldi.", ex);
            case IOException:
                return new ChatException("Bağlantı cevap okunurken koptu. Tekrar deneyin.", ex);
            default:
                return new ChatException("Beklenmeyen bir hata oluştu: " + ex.Message, ex);
        }
    }

    private string HttpHatasi(HttpStatusCode kod, string govde)
    {
        string ayrinti = govde;
        try
        {
            using JsonDocument belge = JsonDocument.Parse(govde);
            if (belge.RootElement.TryGetProperty("error", out JsonElement e)) ayrinti = e.GetString();
        }
        catch (JsonException) { }

        if (kod == HttpStatusCode.NotFound)
            return $"'{Model}' modeli bulunamadı. Model listesini yenileyin veya 'ollama pull {Model}' ile indirin.";
        return $"Sohbet servisi hata döndürdü (HTTP {(int)kod}).\n\nAyrıntı: {ayrinti}";
    }
}
