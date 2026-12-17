using System.Text.Json;

namespace Chatbot.Services;

/// <summary>Yerel ayarlar (ayarlar.json). Kişisel ayar içerebileceği için depoya yüklenmez (.gitignore).</summary>
public class Ayarlar
{
    /// <summary>Ollama sunucusunun adresi. Boşsa http://localhost:11434 kullanılır.</summary>
    public string OllamaAdresi { get; set; }

    /// <summary>Açılışta seçili gelecek model (ör. "llama3.1"). Boşsa listedeki ilk model seçilir.</summary>
    public string VarsayilanModel { get; set; }
}

/// <summary>ayarlar.json dosyasını uygulama klasöründen okur; dosya yoksa varsayılanlar kullanılır.</summary>
public static class AyarDeposu
{
    public static string DosyaYolu => Path.Combine(AppContext.BaseDirectory, "ayarlar.json");

    public static Ayarlar Yukle(out string uyari)
    {
        uyari = null;
        if (!File.Exists(DosyaYolu))
            return new Ayarlar();

        try
        {
            return JsonSerializer.Deserialize<Ayarlar>(File.ReadAllText(DosyaYolu)) ?? new Ayarlar();
        }
        catch (Exception ex) when (ex is JsonException || ex is IOException || ex is UnauthorizedAccessException)
        {
            uyari = "ayarlar.json okunamadı, varsayılan ayarlar kullanılıyor: " + ex.Message;
            return new Ayarlar();
        }
    }
}
