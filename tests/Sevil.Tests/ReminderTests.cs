using Sevil.Core.Reminders;

namespace Sevil.Tests;

public class ReminderParserTests
{
    static readonly DateTime Now = new(2026, 12, 18, 18, 30, 0);   // cuma akşamı

    [Theory]
    [InlineData("yarın 9'da su içmeyi hatırlat", "2026-12-19 09:00", "Su içmeyi")]
    [InlineData("akşam 9da annemi aramayı hatırlat", "2026-12-18 21:00", "Annemi aramayı")]
    [InlineData("20 dakika sonra çamaşırları hatırlat", "2026-12-18 18:50", "Çamaşırları")]
    [InlineData("yarım saat sonra fırını kontrol etmemi hatırlat", "2026-12-18 19:00", "Fırını kontrol etmemi")]
    [InlineData("2 saat sonra hatırlat", "2026-12-18 20:30", "Hatırlatma")]
    [InlineData("pazartesi 14:30'da diş hekimi randevusu", "2026-12-21 14:30", "Diş hekimi randevusu")]
    [InlineData("bana 9'da toplantı var diye hatırlat", "2026-12-18 21:00", "Toplantı var")]
    [InlineData("yarın sabah ilacımı hatırlat", "2026-12-19 09:00", "İlacımı")]
    [InlineData("cuma 10'da faturayı öde", "2026-12-25 10:00", "Faturayı öde")]
    [InlineData("yarın 3'te kargo gelecek hatırlat", "2026-12-19 15:00", "Kargo gelecek")]
    [InlineData("saat 8'de maçı hatırlat", "2026-12-18 20:00", "Maçı")]
    [InlineData("sabah 7 buçukta uyandır", "2026-12-19 07:30", "Uyandır")]
    [InlineData("öbür gün öğlen yemek siparişi", "2026-12-20 12:00", "Yemek siparişi")]
    public void Parse(string text, string when, string what)
    {
        var r = ReminderParser.Parse(text, Now);
        Assert.NotNull(r);
        Assert.Equal(DateTime.Parse(when), r.When);
        Assert.Equal(what, r.What);
    }

    [Theory]
    [InlineData("su içmeyi hatırlat")]
    [InlineData("hatırlatıcılarım neler")]
    public void Parse_NoTime_ReturnsNull(string text) => Assert.Null(ReminderParser.Parse(text, Now));

    [Fact]
    public void Describe_ReadsNaturally()
    {
        Assert.Equal("20 dakika sonra (18:50)", ReminderParser.Describe(Now.AddMinutes(20), Now));
        Assert.Equal("yarın 09:00", ReminderParser.Describe(new DateTime(2026, 12, 19, 9, 0, 0), Now));
        Assert.Equal("pazartesi (21 Aralık) 14:30", ReminderParser.Describe(new DateTime(2026, 12, 21, 14, 30, 0), Now));
    }
}

public class ReminderServiceTests
{
    static string TempFile() => Path.Combine(Path.GetTempPath(), $"sevil-rem-{Guid.NewGuid():N}.json");

    [Fact]
    public void Persists_AndReportsMissedOnStart()
    {
        var file = TempFile();
        var now = new DateTime(2026, 12, 18, 18, 30, 0);
        var s1 = new Sevil.Actions.Os.ReminderService(file, () => now);
        s1.Add(now.AddMinutes(10), "Çamaşırlar");
        s1.Add(now.AddDays(1), "Su iç");

        now = now.AddHours(1);   // S.E.V.I.L kapalıyken zamanı geçti
        var s2 = new Sevil.Actions.Os.ReminderService(file, () => now);
        var fired = new List<(string, bool)>();
        s2.Due += (r, missed) => fired.Add((r.What, missed));
        s2.Start();
        s2.Dispose();

        Assert.Equal([("Çamaşırlar", true)], fired);
        Assert.Equal(["Su iç"], s2.Upcoming().Select(r => r.What));
        Assert.Equal(["Su iç"], new Sevil.Actions.Os.ReminderService(file).Upcoming().Select(r => r.What));   // düşen dosyadan da silindi
        File.Delete(file);
    }

    [Fact]
    public void Remove_ByWord_OrAll()
    {
        var file = TempFile();
        var s = new Sevil.Actions.Os.ReminderService(file);
        s.Add(DateTime.Now.AddHours(1), "Su içmeyi");
        s.Add(DateTime.Now.AddHours(2), "Toplantıyı");
        s.Add(DateTime.Now.AddHours(3), "Faturayı öde");
        Assert.Equal(["Toplantıyı"], s.Remove("toplantı").Select(r => r.What));
        Assert.Empty(s.Remove("kargo"));
        Assert.Equal(2, s.Remove("hepsini").Count);
        Assert.Empty(s.Upcoming());
        File.Delete(file);
    }
}

public class FollowUpGuardTests
{
    [Theory]
    [InlineData("izmirde?", 0.5f, true)]
    [InlineData("hatırlatıcılarım neler", 0.97f, false)]
    [InlineData("hava nasıl bugün izmirde", 0.4f, false)]
    public void ShortAndUnclear(string text, float confidence, bool expected) =>
        Assert.Equal(expected, Sevil.Actions.Llm.FollowUpRewriter.ShortAndUnclear(text, confidence));
}
