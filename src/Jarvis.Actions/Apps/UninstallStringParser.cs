using System.Text.RegularExpressions;

namespace Jarvis.Actions.Apps;

/// <summary>Kayıt defterindeki UninstallString'i program + argümanlara ayırır. MsiExec /I (kur) → /X (kaldır).</summary>
public static partial class UninstallStringParser
{
    [GeneratedRegex(@"\{[0-9A-Fa-f\-]{36}\}")]
    private static partial Regex ProductCode();

    public static (string File, string[] Args) Parse(string uninstall)
    {
        var s = uninstall.Trim();
        string file, rest;
        if (s.StartsWith('"'))
        {
            var end = s.IndexOf('"', 1);
            file = end > 0 ? s[1..end] : s.Trim('"');
            rest = end > 0 ? s[(end + 1)..] : "";
        }
        else
        {
            // Tırnaksız ama boşluklu yol: ".exe" ile biten en uzun önek dosyadır.
            var exe = s.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            var cut = exe >= 0 ? exe + 4 : (s.IndexOf(' ') is var sp and > 0 ? sp : s.Length);
            file = s[..cut];
            rest = s[cut..];
        }
        var args = SplitArgs(rest);
        if (Path.GetFileName(file).Equals("msiexec.exe", StringComparison.OrdinalIgnoreCase) || file.Equals("msiexec", StringComparison.OrdinalIgnoreCase))
        {
            var code = ProductCode().Match(rest);
            if (code.Success) args = ["/X" + code.Value];
        }
        return (file, args);
    }

    static string[] SplitArgs(string s)
    {
        var list = new List<string>();
        var cur = new System.Text.StringBuilder();
        bool quoted = false;
        foreach (var c in s)
        {
            if (c == '"') { quoted = !quoted; continue; }
            if (char.IsWhiteSpace(c) && !quoted) { if (cur.Length > 0) { list.Add(cur.ToString()); cur.Clear(); } continue; }
            cur.Append(c);
        }
        if (cur.Length > 0) list.Add(cur.ToString());
        return list.ToArray();
    }
}
