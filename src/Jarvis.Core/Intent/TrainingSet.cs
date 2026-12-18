namespace Jarvis.Core.Intent;

public static class TrainingSet
{
    /// <summary>Komut örnekleri + her örneğin yazım hatalı varyantları + kullanıcının öğrettikleri.</summary>
    public static IEnumerable<(string Text, string Intent)> Build(
        IReadOnlyList<IntentDef> intents, IEnumerable<(string Text, string Intent)>? learned = null, int variants = 2)
    {
        int seed = 0;
        foreach (var def in intents)
            foreach (var ex in def.Examples)
            {
                yield return (ex, def.Id);
                foreach (var v in Augmenter.Variants(ex, seed++, variants)) yield return (v, def.Id);
            }
        if (learned is null) yield break;
        foreach (var (text, intent) in learned)
        {
            yield return (text, intent);
            foreach (var v in Augmenter.Variants(text, seed++, variants)) yield return (v, intent);
        }
    }
}
