using System.Diagnostics;
using Chatbot.Models;
using Chatbot.Services;
using Chatbot.Views;

namespace Chatbot;

/// <summary>
/// Sohbet penceresi. Yalnızca arayüzden sorumludur; modelle konuşma ChatServisi'ne,
/// dosya işlemleri GecmisDeposu'na devredilir.
/// </summary>
public class MainForm : Form
{
    // ---- Üst çubuk ----
    private readonly ComboBox cmbModel = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
    private readonly Button btnYenile = new() { Text = "↻", Width = 34, Height = 29 };
    private readonly ComboBox cmbRol = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 215 };
    private readonly Button btnTemizle = new() { Text = "Sohbeti Temizle", AutoSize = true, Height = 29 };
    private readonly Button btnKaydet = new() { Text = "Kaydet", AutoSize = true, Height = 29 };
    private readonly Button btnYukle = new() { Text = "Yükle", AutoSize = true, Height = 29 };

    // ---- Sohbet alanı ----
    private readonly RichTextBox rtbSohbet = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, BackColor = Color.White, BorderStyle = BorderStyle.None,
        Font = new Font("Segoe UI", 10.5F), DetectUrls = false
    };

    // ---- Mesaj yazma alanı ----
    private readonly TextBox txtMesaj = new()
    {
        Multiline = true, Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10.5F), ScrollBars = ScrollBars.Vertical
    };
    private readonly Button btnGonder = new() { Text = "Gönder", Dock = DockStyle.Fill, BackColor = Color.FromArgb(0, 120, 215), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
    private readonly Button btnDurdur = new() { Text = "Durdur", Dock = DockStyle.Fill, Enabled = false };

    // ---- Durum çubuğu ----
    private readonly StatusStrip durumCubugu = new();
    private readonly ToolStripStatusLabel lblDurum = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly ToolStripStatusLabel lblBaglam = new();
    private readonly System.Windows.Forms.Timer sayac = new() { Interval = 500 };

    // ---- Renkler ----
    private static readonly Color RenkKullanici = Color.FromArgb(0, 90, 180);
    private static readonly Color RenkBot = Color.FromArgb(20, 130, 70);
    private static readonly Color RenkBilgi = Color.Gray;
    private static readonly Color RenkHata = Color.Firebrick;

    private ChatServisi _servis;
    private readonly MarkdownYazici _markdown;
    private CancellationTokenSource _iptalKaynagi;
    private readonly Stopwatch _sure = new Stopwatch();

    public MainForm()
    {
        Text = "YMH219 - LLM Sohbet Botu (Ollama)";
        Font = new Font("Segoe UI", 10F);
        ClientSize = new Size(900, 720);
        MinimumSize = new Size(760, 480);
        StartPosition = FormStartPosition.CenterScreen;

        _markdown = new MarkdownYazici(rtbSohbet);
        ArayuzuOlustur();
        OlaylariBagla();
    }

    // ================================================================= Arayüz

    private void ArayuzuOlustur()
    {
        var pnlUst = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 46, Padding = new Padding(8, 8, 8, 4), WrapContents = false };
        pnlUst.Controls.Add(new Label { Text = "Model:", AutoSize = true, Padding = new Padding(0, 5, 0, 0) });
        pnlUst.Controls.Add(cmbModel);
        pnlUst.Controls.Add(btnYenile);
        pnlUst.Controls.Add(new Label { Text = "Bot rolü:", AutoSize = true, Padding = new Padding(10, 5, 0, 0) });
        pnlUst.Controls.Add(cmbRol);
        pnlUst.Controls.Add(btnTemizle);
        pnlUst.Controls.Add(btnKaydet);
        pnlUst.Controls.Add(btnYukle);

        var pnlSohbet = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 6, 12, 6), BackColor = Color.White };
        pnlSohbet.Controls.Add(rtbSohbet);

        var tblAlt = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 84, ColumnCount = 2, RowCount = 2, Padding = new Padding(8, 6, 8, 6) };
        tblAlt.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        tblAlt.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
        tblAlt.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        tblAlt.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
        tblAlt.Controls.Add(txtMesaj, 0, 0);
        tblAlt.SetRowSpan(txtMesaj, 2);
        tblAlt.Controls.Add(btnGonder, 1, 0);
        tblAlt.Controls.Add(btnDurdur, 1, 1);
        btnGonder.FlatAppearance.BorderSize = 0;

        durumCubugu.Items.Add(lblDurum);
        durumCubugu.Items.Add(lblBaglam);

        Controls.Add(pnlSohbet);
        Controls.Add(tblAlt);
        Controls.Add(pnlUst);
        Controls.Add(durumCubugu);

        cmbRol.Items.AddRange(BotRolu.HazirRoller.Cast<object>().ToArray());
        cmbRol.SelectedIndex = 0;
    }

    private void OlaylariBagla()
    {
        Load += async (_, _) => await AcilisAsync();
        FormClosing += (_, _) => _iptalKaynagi?.Cancel();

        btnGonder.Click += async (_, _) => await GonderAsync();
        btnDurdur.Click += (_, _) => _iptalKaynagi?.Cancel();
        btnYenile.Click += async (_, _) => await ModelleriYukleAsync(sessiz: false);
        btnTemizle.Click += (_, _) => SohbetiTemizle(onayIste: true);
        btnKaydet.Click += (_, _) => SohbetiKaydet();
        btnYukle.Click += (_, _) => SohbetiYukle();
        sayac.Tick += (_, _) => Durum($"Bot yazıyor... ({_sure.Elapsed.TotalSeconds:0} sn)");

        cmbModel.SelectedIndexChanged += (_, _) =>
        {
            if (_servis == null || cmbModel.SelectedItem == null) return;
            _servis.Model = cmbModel.SelectedItem.ToString();
            Durum("Seçili model: " + _servis.Model);
        };
        cmbRol.SelectedIndexChanged += (_, _) =>
        {
            if (_servis == null || cmbRol.SelectedItem is not BotRolu rol) return;
            _servis.SistemTalimati = rol.Talimat;
            BilgiYaz($"Bot rolü değişti: {rol.Ad}");
        };

        // Enter: gönder, Shift+Enter: yeni satır
        txtMesaj.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && !e.Shift)
            {
                e.SuppressKeyPress = true;
                await GonderAsync();
            }
        };
    }

    private async Task AcilisAsync()
    {
        Ayarlar ayarlar = AyarDeposu.Yukle(out string uyari);
        _servis = new ChatServisi(ayarlar.OllamaAdresi)
        {
            SistemTalimati = (cmbRol.SelectedItem as BotRolu)?.Talimat,
            Model = ayarlar.VarsayilanModel // Liste alınamazsa da bu modelle denenir
        };
        if (uyari != null) HataYaz(uyari);

        BilgiYaz("Merhaba! Mesajınızı aşağıya yazıp Enter'a basın (yeni satır için Shift+Enter).\n" +
                 "Komutlar: /temizle → sohbet geçmişini siler,  /yardim → komutları gösterir.");
        await ModelleriYukleAsync(sessiz: true, tercih: ayarlar.VarsayilanModel);
        BaglamiGuncelle();
        txtMesaj.Focus();
    }

    // ================================================================= Modeller

    private async Task ModelleriYukleAsync(bool sessiz, string tercih = null)
    {
        string onceki = tercih ?? cmbModel.SelectedItem?.ToString();
        Durum("Model listesi alınıyor...");
        try
        {
            List<string> modeller = await _servis.ModelleriGetirAsync();
            cmbModel.Items.Clear();
            cmbModel.Items.AddRange(modeller.Cast<object>().ToArray());

            if (modeller.Count == 0)
            {
                HataYaz("Ollama çalışıyor ama yüklü model yok. Komut satırında örneğin 'ollama pull llama3.1' çalıştırın, sonra ↻ düğmesine basın.");
                Durum("Yüklü model yok.");
                return;
            }

            cmbModel.SelectedItem = modeller.Contains(onceki) ? onceki : modeller[0];
            Durum($"Ollama'ya bağlanıldı ({_servis.Adres}). {modeller.Count} model bulundu.");
        }
        catch (ChatException ex)
        {
            Durum("Ollama'ya bağlanılamadı.");
            HataYaz(ex.Message);
            // Liste alınamadıysa ayarlardaki modeli göster; sunucu açılınca ↻ ile liste yenilenebilir
            if (cmbModel.Items.Count == 0 && !string.IsNullOrWhiteSpace(_servis.Model))
            {
                cmbModel.Items.Add(_servis.Model);
                cmbModel.SelectedIndex = 0;
            }
            if (!sessiz)
                MessageBox.Show(this, ex.Message, "Bağlantı hatası", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    // ================================================================= Mesaj gönderme

    private async Task GonderAsync()
    {
        if (_iptalKaynagi != null) return; // Zaten bir cevap bekleniyor

        string metin = txtMesaj.Text.Trim();
        if (metin.Length == 0) return;

        if (metin.StartsWith("/"))
        {
            KomutCalistir(metin);
            txtMesaj.Clear();
            return;
        }

        txtMesaj.Clear();
        MesajBasligiYaz("Sen", RenkKullanici);
        MetinEkle(metin + "\n\n", Color.Black);

        MesguliyetAyarla(true);
        _iptalKaynagi = new CancellationTokenSource();
        bool cevapBasladi = false;
        int cevapBaslangici = 0;
        string hataMesaji = null;

        // Cevabın parçaları geldikçe sohbet alanına eklenir (bot yazıyormuş gibi görünür)
        void ParcaGeldi(string parca)
        {
            if (!cevapBasladi)
            {
                MesajBasligiYaz($"Bot ({_servis.Model})", RenkBot);
                cevapBaslangici = rtbSohbet.TextLength;
                cevapBasladi = true;
            }
            MetinEkle(parca, Color.Black);
        }

        try
        {
            // await: cevap beklenirken arayüz donmaz; Durdur düğmesi çalışır
            ChatMesaji cevap = await _servis.MesajGonderAsync(metin, ParcaGeldi, _iptalKaynagi.Token);

            // Akış bitince ham metin, biçimlendirilmiş (Markdown) hâliyle değiştirilir
            if (!cevapBasladi)
            {
                MesajBasligiYaz($"Bot ({_servis.Model})", RenkBot);
                cevapBaslangici = rtbSohbet.TextLength;
            }
            rtbSohbet.Select(cevapBaslangici, rtbSohbet.TextLength - cevapBaslangici);
            rtbSohbet.ReadOnly = false;
            rtbSohbet.SelectedText = "";
            rtbSohbet.ReadOnly = true;
            _markdown.Yaz(cevap.Icerik);
            MetinEkle(rtbSohbet.Text.EndsWith("\n") ? "\n" : "\n\n", Color.Black); // kod bloğuyla bittiyse fazla boşluk bırakma
            Durum($"Cevap alındı ({_sure.Elapsed.TotalSeconds:0.0} sn).");
        }
        catch (OperationCanceledException)
        {
            if (cevapBasladi) MetinEkle("\n", Color.Black);
            BilgiYaz("Cevap durduruldu. (Bu soru ve yarım cevap sohbet geçmişine eklenmedi.)");
            Durum("Cevap kullanıcı tarafından durduruldu.");
        }
        catch (ChatException ex)
        {
            if (cevapBasladi) MetinEkle("\n", Color.Black);
            HataYaz(ex.Message + "\n(Bu mesaj sohbet geçmişine eklenmedi; tekrar gönderebilirsiniz.)");
            hataMesaji = ex.Message;
            txtMesaj.Text = metin; // Kullanıcı tekrar yazmak zorunda kalmasın
        }
        finally
        {
            _iptalKaynagi.Dispose();
            _iptalKaynagi = null;
            MesguliyetAyarla(false);
            BaglamiGuncelle();
        }

        // Mesaj kutusu, arayüz normal duruma döndükten sonra gösterilir
        if (hataMesaji != null)
        {
            Durum("Hata: " + hataMesaji.Split('\n')[0]);
            MessageBox.Show(this, hataMesaji, "Mesaj gönderilemedi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        txtMesaj.Focus();
        txtMesaj.SelectionStart = txtMesaj.TextLength;
    }

    private void KomutCalistir(string komut)
    {
        switch (komut.ToLowerInvariant())
        {
            case "/temizle":
                SohbetiTemizle(onayIste: false);
                break;
            case "/yardim":
            case "/yardım":
                BilgiYaz("Komutlar:\n  /temizle → sohbet geçmişini siler (bot önceki mesajları unutur)\n  /yardim → bu listeyi gösterir");
                break;
            default:
                HataYaz($"Bilinmeyen komut: {komut}  (komutlar için /yardim yazın)");
                break;
        }
    }

    private void MesguliyetAyarla(bool mesgul)
    {
        btnGonder.Enabled = !mesgul;
        btnDurdur.Enabled = mesgul;
        cmbModel.Enabled = btnYenile.Enabled = cmbRol.Enabled = !mesgul;
        btnTemizle.Enabled = btnKaydet.Enabled = btnYukle.Enabled = !mesgul;

        if (mesgul) { _sure.Restart(); sayac.Start(); Durum("Bot yazıyor..."); }
        else { _sure.Stop(); sayac.Stop(); }
    }

    // ================================================================= Geçmiş işlemleri

    private void SohbetiTemizle(bool onayIste)
    {
        if (onayIste && _servis.Gecmis.Count > 0 &&
            MessageBox.Show(this, "Sohbet geçmişi silinsin mi? Bot önceki mesajları unutacak.", "Sohbeti Temizle",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        _servis.GecmisiTemizle();
        rtbSohbet.Clear();
        BilgiYaz("Sohbet geçmişi temizlendi. Bot önceki mesajları artık hatırlamıyor.");
        BaglamiGuncelle();
        Durum("Sohbet temizlendi.");
    }

    private void SohbetiKaydet()
    {
        if (_servis.Gecmis.Count == 0)
        {
            MessageBox.Show(this, "Kaydedilecek mesaj yok.", "Kaydet", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using var dlg = new SaveFileDialog
        {
            Title = "Sohbeti kaydet",
            Filter = "Sohbet kaydı (*.json)|*.json",
            FileName = $"sohbet_{DateTime.Now:yyyyMMdd_HHmm}.json"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            GecmisDeposu.Kaydet(dlg.FileName, new GecmisDeposu.SohbetKaydi
            {
                Model = _servis.Model,
                SistemTalimati = _servis.SistemTalimati,
                Mesajlar = _servis.Gecmis.ToList()
            });
            Durum($"{_servis.Gecmis.Count} mesaj kaydedildi: {dlg.FileName}");
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            MessageBox.Show(this, "Dosya kaydedilemedi:\n" + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void SohbetiYukle()
    {
        using var dlg = new OpenFileDialog { Title = "Sohbet kaydı aç", Filter = "Sohbet kaydı (*.json)|*.json" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            GecmisDeposu.SohbetKaydi kayit = GecmisDeposu.Yukle(dlg.FileName);
            _servis.GecmisiYukle(kayit.Mesajlar);

            rtbSohbet.Clear();
            BilgiYaz($"Sohbet yüklendi: {Path.GetFileName(dlg.FileName)} ({kayit.Mesajlar.Count} mesaj). Bot bu mesajların bağlamıyla devam eder.");
            foreach (ChatMesaji m in _servis.Gecmis)
            {
                bool kullanici = m.Rol == ChatMesaji.RolKullanici;
                MesajBasligiYaz(kullanici ? "Sen" : "Bot", kullanici ? RenkKullanici : RenkBot, m.Zaman);
                if (kullanici) MetinEkle(m.Icerik, Color.Black);
                else _markdown.Yaz(m.Icerik);
                MetinEkle("\n\n", Color.Black);
            }
            BaglamiGuncelle();
            Durum("Sohbet dosyadan yüklendi.");
        }
        catch (Exception ex) when (ex is ChatException || ex is IOException || ex is UnauthorizedAccessException)
        {
            MessageBox.Show(this, ex.Message, "Sohbet yüklenemedi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    // ================================================================= Yazdırma yardımcıları

    private void MesajBasligiYaz(string kim, Color renk, DateTime? zaman = null)
    {
        MetinEkle($"{kim}  ", renk, FontStyle.Bold);
        MetinEkle($"{zaman ?? DateTime.Now:HH:mm}\n", RenkBilgi, FontStyle.Regular, 8.5F);
    }

    private void BilgiYaz(string metin) => MetinEkle("ℹ " + metin + "\n\n", RenkBilgi, FontStyle.Italic, 9.5F);

    private void HataYaz(string metin) => MetinEkle("⚠ " + metin + "\n\n", RenkHata, FontStyle.Regular, 9.5F);

    private void MetinEkle(string metin, Color renk, FontStyle stil = FontStyle.Regular, float boyut = 10.5F)
    {
        rtbSohbet.SelectionStart = rtbSohbet.TextLength;
        rtbSohbet.SelectionLength = 0;
        rtbSohbet.SelectionColor = renk;
        rtbSohbet.SelectionFont = new Font("Segoe UI", boyut, stil);
        rtbSohbet.AppendText(metin);
        rtbSohbet.ScrollToCaret();
    }

    private void BaglamiGuncelle()
    {
        int n = _servis?.Gecmis.Count ?? 0;
        lblBaglam.Text = $"Bağlam: {n} mesaj" + (n > ChatServisi.EnFazlaBaglamMesaji ? $" (son {ChatServisi.EnFazlaBaglamMesaji} gönderilir)" : "");
    }

    private void Durum(string mesaj) => lblDurum.Text = mesaj;
}
