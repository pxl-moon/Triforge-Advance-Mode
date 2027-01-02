namespace GbaContents;

public sealed partial class GbaRom
{
    /// <summary>
    /// Die Spielstand-Auswahl des GBA (Startprogramm der ROM; Europa: Grafikgruppen 15 bis 18 in 4A53E0, Farbgruppen 10 und 11 in 4A5338). Alle Adressen zaehlen ab Base. Words und Signs je Sprache
    /// (en, fr, de, es, it), Small: Kacheln fuer Rahmen und Herzen, Pieces: Platten, Knoepfe und Raute, Button: die Taste am Rand, Link: die Figur, dann Eis und seine Karte, die Rahmen und die
    /// Karten der Titelzeile (waehlen, kopieren, wohin, loeschen, sicher, Name), die Buchstabenfelder gross und klein und die Schrift.
    /// </summary>
    private sealed record SelectPlaces(int Base, int Small, int[] Words, int[] Signs, int Pieces, int Button, int Link, int Ice, int IceMap, int Frame, int NameFrame, int[] Banners, int Upper, int Lower, int Font, int Colors = 0x1380, int Lights = 0x138E58);

    private SelectPlaces SelectAt => Region switch
    {
        "USA" => new(0x44DDF4, 0x9EF58, [0xA0590], [0xA62DC], 0xA4CB4, 0xEFB28, 0x9E620, 0xAAC84, 0xAA494, 0xA4654, 0xA4AB4, [0xA471C, 0xA4B7C, 0xA4C18, 0xA4900, 0xA499C, 0xA4A38], 0xAE27C, 0xAE47C, 0x4FCAD0, 0x1300, 0x137B98),
        "Japan" => new(0x471B24, 0x9CF04, [0x9E314], [0x9EFA4], 0x9DA28, 0xDB5F0, 0x9C5CC, 0xA0B30, 0xA0340, 0x9FCE0, 0xA0140, [0x9FDA8, 0xA0208, 0xA02A4, 0x9FF8C, 0xA0028, 0xA00C4], 0xA3F28, 0xA3F28, 0x5162AC, Lights: 0x138DE8),
        _ => new(0x4C9984, 0x9EA54, [0x9FE64, 0xA19B0, 0xA29D8, 0xA3B78, 0xA4C50], [0xA0CE8, 0xA5C38, 0xA67F0, 0xA747C, 0xA808C], 0x9F578, 0xF151C, 0x9E11C, 0xA9BC0, 0xA93D0, 0xA8D70, 0xA91D0,
            [0xA8E38, 0xA9298, 0xA9334, 0xA901C, 0xA90B8, 0xA9154], 0xACBF0, 0xACDF0, 0x576FD4)
    };

    /// <summary>Was in <see cref="Select"/> an welcher Stelle steht.</summary>
    internal enum SelectPart { Tiles, Ice, Pieces, Font, Colors, PieceColors, IceColors, IceMap, Frame, NameFrame, Banner, Upper = Banner + 6, Lower }

    /// <summary>Alle Teile der Auswahl in einer Sprache, entpackt und so gelegt, wie das GBA sie im Bildspeicher hat.</summary>
    public byte[][] Select(string language)
    {
        var at = SelectAt;
        int said = language switch { "fr" => 1, "de" => 2, "es" => 3, "it" => 4, _ => 0 };
        if (said >= at.Words.Length) said = 0;
        byte[] Open(int place) => Unpack(at.Base + place);
        static void Lay(byte[] to, int where, byte[] what) => Array.Copy(what, 0, to, where, Math.Min(what.Length, to.Length - where));
        byte[] tiles = new byte[0x3800], pieces = new byte[0x8000];
        Lay(tiles, 0, Open(at.Small)); Lay(tiles, 0x1800, Open(at.Words[said]));
        Lay(pieces, 0x480, Open(at.Pieces)); Lay(pieces, 0x1C00, Open(at.Button)); Lay(pieces, 0x2000, Open(at.Signs[said])); Lay(pieces, 0x6000, Open(at.Link));
        byte[] pieceColors = new byte[512];
        Lay(pieceColors, 0, Cut(at.Base + 0x1900, 12 * 32)); Lay(pieceColors, 12 * 32, Cut(at.Base + 0x1A80, 4 * 32));
        var parts = new List<byte[]>
        {
            tiles, Open(at.Ice), pieces, Cut(at.Font, 512 * 64), Cut(at.Base + at.Colors, 12 * 32), pieceColors, Cut(at.Base + 0x1500, 0x400), Open(at.IceMap), Open(at.Frame), Open(at.NameFrame)
        };
        parts.AddRange(at.Banners.Select(Open));
        parts.Add(Open(at.Upper));
        parts.Add(Open(at.Lower));
        return parts.ToArray();
    }

    /// <summary>Die Helligkeiten "dunkel" und "hell" der Auswahl: 32 Stufen je Tafel. Jede steht dreimal da, fuer Gruen und Blau schon verschoben; hier genuegt die erste.</summary>
    public ushort[] SelectLights() => Enumerable.Range(0, 64).Select(i => (ushort)Word(SelectAt.Lights + (i < 32 ? 0 : 3 * 64) + 2 * (i % 32))).ToArray();

    private byte[] Cut(int at, int length) => _rom.AsSpan(at, length).ToArray();
}
