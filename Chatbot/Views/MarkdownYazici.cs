using System.Text.RegularExpressions;

namespace Chatbot.Views;

/// <summary>
/// Modelin Markdown biçimli cevabını RichTextBox'a basit biçimlendirmeyle yazar:
/// ``` kod blokları (eş aralıklı yazı tipi, gri zemin), **kalın**, `satır içi kod`, # başlıklar ve - madde işaretleri.
/// Tam bir Markdown motoru değildir; sohbette en sık geçen öğeleri okunur hâle getirir.
/// </summary>
public class MarkdownYazici
{
    private static readonly Regex SatirIciDesen = new Regex(@"(\*\*[^*]+\*\*|`[^`]+`)", RegexOptions.Compiled);

    private readonly RichTextBox _kutu;
    private readonly Font _normal;
    private readonly Font _kalin;
    private readonly Font _kod;
    private readonly Color _kodZemin = Color.FromArgb(244, 246, 248);

    public MarkdownYazici(RichTextBox kutu, float boyut = 10.5F)
    {
        _kutu = kutu;
        _normal = new Font("Segoe UI", boyut);
        _kalin = new Font("Segoe UI", boyut, FontStyle.Bold);
        _kod = new Font("Consolas", boyut - 0.5F);
    }

    public void Yaz(string markdown)
    {
        bool kodBlogunda = false;
        string[] satirlar = markdown.Replace("\r", "").Split('\n');

        for (int i = 0; i < satirlar.Length; i++)
        {
            string satir = satirlar[i];
            bool sonSatir = i == satirlar.Length - 1;

            if (satir.TrimStart().StartsWith("```"))
            {
                kodBlogunda = !kodBlogunda; // ``` satırının kendisi yazılmaz
                continue;
            }

            if (kodBlogunda)
            {
                Ekle(satir + "\n", _kod, Color.FromArgb(30, 30, 30), _kodZemin);
                continue;
            }

            string bitis = sonSatir ? "" : "\n";
            string kirpik = satir.TrimStart();

            if (kirpik.StartsWith("#"))
            {
                Ekle(kirpik.TrimStart('#', ' ') + bitis, _kalin, Color.Black, _kutu.BackColor);
            }
            else if (kirpik.StartsWith("- ") || kirpik.StartsWith("* "))
            {
                int girinti = satir.Length - kirpik.Length;
                SatirIciYaz(new string(' ', girinti) + "• " + kirpik.Substring(2) + bitis);
            }
            else
            {
                SatirIciYaz(satir + bitis);
            }
        }
    }

    private void SatirIciYaz(string metin)
    {
        foreach (string parca in SatirIciDesen.Split(metin))
        {
            if (parca.Length == 0) continue;
            if (parca.StartsWith("**") && parca.EndsWith("**") && parca.Length > 4)
                Ekle(parca.Substring(2, parca.Length - 4), _kalin, Color.Black, _kutu.BackColor);
            else if (parca.StartsWith("`") && parca.EndsWith("`") && parca.Length > 2)
                Ekle(parca.Substring(1, parca.Length - 2), _kod, Color.FromArgb(160, 40, 40), _kodZemin);
            else
                Ekle(parca, _normal, Color.Black, _kutu.BackColor);
        }
    }

    private void Ekle(string metin, Font yaziTipi, Color renk, Color zemin)
    {
        _kutu.SelectionStart = _kutu.TextLength;
        _kutu.SelectionLength = 0;
        _kutu.SelectionFont = yaziTipi;
        _kutu.SelectionColor = renk;
        _kutu.SelectionBackColor = zemin;
        _kutu.AppendText(metin);
    }
}
