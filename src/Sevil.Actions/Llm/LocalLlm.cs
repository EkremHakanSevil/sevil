using System.Text;
using LLama;
using LLama.Common;
using LLama.Native;
using LLama.Sampling;
using Timer = System.Threading.Timer;

namespace Sevil.Actions.Llm;

/// <summary>
/// Bilgisayarda çalışan küçük dil modeli (Qwen3-4B-Instruct-2507, GGUF). Komut olmayan işlerde kullanılır:
/// anlaşılmayan cümleyi komuta çevirmek, haber özetlemek, genel soru cevaplamak.
/// Ekran kartında (Vulkan) çalışır, olmazsa işlemciye geçer. Bir süre kullanılmazsa bellekten atılır;
/// böylece oyun oynarken ekran kartı belleğini boşuna tutmaz.
/// </summary>
public sealed class LocalLlm : IDisposable
{
    public const string FileName = "qwen3-4b-instruct-2507-q4_k_m.gguf";
    static int _nativeConfigured;

    readonly string _path;
    readonly SemaphoreSlim _gate = new(1, 1);
    readonly object _loadLock = new();
    readonly TimeSpan _idleUnload;
    Task<bool>? _loading;
    LLamaWeights? _weights;
    ModelParams? _params;
    Timer? _idleTimer;

    public LocalLlm(string modelPath, TimeSpan? idleUnload = null)
    {
        _path = modelPath;
        _idleUnload = idleUnload ?? TimeSpan.FromMinutes(10);
    }

    public bool Exists => File.Exists(_path);
    public bool Enabled { get; set; } = true;
    public bool IsAvailable => Enabled && Exists;
    public string? LastError { get; private set; }
    public bool OnGpu { get; private set; }

    /// <summary>Modeli arka planda yükler (~2-3 sn). Zaten yüklüyse hemen döner.</summary>
    public Task<bool> EnsureLoadedAsync()
    {
        if (!IsAvailable) return Task.FromResult(false);
        lock (_loadLock) return _loading ??= Task.Run(Load);
    }

    /// <summary>
    /// Kullanıcı yazmaya başladığında çağrılır: model bellekte değilse arka planda yüklenir, bellekteyse boşta kalma süresi yeniden başlar.
    /// Böylece 10 dakikalık boşluktan sonraki ilk soruda yükleme beklenmez (yazarken biter).
    /// </summary>
    public void Warm()
    {
        if (!IsAvailable) return;
        _ = EnsureLoadedAsync().ContinueWith(_ =>
        {
            if (_gate.CurrentCount == 0) return;   // şu an kullanılıyor: süre zaten iş bitince başlar
            _idleTimer?.Dispose();
            _idleTimer = new Timer(_ => Unload(), null, _idleUnload, Timeout.InfiniteTimeSpan);
        }, TaskScheduler.Default);
    }

    bool Load()
    {
        if (Interlocked.Exchange(ref _nativeConfigured, 1) == 0)
            NativeLibraryConfig.All.WithVulkan(true).WithLogCallback((_, _) => { });   // llama.cpp günlüğünü sustur
        foreach (var gpuLayers in new[] { 99, 0 })   // önce ekran kartı, olmazsa işlemci
        {
            try
            {
                var p = new ModelParams(_path) { ContextSize = 4096, GpuLayerCount = gpuLayers };
                _weights = LLamaWeights.LoadFromFile(p);
                _params = p;
                OnGpu = gpuLayers > 0;
                LastError = null;
                return true;
            }
            catch (Exception e)
            {
                LastError = e.Message;
            }
        }
        lock (_loadLock) _loading = null;
        return false;
    }

