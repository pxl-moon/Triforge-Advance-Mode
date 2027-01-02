namespace GbaContents;

public sealed partial class GbaRom
{
    /// <summary>
    /// Ein Text mit allen Befehlen in Triforges Schreibweise, auch denen fuer zwei und drei Antworten: die Fragen zum Speichern (390 bis 394), nach dem Startort (395, 396) und
    /// im Titelbild (398). Die Bilder 5D und 5B sind hier die Tasten L und R (Standby beenden). Null, wenn die Fassung keine lesbaren Texte hat.
    /// </summary>
    public string Asked(int number, string language)
    {
        if (_at.Texts.Length == 0) return null;
        var said = new System.Text.StringBuilder();
        foreach (var (letter, code, length) in Codes(number, language))
        {
            if (code < 0) { if (letter != '\n') said.Append(letter); continue; }
            if (length == 5 && code == 0x7F) break;
            string order = length == 5 ? code switch { 0x10044 => ">", 0x1005D => "L", 0x1005B => "R", >= 0x10000 => "", _ => $"[{Order(code)}]" } : length == 6 ? $"[{Order(code >> 8)} {code & 255:D2}]" : "";
            if (!order.StartsWith("[?")) said.Append(order);
            if (order.StartsWith("[Choose")) break;                                      // nach der Frage kommt nichts mehr (franzoesisch steht sie doppelt da)
        }
        return said.ToString();
    }
}
