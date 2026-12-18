namespace Jarvis.Actions;

/// <summary>Komut kimliğini işe bağlar ve onay kuralını uygular.</summary>
public sealed class ActionRouter
{
    readonly Dictionary<string, IJarvisAction> _actions;

    public ActionRouter(IEnumerable<IJarvisAction> actions) =>
        _actions = actions.ToDictionary(a => a.Intent, StringComparer.Ordinal);

    public bool Knows(string intent) => _actions.ContainsKey(intent);

    public bool NeedsConfirmation(ActionRequest r) => _actions.TryGetValue(r.Intent, out var a) && a.NeedsConfirmation;

    public string ConfirmQuestion(ActionRequest r) =>
        _actions.TryGetValue(r.Intent, out var a) ? a.ConfirmQuestion(r) : "Emin misin?";

    public async Task<ActionResult> RunAsync(ActionRequest r, bool confirmed, CancellationToken ct = default)
    {
        if (!_actions.TryGetValue(r.Intent, out var action)) return ActionResult.Fail("Bunu henüz yapamıyorum.");
        if (action.NeedsConfirmation && !confirmed) return ActionResult.Fail("Onay gerekli.");
        try
        {
            return await action.RunAsync(r, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return ActionResult.Fail("Bir sorun çıktı: " + e.Message);
        }
    }
}
