using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die Etage oben rechts ("KG1", "KG2", "EG"): nach den beiden Treppentueren der Halle und nach einem Sturz, wie in der Aufnahme des Originals
/// (1:16:08 und danach), mit den Buchstaben aus der ROM. Triforges eigene Anzeige zeichnet das deutsche Wort hier falsch und bleibt aus.
/// </summary>
internal sealed class FloorSign
{
    private const int Shown = 176, Wide = 24, High = 16, Left = 192, Top = 40;       // Bilder, gemessen; Ort im Bild des SNES-Spiels
    internal const string Place = "GbaContents.Floor:C106,T39";                      // im Bild des GBA: ab Spalte 184, Zeile 28
    internal const string Letters = "KGEBF12";                                       // so liegen sie im Paket, je 8 x 16

    private readonly ModHudPart _part;
    private readonly Dictionary<string, ModImage> _words = new();
    private byte[] _letters;
    private string _last;
    private int _time, _floor;

    public FloorSign() => _part = Game.Ui.Hud.AddPart("GbaContents.Floor", Say.Two("Etage im Palast", "Palace floor"), Left, Top, Wide, High);

    public void Set(byte[] letters) { _letters = letters; _words.Clear(); }

    /// <summary>Link ist in einem anderen Teil; null: nicht mehr im Palast.</summary>
    public void Enter(string part)
    {
        if (part != null && _last != null && (part == Palace.Hall && _last[..2] == "E9" || _last == Palace.Hall && part[..2] == "E9")) Show(part);
        else if (part == null) _time = 0;
        _last = part;
    }

    public void Show(string part) => (_floor, _time) = (Palace.Floor(part), Shown);

    /// <summary>Jedes Bild.</summary>
    public void Frame()
    {
        _part.Shown = _time > 0 && _letters != null;
        if (_time == 0) return;
        _time--;
        if (_letters == null) return;
        // franzoesisch, spanisch und italienisch wie englisch: ihre Woerter stehen in der ROM anders zusammengesetzt
        bool german = GbaContentsMod.Language.StartsWith("de");
        string word = _floor < 0 ? (german ? "KG" : "B") + -_floor : german ? "EG" : "1F";
        if (!_words.TryGetValue(word, out var picture)) picture = _words[word] = Picture(word);
        Game.Graphics.DrawHud(picture, 0, Left, Top);
    }

    private ModImage Picture(string word)
    {
        var to = new uint[Wide * High];
        for (int i = 0; i < word.Length * 128; i++)
        {
            int letter = i / 128, x = i & 7, y = i >> 3 & 15;
            to[y * Wide + letter * 8 + x] = _letters[Letters.IndexOf(word[letter]) * 128 + y * 8 + x] switch { 6 => 0xFFFFFFFF, 7 => 0xFF000000, _ => 0 };
        }
        return new ModImage(Wide, High, to);
    }
}