    /// <summary>Tek seferlik soru-cevap. gbnf verilirse çıktı o kalıba zorlanır (ör. JSON).</summary>
    /// <param name="onText">Cevap üretilirken temizlenmiş metnin o ana kadarki hali (balonda yazılırken göstermek için).</param>
    /// <param name="maxSentences">0'dan büyükse bu kadar cümle tamamlanınca üretim durur (fazlası çoğu zaman uydurma ayrıntı, hem de süre kazanılır).</param>
    public async Task<string> ChatAsync(string system, string user, int maxTokens = 320, string? gbnf = null,
        float temperature = 0.4f, CancellationToken ct = default, Action<string>? onText = null, int maxSentences = 0)
    {
        if (!await EnsureLoadedAsync()) throw new InvalidOperationException(LastError ?? "Bilgi modeli yok.");
        await _gate.WaitAsync(ct);
        try
        {
            _idleTimer?.Dispose();
            var executor = new StatelessExecutor(_weights!, _params!);
            var prompt = BuildPrompt(system, user);
            var sampling = new DefaultSamplingPipeline
            {
                Temperature = temperature,
                Grammar = gbnf is null ? null : new Grammar(gbnf, "root"),
            };
            var ip = new InferenceParams { MaxTokens = maxTokens, AntiPrompts = ["<|im_end|>"], SamplingPipeline = sampling };
            var sb = new StringBuilder();
            var shown = "";
            await foreach (var piece in executor.InferAsync(prompt, ip, ct))
            {
                sb.Append(piece);
                if (onText is null && maxSentences == 0) continue;
                var text = Clean(sb.ToString());
                var cut = maxSentences > 0 ? FirstSentences(text, maxSentences) : text;
                if (cut != shown && cut.Length > 0) { shown = cut; onText?.Invoke(cut); }
                if (maxSentences > 0 && cut.Length < text.TrimEnd().Length - 1) break;   // yeni bir cümleye geçti: yeter
            }
            var all = Clean(sb.ToString());
            return maxSentences > 0 ? FirstSentences(all, maxSentences) : all;
        }
        finally
        {
            _idleTimer = new Timer(_ => Unload(), null, _idleUnload, Timeout.InfiniteTimeSpan);
            _gate.Release();
        }
    }

    /// <summary>Qwen sohbet kalıbı (ChatML). Bu sürüm "düşünme" yapmaz, doğrudan cevap verir.</summary>
    public static string BuildPrompt(string system, string user) =>
        $"<|im_start|>system\n{system}<|im_end|>\n<|im_start|>user\n{user}<|im_end|>\n<|im_start|>assistant\n";

    /// <summary>Kalıp etiketlerini ve Markdown işaretlerini (**kalın**, # başlık, - madde) temizler; kart düz metin gösterir.</summary>
    public static string Clean(string s)
    {
        s = s.Replace("<|im_end|>", "");
        var think = s.IndexOf("</think>", StringComparison.Ordinal);
        if (think >= 0) s = s[(think + 8)..];
        s = s.Replace("**", "").Replace("__", "");
        s = System.Text.RegularExpressions.Regex.Replace(s, @"[\u2600-\u27BF]|\uD83C[\uDC00-\uDFFF]|\uD83D[\uDC00-\uDFFF]|\uD83E[\uDC00-\uDFFF]|\uFE0F", "");   // emoji: kart sade kalsın
        s = System.Text.RegularExpressions.Regex.Replace(s, @"\p{IsCJKUnifiedIdeographs}+", "");   // model ara sıra Çince kelime karıştırıyor
        var lines = s.Split('\n').Select(l => System.Text.RegularExpressions.Regex.Replace(l.Trim(), @"^(#+|[-*•]|\d+[.)])\s+", ""))
            .Where(l => l.Length > 0);
        return string.Join(" ", lines).Trim();
    }

    /// <summary>Metnin ilk n cümlesi (model sınırı aşarsa kesmek için). "S.E.V.I.L." gibi kısaltmalardaki noktalar cümle sonu sayılmaz.</summary>
    public static string FirstSentences(string s, int n)
    {
        s = s.Trim();
        int found = 0;
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] is not ('.' or '!' or '?')) continue;
            if (i + 1 < s.Length && !char.IsWhiteSpace(s[i + 1])) continue;              // "1.5", "S.E" gibi
            if (s[i] == '.' && i >= 1 && char.IsUpper(s[i - 1]) && (i < 2 || s[i - 2] == ' ')) continue;   // "A. Einstein" gibi baş harf
            if (++found == n) return s[..(i + 1)];
        }
        return s;
    }

    void Unload()
    {
        if (!_gate.Wait(0)) return;   // o an çalışıyorsa atma
        try
        {
            _weights?.Dispose();
            _weights = null;
            lock (_loadLock) _loading = null;
        }
        finally { _gate.Release(); }
    }

    public void Dispose()
    {
        _idleTimer?.Dispose();
        _weights?.Dispose();
    }
}
