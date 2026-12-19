using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Sevil.Core.Slots;

namespace Sevil.Core.Reminders;

/// <summary>Ayrıştırılmış hatırlatma: ne zaman ve ne.</summary>
public sealed record ReminderSpec(DateTime When, string What);

/// <summary>
/// "yarın 9'da su içmeyi hatırlat", "akşam 6'da toplantı", "20 dakika sonra çamaşırlar", "cuma 14:30'da diş hekimi" →
/// zaman + mesaj. Kural tabanlıdır (dil modeli tarih hesabında yanılabiliyor). Zaman bulunamazsa null.
/// </summary>
public static partial class ReminderParser
{
    static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    [GeneratedRegex(@"\b(\d+|yarim|bir|iki|uc|dort|bes|alti|yedi|sekiz|dokuz|on|on bes|yirmi|otuz|kirk|elli|altmis)\s*(dakika|dk|saat|saniye|sn)\w*\s*(sonra|icinde)\w*")]
    private static partial Regex RelativeRx();

    [GeneratedRegex(@"\b(yarin|bugun|bu aksam|bu gece|bu sabah|obur gun|obir gun|ertesi gun|\d+ gun sonra|pazartesi|sali|carsamba|persembe|cumartesi|cuma|pazar)\w*")]
    private static partial Regex DayRx();

    [GeneratedRegex(@"\b(?:saat\s*)?(\d{1,2})[:.](\d{2})(?:'?\s*(?:da|de|ta|te|ya|ye|a|e)\b)?")]
    private static partial Regex ClockRx();

    [GeneratedRegex(@"\b(?:saat\s*)?(\d{1,2})\s*bucuk\w*")]
    private static partial Regex HalfRx();

    [GeneratedRegex(@"\b(?:saat\s*(\d{1,2})\b(?:'?\s*(?:da|de|ta|te|ya|ye|a|e)\b)?|(\d{1,2})'?\s*(?:da|de|ta|te|ya|ye)\b)")]
    private static partial Regex HourRx();

    [GeneratedRegex(@"\bsaat\s+(bir|iki|uc|dort|bes|alti|yedi|sekiz|dokuz|on|on bir|on iki)(?:de|da|te|ta|e|a|ye|ya)\b")]
    private static partial Regex HourWordRx();

    [GeneratedRegex(@"\b(sabah|oglen|ogle|ogleden sonra|ogleden once|aksam|gece)\w*")]
    private static partial Regex PeriodRx();

    [GeneratedRegex(@"\b(hatirlat\w*|hatirlatici\w*|bana|beni|diye|icin|lutfen|uyar\w*|haber ver\w*|kur|ayarla|misin|misiniz|mi|saat|not al\w*|olarak|tamam)\b")]
    private static partial Regex FillerRx();

    public static ReminderSpec? Parse(string text, DateTime now)
    {
        var folded = Fold(text);
        var used = new bool[text.Length];
        void Use(Match m) { for (var i = m.Index; i < m.Index + m.Length; i++) used[i] = true; }

        DateTime? when = null;
        var rel = RelativeRx().Match(folded);
        if (rel.Success && NumberParser.TryParse(rel.Groups[1].Value, out var n) && n > 0)
        {
            var unit = rel.Groups[2].Value;
            when = unit.StartsWith("sa") && unit != "saniye" ? now.AddHours(n) : unit is "saniye" or "sn" ? now.AddSeconds(n) : now.AddMinutes(n);
            if (rel.Groups[1].Value == "yarim" && unit == "saat") when = now.AddMinutes(30);
            Use(rel);
        }
        else
        {
            int? dayOffset = null;
            var day = DayRx().Match(folded);
            if (day.Success) { dayOffset = DayOffset(day.Groups[1].Value, now); Use(day); }

            string? period = null;
            var per = PeriodRx().Match(folded);
            if (per.Success) { period = per.Groups[1].Value; Use(per); }
            if (day.Success && day.Groups[1].Value is "bu aksam" or "bu gece" or "bu sabah") period ??= day.Groups[1].Value[3..];

            int? hour = null, minute = null;
            Match m;
            if ((m = ClockRx().Match(folded)).Success) { hour = int.Parse(m.Groups[1].Value); minute = int.Parse(m.Groups[2].Value); Use(m); }
            else if ((m = HalfRx().Match(folded)).Success) { hour = int.Parse(m.Groups[1].Value); minute = 30; Use(m); }
            else if ((m = HourRx().Match(folded)).Success) { hour = int.Parse(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value); minute = 0; Use(m); }
            else if ((m = HourWordRx().Match(folded)).Success && NumberParser.TryParse(m.Groups[1].Value, out var hw)) { hour = hw; minute = 0; Use(m); }

            if (dayOffset is null && hour is null && period is null) return null;
            if (hour is > 23 || minute is > 59) return null;

            var h = hour ?? period switch { "sabah" => 9, "oglen" or "ogle" => 12, "ogleden sonra" => 15, "ogleden once" => 10, "aksam" => 19, "gece" => 22, _ => 9 };
            if (hour is not null && h < 12 && period is "aksam" or "ogleden sonra") h += 12;
            if (hour is not null && h is >= 5 and < 12 && period is "gece") h += 12;
            var baseDay = now.Date.AddDays(dayOffset ?? 0);
            var candidate = baseDay.AddHours(h).AddMinutes(minute ?? 0);

            if (hour is not null && period is null && h is >= 1 and <= 12)
            {
                // "9'da": öğleden önce mi sonra mı belirsiz. Bugünse ilk gelecek olanı, başka günse 1-6 arasını öğleden sonra say.
                if (dayOffset is null or 0)
                {
                    if (candidate <= now && h < 12 && candidate.AddHours(12) > now) candidate = candidate.AddHours(12);
                }
                else if (h <= 6) candidate = candidate.AddHours(12);
            }
            if (candidate <= now && dayOffset is null) candidate = candidate.AddDays(1);   // geçmiş saat: yarın
            if (candidate <= now) return null;
            when = candidate;
        }

        return new ReminderSpec(when.Value, Message(text, folded, used));
    }

