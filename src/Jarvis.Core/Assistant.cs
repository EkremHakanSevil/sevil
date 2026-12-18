using Jarvis.Core.Features;
using Jarvis.Core.Intent;
using Jarvis.Core.Learning;
using Jarvis.Core.Slots;
using Jarvis.Core.Text;

namespace Jarvis.Core;

public abstract record Decision(string Text);
/// <summary>Güven yüksek: doğrudan yap.</summary>
public sealed record Execute(string Text, string Intent, string Remainder, float Confidence) : Decision(Text);
/// <summary>Emin değil: en olası seçenekleri sor.</summary>
public sealed record Choose(string Text, IReadOnlyList<(string Intent, float P)> Options) : Decision(Text);
/// <summary>Hiçbir komuta benzemiyor.</summary>
public sealed record Unknown(string Text) : Decision(Text);

/// <summary>Jarvis'in beyni: cümleyi parçalara böler, her parçayı anlar ve ne yapılacağına karar verir.</summary>
public sealed class Assistant
{
    readonly IEmbedder _embedder;
    readonly IReadOnlyList<IntentDef> _intents;
    readonly LearningStore _store;
    readonly SemaphoreSlim _trainGate = new(1, 1);
    IntentModel? _model;

    public JarvisSettings Settings { get; set; }
    public event Action? Retrained;
    public bool IsReady => _model is not null;

    public Assistant(IEmbedder embedder, IReadOnlyList<IntentDef> intents, LearningStore store, JarvisSettings settings)
    {
        _embedder = embedder;
        _intents = intents;
        _store = store;
        Settings = settings;
    }

    public async Task TrainAsync()
    {
        await _trainGate.WaitAsync();
        try
        {
            var model = new IntentModel(_embedder, new CharNgramFeaturizer());
            await Task.Run(() => model.Train(TrainingSet.Build(_intents, _store.Learned)));
            _model = model;   // eğitim bitene kadar eski model çalışmaya devam eder
            (_embedder as EmbeddingCache)?.Save();
        }
        finally
        {
            _trainGate.Release();
        }
        Retrained?.Invoke();
    }

    public IReadOnlyList<Decision> Decide(string text)
    {
        var model = _model ?? throw new InvalidOperationException("Model henüz hazır değil.");
        var clean = ApplyAliases(text.Trim());
        if (TextNormalizer.Normalize(clean).Length == 0) return [new Unknown(text)];
        var parts = CommandSplitter.Split(clean, model.Classify);
        return parts.Select(p => DecideOne(model, p)).ToList();
    }

    Decision DecideOne(IntentModel model, string text)
    {
        var p = model.Classify(text);
        if (p.Intent != IntentData.None && p.Confidence >= Settings.ExecuteThreshold)
            return new Execute(text, p.Intent, SlotExtractor.Remainder(text, Def(p.Intent)), p.Confidence);
        var options = p.Top3.Where(o => o.Intent != IntentData.None).ToList();
        if (p.Intent != IntentData.None && p.Confidence >= Settings.AskThreshold && options.Count > 0)
            return new Choose(text, options);
        _store.AddUnknown(text);
        return new Unknown(text);
    }

    /// <summary>Kullanıcı bir seçeneği seçince: cümle öğrenilir, model arka planda yeniden eğitilir.</summary>
    public Execute Teach(string text, string intent)
    {
        _store.AddLearned(text, intent);
        _ = TrainAsync();
        return new Execute(text, intent, SlotExtractor.Remainder(text, Def(intent)), 1f);
    }

    public void MarkUnknown(string text) => _store.AddUnknown(text);

    IntentDef Def(string id) => _intents.FirstOrDefault(i => i.Id == id) ?? new IntentDef(id, [], []);

    string ApplyAliases(string text)
    {
        if (Settings.Aliases.Count == 0) return text;
        var words = text.Split(' ');
        for (int i = 0; i < words.Length; i++)
            foreach (var (alias, target) in Settings.Aliases)
                if (TextNormalizer.Key(words[i]).StartsWith(TextNormalizer.Key(alias), StringComparison.Ordinal)
                    && words[i].Length - alias.Length <= 3)
                    words[i] = target + words[i][alias.Length..];
        return string.Join(' ', words);
    }
}
