using System.Reflection;

namespace GbaContents;

/// <summary>
/// Was die Mod selbst sagt (Menue, Hinweise, Quest-Buch, Erfolge), in der Sprache, die in Triforges Launcher gewaehlt ist. Steht er auf Englisch, zaehlt die Sprache des Spiels:
/// Deutsch und Spanisch gibt es dann auch. Im Quelltext stehen Deutsch und Englisch, alles andere in Languages/*.po (Schluessel: der englische Text); was dort fehlt, bleibt englisch.
/// Texte des Spiels (Gespraeche, Inventar) gehoeren nicht hierher, die folgen <see cref="GbaContentsMod.Language"/>.
/// </summary>
internal static class Say
{
    private sealed record Book(string Code, Dictionary<string, string> Words);

    private static readonly string s_told = Told();
    private static Book s_book = new("en", new());

    private static string Code => s_told ?? (GbaContentsMod.Language is var game && game.StartsWith("de") ? "de" : game == "es" ? "es" : "en");

    public static bool German => Code == "de";
    public static string Two(string german, string english) => German ? german : Of(english);
    public static string Two(string german, string english, params object[] with) => string.Format(Two(german, english), with);

    /// <summary>Ein Text, von dem nur der englische im Quelltext steht (die Erfolge).</summary>
    public static string Of(string english)
    {
        if (s_book.Code != Code) s_book = new(Code, Read(Code));
        return s_book.Words.TryGetValue(english, out var own) ? own : english;
    }

    /// <summary>Die Fassung der ROM, wie der Spieler sie liest; im Paket steht immer der deutsche Name.</summary>
    public static string Region(string name) => name == "Europa" ? Two("Europa", "Europe") : Of(name);

    // Die Sprache des Launchers: er gibt dem Spiel ihre Datei mit. null: keine, er steht auf Englisch (oder ist aelter als seine Sprachen)
    private static string Told()
    {
        var args = Environment.GetCommandLineArgs();
        int at = Array.IndexOf(args, "--language");
        if (at >= 0 && at + 1 < args.Length) return Known(Path.GetFileNameWithoutExtension(args[at + 1]));
        // auf dem Handy gibt es keine Befehlszeile: ein Wort von Triforge selbst verraet die Sprache. Nicht Teil der Mod-Schnittstelle; fehlt es, bleibt es beim Spiel
        try
        {
            return Type.GetType("Triforge.Language, Triforge.Game")?.GetMethod("Of", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, new[] { typeof(string) })?.Invoke(null, new object[] { "Achievements" }) switch
            {
                null => null, "Erfolge" => "de", "Logros" => "es", "\u0414\u043E\u0441\u0442\u0438\u0436\u0435\u043D\u0438\u044F" => "ru", "\u6210\u5C31" => "zh-CN", _ => "en",
            };
        }
        catch { return null; }
    }

    private static string Known(string code) => code.Split('-', '_')[0].ToLowerInvariant() switch { "de" => "de", "es" => "es", "ru" => "ru", "zh" => "zh-CN", _ => "en" };

    private static Dictionary<string, string> Read(string code)
    {
        var words = new Dictionary<string, string>();
        using var file = typeof(Say).Assembly.GetManifestResourceStream(code + ".po");
        if (file == null) return words;
        using var lines = new StreamReader(file);
        string english = "";
        while (lines.ReadLine() is { } line)
        {
            if (line.StartsWith("msgid ")) english = Plain(line);
            else if (line.StartsWith("msgstr ") && english != "" && Plain(line) is { Length: > 0 } own) words[english] = own;
        }
        return words;
    }

    private static string Plain(string line)
    {
        int from = line.IndexOf('"') + 1, to = line.LastIndexOf('"');
        var text = new System.Text.StringBuilder();
        for (int i = from; i < to; i++) text.Append(line[i] != '\\' ? line[i] : line[++i] == 'n' ? '\n' : line[i]);
        return text.ToString();
    }
}
