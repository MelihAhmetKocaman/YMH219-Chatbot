# YMH219 – LLM ile Sohbet Botu (Chatbot)

Bilgisayarda yerel olarak çalışan bir büyük dil modeline (**Ollama**) bağlanıp kullanıcıyla sohbet eden Windows Forms
uygulaması. Konuşma geçmişi tutulur ve her istekte modele gönderilir; böylece bot önceki mesajların bağlamını hatırlar.
Cevaplar **akış (stream)** olarak geldiği için bot yazıyormuş gibi kelime kelime görünür; bu sırada arayüz donmaz.

> YMH219 Nesne Tabanlı Programlama – Ek Ödev 9 (Chatbot with LLMs)

## Kullanılan Teknolojiler

| Teknoloji | Açıklama |
|---|---|
| C# / .NET 8 | `net8.0-windows` |
| Windows Forms | Arayüz (kodla oluşturulan form, `RichTextBox` ile renkli sohbet görünümü) |
| `System.Net.Http.HttpClient` | `POST /api/chat` isteği, `GET /api/tags` (model listesi) |
| `System.Text.Json` | İstek gövdesinin hazırlanması, akıştaki JSON satırlarının çözümlenmesi, geçmişin kaydedilmesi |
| async / await | İstek beklenirken arayüz donmaz; **Durdur** ile iptal (`CancellationToken`) |
| **Ollama** | Yerel ve ücretsiz LLM sunucusu – `http://localhost:11434` |

**Ek NuGet paketi yoktur**; kullanılan tüm kütüphaneler .NET ile birlikte gelir.

### Neden Ollama (yerel model)?
- Ücretsizdir, internet ve **API anahtarı gerektirmez**. Depoya gizli bilgi konma riski yoktur.
- Konuşmalar bilgisayardan dışarı çıkmaz.
- Denendiği modeller: `qwen3.5` ve `llama3.1`. Bilgisayarda yüklü hangi model varsa uygulamadan seçilebilir.

## Kurulum ve Çalıştırma

1. **Ollama'yı kurun:** https://ollama.com/download
2. **En az bir model indirin** (komut satırında):
   ```bash
   ollama pull llama3.1
   ```
3. **Ollama'nın çalıştığından emin olun:** Ollama uygulaması açıkken sunucu çalışır. Açık değilse `ollama serve` komutunu çalıştırın.
4. **Projeyi çalıştırın:**
   ```bash
   git clone https://github.com/MelihAhmetKocaman/YMH219-Chatbot.git
   cd YMH219-Chatbot
   dotnet run --project Chatbot
   ```
   Visual Studio ile: `Chatbot.sln` dosyasını açıp **F5** ile başlatın.

Gereksinimler: Windows 10/11, .NET 8 SDK (veya daha yeni), Ollama.

### (İsteğe bağlı) Yerel ayar dosyası
`Chatbot/ayarlar.ornek.json` dosyasını kopyalayıp **`ayarlar.json`** adıyla programın çalıştığı klasöre
(`Chatbot/bin/Debug/net8.0-windows/`) koyabilirsiniz:

```json
{
  "OllamaAdresi": "http://localhost:11434",
  "VarsayilanModel": "llama3.1"
}
```

Dosya yoksa varsayılan adres kullanılır ve listedeki ilk model seçilir. `ayarlar.json` depoya yüklenmez (`.gitignore`).

## Özellikler

**Zorunlu özellikler**
- Kullanıcı mesaj yazıp gönderir (**Enter** gönderir, **Shift+Enter** yeni satır); botun cevabı sohbet alanında görünür.
- **Konuşma geçmişi** `List<ChatMesaji>` içinde tutulur ve her istekte modele gönderilir. Bot önceki mesajları hatırlar;
  örneğin adınızı söyleyip birkaç mesaj sonra sorduğunuzda doğru cevaplar.
- **Hata yönetimi.** Uygulama çökmez; sohbet alanında kırmızı bir uyarı ve mesaj kutusu gösterilir:
  - Ollama çalışmıyor / sunucuya ulaşılamıyor
  - Model bulunamadı (HTTP 404)
  - Zaman aşımı
  - Geçersiz cevap (JSON)
  - Bağlantının cevap sırasında kopması

  Hata olursa gönderilen mesaj geçmişe eklenmez ve tekrar gönderilebilmesi için yazma kutusuna geri konur.
- Sohbet mantığı ayrı bir servis sınıfında: **`ChatServisi`**. Form yalnızca `MesajGonderAsync`, `ModelleriGetirAsync`
  ve `GecmisiTemizle` gibi metotları çağırır; HTTP ve JSON ayrıntıları servistedir.

