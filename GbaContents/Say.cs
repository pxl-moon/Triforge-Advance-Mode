namespace GbaContents;

/// <summary>Was die Mod selbst sagt (Menue, Hinweise, Fehler), gibt es auf Deutsch und Englisch: Deutsch, wenn das Spiel deutsch ist, sonst Englisch.</summary>
internal static class Say
{
    public static bool German => GbaContentsMod.Language.StartsWith("de");
    public static string Two(string german, string english) => German ? german : english;

    /// <summary>Die Fassung der ROM, wie der Spieler sie liest; im Paket steht immer der deutsche Name.</summary>
    public static string Region(string name) => name == "Europa" ? Two("Europa", "Europe") : name;
}
