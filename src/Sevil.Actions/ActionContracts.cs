namespace Sevil.Actions;

/// <summary>Anlaşılmış bir istek: hangi komut, kalan ad/metin kısmı ve özgün cümle.</summary>
public sealed record ActionRequest(string Text, string Intent, string Remainder)
{
    /// <summary>Uzun süren işler (dil modeli cevabı) ara metni buraya bildirir; balon cevabı yazılırken gösterir.</summary>
    public IProgress<string>? Progress { get; init; }
    /// <summary>Uzun işin o anki aşaması ("Araştırıyorum…", "2 sayfa okuyorum…"); balon bekleme sırasında bunu yazar.</summary>
    public IProgress<string>? Status { get; init; }
    /// <summary>S.E.V.I.L açılmadan önce öndeki pencere ("ekrandakini açıkla" bu pencereye bakar). 0: bilinmiyor.</summary>
    public nint TargetWindow { get; init; }
}

/// <param name="Link">Varsa karta tıklayınca açılan adres (haber kaynakları, Vikipedi sayfası).</param>
public sealed record ActionResult(bool Ok, string Message, string? Link = null)
{
    public static ActionResult Done(string message, string? link = null) => new(true, message, link);
    public static ActionResult Fail(string message) => new(false, message);
}

public interface ISevilAction
{
    string Intent { get; }
    /// <summary>Geri alınamaz işler (kaldırma, kapatma) true döner; onaysız çalıştırılmaz.</summary>
    bool NeedsConfirmation { get; }
    string ConfirmQuestion(ActionRequest request) => "Emin misin?";
    /// <summary>Sormadan önce kontrol: iş yapılamayacaksa (ör. program yok) sonucu döner, kullanıcıya boşuna onay sorulmaz.</summary>
    Task<ActionResult?> PrecheckAsync(ActionRequest request) => Task.FromResult<ActionResult?>(null);
    Task<ActionResult> RunAsync(ActionRequest request, CancellationToken ct);
}
