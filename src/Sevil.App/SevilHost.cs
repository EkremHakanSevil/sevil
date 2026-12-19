using Sevil.Actions;
using Sevil.Actions.Apps;
using Sevil.Actions.Llm;
using Sevil.Actions.Os;
using Sevil.Core;
using Sevil.Core.Features;
using Sevil.Core.Intent;
using Sevil.Core.Learning;

namespace Sevil.App;

/// <summary>Uygulamanın parçalarını kurar: veri klasörü, ayarlar, model, program listesi, işler.</summary>
public sealed class SevilHost
{
    public static string DataDir { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Sevil");

    public SevilSettings Settings { get; private set; } = SettingsStore.Load(DataDir);
    /// <summary>Kalıcı hatırlatıcılar ve zamanlayıcılar (%APPDATA%\Sevil\hatirlaticilar.json).</summary>
    public ReminderService Reminders { get; } = new(Path.Combine(DataDir, "hatirlaticilar.json"));
    public LearningStore Store { get; } = new(DataDir);
    public Assistant? Assistant { get; private set; }
    public ActionRouter Router { get; }
    public LocalLlm Llm { get; }
    public LlmRouter LlmRouter { get; }
    public FollowUpRewriter FollowUps { get; }
    /// <summary>Son birkaç istek ve cevap: "peki ya yarın?" gibi devam sorularını anlamak için.</summary>
    public Conversation Conversation { get; } = new();
    public string? StartupError { get; private set; }

    readonly Task<AppCatalog> _catalog;

    public SevilHost()
    {
        _catalog = AppCatalog.LoadAsync();
        Llm = new LocalLlm(Path.Combine(ModelDir(), LocalLlm.FileName)) { Enabled = Settings.LlmEnabled };
        LlmRouter = new LlmRouter(Llm);
        FollowUps = new FollowUpRewriter(Llm);
        Router = new ActionRouter(ActionCatalog.Create(() => _catalog, Reminders, () => Settings.Location, Llm));
    }

    /// <summary>Model yükleme ve eğitim; birkaç saniye sürer, arayüz bu sırada "Hazırlanıyor" der.</summary>
    public async Task InitializeAsync()
    {
        try
        {
            var modelDir = ModelDir();
            var embedder = new EmbeddingCache(new E5Embedder(modelDir), Path.Combine(DataDir, "cache", "embeddings.bin"));
            var intents = IntentData.LoadDirectory(FindDir(Path.Combine("data", "intents"), null));
            var assistant = new Assistant(embedder, intents, Store, Settings);
            await assistant.TrainAsync();
            Assistant = assistant;
            _ = _catalog;   // program listesi arka planda yüklenmeye devam eder
            _ = Llm.EnsureLoadedAsync();   // dil modeli arka planda ekran kartına yüklenir (~2-3 sn)
        }
        catch (ModelMissingException)
        {
            StartupError = "Model bulunamadı. S.E.V.I.L klasöründe scripts/download-model.ps1 dosyasını çalıştır.";
        }
        catch (Exception e)
        {
            StartupError = "Başlatılamadı: " + e.Message;
        }
    }

    public void SaveSettings(SevilSettings s)
    {
        Settings = s;
        SettingsStore.Save(DataDir, s);
        if (Assistant is not null) Assistant.Settings = s;
        Llm.Enabled = s.LlmEnabled;
        if (s.LlmEnabled) _ = Llm.EnsureLoadedAsync();
    }

    static string ModelDir() =>
        FindDir("models", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "S.E.V.I.L", "models"));

    /// <summary>Exe'nin yanında, yoksa üst klasörlerde (geliştirirken repo kökü) arar.</summary>
    static string FindDir(string relative, string? fallback)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var candidate = Path.Combine(d.FullName, relative);
            if (Directory.Exists(candidate) && Directory.EnumerateFileSystemEntries(candidate).Any()) return candidate;
        }
        return fallback ?? throw new DirectoryNotFoundException(relative + " bulunamadı");
    }
}