**İsteğe bağlı özellikler**
- **Bot rolü (sistem talimatı):** Genel asistan, Ders asistanı (C# / NTP), İngilizce pratik partneri, Kısa cevap modu.
- **Model seçimi:** Ollama'da yüklü modeller listelenir (`↻` ile yenilenir).
- **Geçmişi temizleme:** **Sohbeti Temizle** düğmesi veya `/temizle` komutu (`/yardim` komutları listeler).
- **Sohbeti dosyaya kaydetme ve okuma:** **Kaydet** / **Yükle** (JSON). Yüklenen sohbetin bağlamıyla devam edilir.
- **Akışlı cevap ve Durdur:** Cevap geldikçe görünür; **Durdur** ile kesilebilir (yarım cevap geçmişe eklenmez).
- **Biçimlendirme:** Cevaplardaki kod blokları eş aralıklı yazı tipiyle, `**kalın**` ifadeler kalın, maddeler `•` ile gösterilir.
- **Durum çubuğu:** Bekleme süresi ("Bot yazıyor... 3 sn") ve bağlamdaki mesaj sayısı.

## Proje Yapısı

```
YMH219-Chatbot/
├── Chatbot.sln
├── Chatbot/
│   ├── Program.cs
│   ├── MainForm.cs              # Sohbet penceresi (yalnızca arayüz)
│   ├── ayarlar.ornek.json       # Örnek yerel ayar dosyası
│   ├── Models/
│   │   ├── ChatMesaji.cs        # Rol (system/user/assistant) + içerik + zaman
│   │   └── BotRolu.cs           # Hazır sistem talimatları
│   ├── Services/
│   │   ├── ChatServisi.cs       # Ollama /api/chat isteği, bağlam yönetimi, akış, ChatException
│   │   ├── GecmisDeposu.cs      # Sohbeti JSON'a kaydetme / okuma
│   │   └── AyarDeposu.cs        # ayarlar.json okuma
│   └── Views/
│       └── MarkdownYazici.cs    # Cevaplardaki Markdown'u RichTextBox'ta biçimlendirme
└── docs/screenshots/
```

## Ekran Görüntüleri

**1. Sohbet:** "Ders asistanı" rolüyle kapsülleme sorusu ve C# örneği (kod bloğu biçimlendirilmiş)

![Sohbet](docs/screenshots/ekran1.png)

**2. Bağlamın korunması:** İlk mesajda söylenen ad, birkaç mesaj sonra soruluyor; bot hatırlıyor

![Bağlam](docs/screenshots/ekran2.png)

**3. Servise erişilemediğinde:** Uygulama çökmüyor, ne yapılacağını söyleyen bir uyarı gösteriyor; mesaj tekrar gönderilmek üzere kutuda kalıyor

![Bağlantı hatası](docs/screenshots/ekran3.png)

> Not: 3. ekran görüntüsündeki hata, `ayarlar.json` içindeki `OllamaAdresi` dinlenmeyen bir porta
> (`http://localhost:11999`) yönlendirilerek oluşturulmuştur. Ollama kapalıyken de aynı bağlantı hatası yakalanır
> ve aynı mesaj gösterilir.

## Bilinen Sınırlamalar / Geliştirme Notları

- Yerel modellerin cevap kalitesi ve hızı bilgisayarın donanımına ve seçilen modele bağlıdır. İlk mesajda model belleğe
  yüklendiği için cevap birkaç saniye ile bir dakika arasında gecikebilir.
- Küçük yerel modeller Türkçede zaman zaman dilbilgisi hataları yapabilir ("senin adın" yerine "senin adım" gibi).
  Rol talimatlarına doğru Türkçe kullanma uyarısı eklenmiştir ama bu hataları tamamen önlemez.
- Modele en fazla son **30 mesaj** (+ sistem talimatı) gönderilir; çok uzun sohbetlerde en eski mesajlar unutulur.
- Markdown biçimlendirmesi basittir (kod bloğu, kalın, satır içi kod, başlık, madde); tablolar desteklenmez.
  Biçimlendirme, cevap tamamlandıktan sonra uygulanır; akış sırasında metin ham görünür.
- `qwen3.5` gibi "düşünen" modellerde düşünme çıktısı kapatılmıştır (`think: false`), yalnızca cevap gösterilir.
- Uygulama yalnızca Windows'ta çalışır (Windows Forms).

## Öğrenci Bilgileri

- **Ad Soyad:** Melih Ahmet Kocaman
- **Öğrenci No:** 250541088
- **Ders:** YMH219 Nesne Tabanlı Programlama – Fırat Üniversitesi
