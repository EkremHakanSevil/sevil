using System.Text.RegularExpressions;

namespace Jarvis.Core.Intent;

/// <summary>"spotifyı aç sonra sesi kıs" gibi istekleri parçalara böler; parçalardan biri komut değilse bölmez.</summary>
public static partial class CommandSplitter
{
    public const int MaxParts = 3;

    [GeneratedRegex(@"\s*(?:,|\bve\b|\bsonra\b|\bardından\b|\bardindan\b|\bdaha sonra\b)\s*", RegexOptions.IgnoreCase)]
    private static partial Regex Separator();

    public static IReadOnlyList<string> Split(string text, Func<string, IntentPrediction> classify, float minPartConfidence = 0.6f)
    {
        var parts = Separator().Split(text).Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
        if (parts.Count <= 1) return [text.Trim()];
        if (parts.Count > MaxParts) parts = parts.Take(MaxParts).ToList();
        foreach (var p in parts)
        {
            var r = classify(p);
            if (r.Intent == IntentData.None || r.Confidence < minPartConfidence) return [text.Trim()];
        }
        return parts;
    }
}
