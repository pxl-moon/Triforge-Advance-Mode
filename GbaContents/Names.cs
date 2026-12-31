using System.Text;
using System.Text.RegularExpressions;

namespace GbaContents;

/// <summary>
/// Namen, die das GBA anders nennt als das SNES. Die Paare stammen aus dem Vergleich der Texte beider Spiele (nur Deutsch und Englisch liegen beide vor). Damit lassen sich
/// die Namen unabhaengig von den uebrigen Texten waehlen: SNES-Texte mit den Namen des GBA und umgekehrt.
/// </summary>
internal static class Names
{
    private readonly record struct Pair(string Snes, string Gba, params int[] Only);        // Only: nur in diesen Texten, wo Artikel und Fall sonst nicht passen

    // der Reihe nach: laengere Wendungen vor den Woertern, die in ihnen stecken
    private static readonly Dictionary<string, Pair[]> s_all = new()
    {
        ["de"] = new Pair[]
        {
            new("Zauberers", "Magiers"), new("Zauberer", "Magier"),
            new("Das Zauberpulver", "Der Magische Puder", 86), new("Streue es", "Streue ihn", 86),
            new("Pegasus-Schuhe", "Pegasus-Stiefel"), new("sieben Mädchen", "sieben Maiden", 53, 276), new("Kerkermeisters", "Bosses", 95),
            new("die Hylianer", "die Hylia", 44, 293), new("den Hylianern", "den Hylia", 293),
            new("Burgwachen", "Palastwachen"), new("Burgwache", "Palastwache"), new("Burg von Hyrule", "Palast von Hyrule", 69),
            new("der Burg", "des Schlosses", 160), new("der Burg", "des Palastes", 31, 32, 53), new("die Burg", "den Palast", 27, 31, 179), new("in der Burg", "im Palast", 37),
            new("von Zoras See", "des Zora-Sees", 152), new("Hylia See", "Hylia-See"), new("Skelett-Wald", "Skelettwald"), new("Wüste der Geheimnisse", "Wüste der Mysterien"),
            new("Dorfvogel", "Wetterhahn"),
        },
        ["en"] = new Pair[]
        {
            new("the wise men", "the seven sages", 58), new("the wise men's line", "a sage's line", 236), new("wise men's", "sages'"), new("wise men", "sages"),
            new("faerie", "fairy"), new("Weathercock", "Weathervane"), new("Hook Shot", "Hookshot"), new("Bug Catching Net", "Bug-Catching Net"),
            new("the royalty of the Hylia", "the Hylian royalty", 56, 57), new("the royalty of Hylia", "the Hylian royalty", 308),
            new("Hylia People", "Hylian people", 293), new("Hylia people", "Hylian people"),
            new("known as the Hylia", "known as the Hylians", 44), new("that the Hylia", "that the Hylians", 44), new("by the Hylia", "by the Hylians", 57),
            new("Knights Of Hyrule", "Knights of Hyrule"), new("Waterfall Of Wishing", "Waterfall of Wishing"), new("Desert Of Mystery", "Desert of Mystery"),
            new("Pendant Of Power", "Pendant of Power"), new("Pendant Of Wisdom", "Pendant of Wisdom"), new("Cane Of Somaria", "Cane of Somaria"), new("Cane Of Byrna", "Cane of Byrna"),
            new("Village Of Outcasts", "Village of Outcasts"), new("Palace Of Darkness", "Palace of Darkness"), new("Swamp Of Evil", "Swamp of Evil"),
            new("Lake Of Ill Omen", "Lake of Ill Omen"), new("King Of Darkness", "King of Darkness"), new("Power Of Gold", "Power of Gold"),
        },
    };

    private const string Break = @"(?:\[Waitkey\])?\[(?:1|2|3|Scroll)\]";       // neue Zeile, mit oder ohne Warten auf den Knopf

    /// <summary>Der Text mit den Namen des GBA (gba) oder des SNES. wide misst eine Zeile, most ist die Breite des Textfelds.</summary>
    public static string Change(string text, int number, string language, bool gba, Func<string, int> wide, int most)
    {
        if (!s_all.TryGetValue(language, out var pairs)) return text;
        string to = text;
        foreach (var pair in pairs)
            if (pair.Only.Length == 0 || pair.Only.Contains(number))
                to = Regex.Replace(to, Pattern(gba ? pair.Snes : pair.Gba), found =>
                {
                    // stand der Name ueber einen Zeilenwechsel, kommt der neue ganz in die erste Zeile; folgt danach gleich wieder etwas Gesteuertes, in die zweite
                    string name = gba ? pair.Gba : pair.Snes, line = string.Concat(found.Groups["line"].Captures.Select(c => c.Value)), tail = found.Groups["tail"].Value;
                    if (line == "") return name + tail + found.Groups["gap"].Value;
                    return found.Index + found.Length >= to.Length || to[found.Index + found.Length] == '[' ? line + name + tail : name + tail + line;
                });
        return to == text ? text : Wrap(Regex.Replace(to, " +(?=" + Break + ")", ""), wide, most);
    }

    // der Name, wie er im Text stehen kann: mit einem Zeilenwechsel statt eines Leerzeichens oder mitten im Wort getrennt
    private static string Pattern(string name)
    {
        var all = new StringBuilder(@"(?<!\w)");
        for (int i = 0; i < name.Length; i++)
        {
            if (name[i] == ' ') { all.Append($"(?: |(?<line>{Break}))"); continue; }
            all.Append(Regex.Escape(name[i].ToString()));
            if (i + 1 < name.Length && name[i + 1] != ' ') all.Append(name[i] == '-' ? $"(?<line>{Break})?" : $"(?:-(?<line>{Break}))?");
        }
        return all.Append(@"(?!\w)(?<tail>[^\s\[\w]*)(?<gap> ?)").ToString();
    }

    // zu lange Zeilen: das letzte Wort rueckt in die naechste. Endet dort ein Satz, kommt eine Zeile dazu, und das Spiel wartet, wenn das Feld voll ist
    private static string Wrap(string text, Func<string, int> wide, int most)
    {
        var parts = Regex.Split(text, $"({Break})").ToList();       // gerade: Zeilen, ungerade: Wechsel dazwischen
        int row = 1;
        for (int i = 0; i < parts.Count; i += 2)
        {
            if (i > 0) row = parts[i - 1] switch { "[1]" => 1, "[2]" => 2, _ => 3 };
            while (wide(parts[i]) > most && parts[i].TrimEnd().LastIndexOf(' ') is > 0 and var at)
            {
                string word = parts[i].TrimEnd()[(at + 1)..];
                parts[i] = parts[i][..at].TrimEnd();
                if (i + 2 < parts.Count && !Regex.IsMatch(word, @"[.!?…]""?$|\[\.\.\.\]$") && parts[i + 2].Trim() != "") { parts[i + 2] = word + " " + parts[i + 2]; continue; }
                parts.Insert(i + 1, row < 3 ? $"[{row + 1}]" : "[Waitkey][Scroll]");
                parts.Insert(i + 2, word);
                for (int next = i + 3; next < parts.Count && parts[next] is "[2]" or "[3]"; next += 2)
                {
                    bool last = parts[next] == "[3]";
                    parts[next] = last ? "[Waitkey][Scroll]" : "[3]";
                    if (last) break;
                }
            }
        }
        return string.Concat(parts);
    }
}
