namespace Sevil.Actions;

/// <summary>Anlaşılmış bir istek: hangi komut, kalan ad/metin kısmı ve özgün cümle.</summary>
public sealed record ActionRequest(string Text, string Intent, string Remainder);

public sealed record ActionResult(bool Ok, string Message)
{
    public static ActionResult Done(string message) => new(true, message);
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