    /// <summary>"Yarın 09:00", "Bugün 21:30", "Pazartesi (21 Aralık) 10:00", "20 dakika sonra (18:52)".</summary>
    public static string Describe(DateTime when, DateTime now)
    {
        var diff = when - now;
        if (diff.TotalMinutes < 60) return $"{Math.Max(1, (int)Math.Round(diff.TotalMinutes))} dakika sonra ({when:HH:mm})";
        var days = (when.Date - now.Date).Days;
        return days switch
        {
            0 => $"bugün {when:HH:mm}",
            1 => $"yarın {when:HH:mm}",
            < 7 => $"{when.ToString("dddd", Tr).ToLower(Tr)} ({when.ToString("d MMMM", Tr)}) {when:HH:mm}",
            _ => when.ToString("d MMMM dddd HH:mm", Tr).ToLower(Tr),
        };
    }

    static int DayOffset(string day, DateTime now)
    {
        if (day.StartsWith("yarin")) return 1;
        if (day is "bugun" or "bu aksam" or "bu gece" or "bu sabah") return 0;
        if (day.EndsWith("gun") && !char.IsDigit(day[0])) return 2;   // öbür gün, ertesi gün
        if (char.IsDigit(day[0])) return int.Parse(new string(day.TakeWhile(char.IsDigit).ToArray()));
        var target = day switch
        {
            "pazartesi" => DayOfWeek.Monday, "sali" => DayOfWeek.Tuesday, "carsamba" => DayOfWeek.Wednesday, "persembe" => DayOfWeek.Thursday,
            "cuma" => DayOfWeek.Friday, "cumartesi" => DayOfWeek.Saturday, _ => DayOfWeek.Sunday,
        };
        var d = ((int)target - (int)now.DayOfWeek + 7) % 7;
        return d == 0 ? 7 : d;   // "pazartesi" derken bugün pazartesiyse gelecek hafta
    }

    /// <summary>Zaman sözleri ve dolgu kelimeleri atıldıktan sonra kalan metin (özgün harflerle).</summary>
    static string Message(string text, string folded, bool[] used)
    {
        var fill = FillerRx();
        foreach (Match m in fill.Matches(folded)) for (var i = m.Index; i < m.Index + m.Length; i++) used[i] = true;
        var sb = new StringBuilder();
        for (var i = 0; i < text.Length; i++) sb.Append(used[i] ? ' ' : text[i]);
        var msg = Regex.Replace(sb.ToString(), @"\s+", " ").Trim(' ', ',', '.', '?', '!', '\'', '’', '-', ':');
        msg = Regex.Replace(msg, @"^(ve|da|de|ki)\s+", "", RegexOptions.IgnoreCase);
        return msg.Length == 0 ? "Hatırlatma" : char.ToUpper(msg[0], Tr) + msg[1..];
    }

    /// <summary>Küçük harf ve Türkçe harfleri ASCII'ye çevirir; uzunluk aynı kalır (konumlar özgün metinle eşleşir).</summary>
    static string Fold(string s)
    {
        var chars = new char[s.Length];
        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i] switch { 'I' => 'ı', 'İ' => 'i', _ => char.ToLowerInvariant(s[i]) };
            chars[i] = c switch { 'ç' => 'c', 'ğ' => 'g', 'ı' => 'i', 'ö' => 'o', 'ş' => 's', 'ü' => 'u', 'â' => 'a', 'î' => 'i', 'û' => 'u', '’' => '\'', _ => c };
        }
        return new string(chars);
    }
}
