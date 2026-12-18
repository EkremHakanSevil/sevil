using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using Microsoft.ML.Tokenizers;

namespace Jarvis.Core.Features;

/// <summary>
/// intfloat/multilingual-e5-small (int8 ONNX) ile cümle vektörü üretir. İşlemcide çalışır, cümle başına birkaç ms.
/// Kelime bölücü SentencePiece; Hugging Face sözlüğüyle hizalamak için id'ler bir kaydırılır (fairseq düzeni).
/// </summary>
public sealed class E5Embedder : IEmbedder, IDisposable
{
    public const string ModelFile = "e5-small-int8.onnx";
    public const string TokenizerFile = "sentencepiece.bpe.model";
    const int MaxTokens = 128;

    readonly InferenceSession _session;
    readonly SentencePieceTokenizer _tokenizer;
    readonly bool _needsTokenTypes;
    readonly Lock _gate = new();

    public int Dimension => 384;

    public E5Embedder(string modelDir)
    {
        var model = Path.Combine(modelDir, ModelFile);
        var spm = Path.Combine(modelDir, TokenizerFile);
        if (!File.Exists(model)) throw new ModelMissingException(model);
        if (!File.Exists(spm)) throw new ModelMissingException(spm);
        using (var s = File.OpenRead(spm)) _tokenizer = SentencePieceTokenizer.Create(s, false, false);
        var options = new SessionOptions { IntraOpNumThreads = Math.Max(1, Environment.ProcessorCount / 2) };
        _session = new InferenceSession(model, options);
        _needsTokenTypes = _session.InputMetadata.ContainsKey("token_type_ids");
    }

    public float[] Embed(string text)
    {
        var pieces = _tokenizer.EncodeToIds("query: " + text);
        int n = Math.Min(pieces.Count, MaxTokens - 2) + 2;
        var ids = new long[n];
        ids[0] = 0;                                     // <s>
        for (int i = 1; i < n - 1; i++)
        {
            var id = pieces[i - 1];
            ids[i] = id == 0 ? 3 : id + 1;              // spm <unk>=0 → 3, diğerleri +1
        }
        ids[n - 1] = 2;                                 // </s>
        var mask = new long[n];
        Array.Fill(mask, 1L);
        var shape = new[] { 1, n };
        var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor("input_ids", new DenseTensor<long>(ids, shape)),
            NamedOnnxValue.CreateFromTensor("attention_mask", new DenseTensor<long>(mask, shape)),
        };
        if (_needsTokenTypes)
            inputs.Add(NamedOnnxValue.CreateFromTensor("token_type_ids", new DenseTensor<long>(new long[n], shape)));

        var v = new float[Dimension];
        lock (_gate)
        {
            using var results = _session.Run(inputs);
            var hidden = results[0].AsTensor<float>();
            for (int t = 0; t < n; t++)
                for (int k = 0; k < Dimension; k++)
                    v[k] += hidden[0, t, k];
        }
        Vectors.NormalizeInPlace(v);                    // ortalama + L2: ortalamanın bölümü normalizasyonda kaybolur
        return v;
    }

    public void Dispose() => _session.Dispose();
}
