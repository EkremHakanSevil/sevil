using System.Globalization;
using System.Text;

namespace Jarvis.Core.Text;

/// <summary>Kullanıcının yazdığı metni karşılaştırılabilir hale getirir.</summary>
public static class TextNormalizer
{
    static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Türkçe küçük harf, kesme işareti silinir, diğer noktalama boşluk olur, boşluklar teklenir.</summary>
    public static string Normalize(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text.ToLower(Turkish))
        {
            if (ch is '\'' or '’' or '`') continue;
            if (char.IsLetterOrDigit(ch)) sb.Append(ch);
            else if (sb.Length > 0 && sb[^1] != ' ') sb.Append(' ');
        }
        return sb.ToString().TrimEnd();
    }

    /// <summary>Türkçe harfleri ASCII karşılıklarına çevirir (ç→c, ğ→g, ı→i, ö→o, ş→s, ü→u).</summary>
    public static string ToAscii(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var ch in text)
            sb.Append(ch switch
            {
                'ç' => 'c', 'Ç' => 'C', 'ğ' => 'g', 'Ğ' => 'G', 'ı' => 'i', 'İ' => 'I',
                'ö' => 'o', 'Ö' => 'O', 'ş' => 's', 'Ş' => 'S', 'ü' => 'u', 'Ü' => 'U',
                _ => ch,
            });
        return sb.ToString();
    }

    /// <summary>Normalize + ASCII: yazım farklarından bağımsız karşılaştırma anahtarı.</summary>
    public static string Key(string text) => ToAscii(Normalize(text));
}
