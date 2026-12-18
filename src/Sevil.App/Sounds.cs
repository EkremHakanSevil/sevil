using System.Windows.Media;

namespace Sevil.App;

/// <summary>assets/sounds içindeki kısa efektler. Dosya yoksa sessiz geçer.</summary>
public sealed class Sounds
{
    readonly Dictionary<string, Uri> _files = new();
    readonly List<MediaPlayer> _playing = [];
    public double Volume { get; set; } = 0.6;

    public Sounds()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "assets", "sounds");
        if (!Directory.Exists(dir)) return;
        foreach (var f in Directory.GetFiles(dir, "*.wav")) _files[Path.GetFileNameWithoutExtension(f)] = new Uri(f);
    }

    public void Play(string name)
    {
        if (Volume <= 0 || !_files.TryGetValue(name, out var uri)) return;
        var p = new MediaPlayer { Volume = Volume };
        p.MediaEnded += (_, _) => { p.Close(); _playing.Remove(p); };
        _playing.Add(p);   // referans tutulmazsa çalarken toplanabilir
        p.Open(uri);
        p.Play();
    }
}
