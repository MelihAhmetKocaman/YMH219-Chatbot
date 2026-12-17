using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Chatbot.Models;

namespace Chatbot.Services;

/// <summary>Sohbet geçmişini JSON dosyasına kaydeder ve dosyadan okur.</summary>
public static class GecmisDeposu
{
    private static readonly JsonSerializerOptions Ayarlar = new JsonSerializerOptions
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping // Türkçe karakterler okunabilir kalsın
    };

    /// <summary>Kayıt dosyasının biçimi: hangi modelle, hangi rolle konuşulduğu ve mesajlar.</summary>
    public class SohbetKaydi
    {
        public string Model { get; set; }
        public string SistemTalimati { get; set; }
        public DateTime KayitZamani { get; set; }
        public List<ChatMesaji> Mesajlar { get; set; } = new List<ChatMesaji>();
    }

    public static void Kaydet(string yol, SohbetKaydi kayit)
    {
        kayit.KayitZamani = DateTime.Now;
        File.WriteAllText(yol, JsonSerializer.Serialize(kayit, Ayarlar), new UTF8Encoding(false));
    }

    /// <summary>Dosyayı okur. Bozuk veya farklı biçimdeki dosyalar için anlaşılır hata fırlatır.</summary>
    public static SohbetKaydi Yukle(string yol)
    {
        try
        {
            SohbetKaydi kayit = JsonSerializer.Deserialize<SohbetKaydi>(File.ReadAllText(yol, Encoding.UTF8), Ayarlar);
            if (kayit?.Mesajlar == null || kayit.Mesajlar.Any(m => string.IsNullOrEmpty(m.Rol) || m.Icerik == null))
                throw new ChatException("Seçilen dosya geçerli bir sohbet kaydı değil.");
            return kayit;
        }
        catch (JsonException ex)
        {
            throw new ChatException("Seçilen dosya okunamadı (geçersiz JSON).", ex);
        }
    }
}
