using System.Text.Json.Serialization;

namespace Chatbot.Models;

/// <summary>
/// Sohbetteki tek bir mesaj. Rol: "system" (bota verilen talimat), "user" (kullanıcı) veya "assistant" (bot).
/// Alan adları Ollama'nın /api/chat isteğinde beklediği adlarla (role, content) aynıdır.
/// </summary>
public class ChatMesaji
{
    public const string RolSistem = "system";
    public const string RolKullanici = "user";
    public const string RolBot = "assistant";

    public ChatMesaji() { }

    public ChatMesaji(string rol, string icerik)
    {
        Rol = rol;
        Icerik = icerik;
        Zaman = DateTime.Now;
    }

    [JsonPropertyName("role")]
    public string Rol { get; set; }

    [JsonPropertyName("content")]
    public string Icerik { get; set; }

    /// <summary>Yalnızca arayüz ve kayıt dosyası için; API'ye gönderilmez.</summary>
    [JsonPropertyName("zaman")]
    public DateTime Zaman { get; set; }
}
