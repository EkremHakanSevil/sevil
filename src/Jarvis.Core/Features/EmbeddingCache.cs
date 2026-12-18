using System.Collections.Concurrent;

namespace Jarvis.Core.Features;

/// <summary>Aynı metni ikinci kez modele sokmamak için vektörleri bellekte ve diskte tutar.</summary>
public sealed class EmbeddingCache : IEmbedder
{
    const int Magic = 0x4A564543; // "JVEC"
    readonly IEmbedder _inner;
    readonly string? _file;
    readonly ConcurrentDictionary<string, float[]> _map = new();
    bool _dirty;

    public EmbeddingCache(IEmbedder inner, string? filePath)
    {
        _inner = inner;
        _file = filePath;
        if (_file is not null && File.Exists(_file)) TryLoad(_file);
    }

    public int Dimension => _inner.Dimension;

    public float[] Embed(string text)
    {
        if (_map.TryGetValue(text, out var v)) return v;
        v = _inner.Embed(text);
        _map[text] = v;
        _dirty = true;
        return v;
    }

    public void Save()
    {
        if (_file is null || !_dirty) return;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_file))!);
        var tmp = _file + ".tmp";
        using (var w = new BinaryWriter(File.Create(tmp)))
        {
            w.Write(Magic);
            w.Write(Dimension);
            w.Write(_map.Count);
            foreach (var (text, vec) in _map)
            {
                w.Write(text);
                foreach (var x in vec) w.Write(x);
            }
        }
        File.Move(tmp, _file, overwrite: true);
        _dirty = false;
    }

    void TryLoad(string file)
    {
        try
        {
            using var r = new BinaryReader(File.OpenRead(file));
            if (r.ReadInt32() != Magic || r.ReadInt32() != Dimension) return;
            int count = r.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                var text = r.ReadString();
                var vec = new float[Dimension];
                for (int k = 0; k < vec.Length; k++) vec[k] = r.ReadSingle();
                _map[text] = vec;
            }
        }
        catch (Exception e) when (e is EndOfStreamException or IOException or FormatException)
        {
            _map.Clear();
        }
    }
}
