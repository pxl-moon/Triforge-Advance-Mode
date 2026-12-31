using Triforge.Api;

namespace GbaContents;

public sealed partial class GbaRom
{
    /// <summary>
    /// Wo das Titelbild liegt: Kacheln, Sprites (und die Nummer ihrer ersten Kachel), die Karten von Schrift und Hintergrund, die Farben, die westliche Zeile
    /// und die Streifen, die sie einsetzen (Europa 12E490, 12E514, 12E380).
    /// </summary>
    private sealed record TitlePlaces(int Tiles, int Pieces, int FirstPiece, int Logo, int Back, int Colors, int West, int Strips);

    private TitlePlaces TitleAt => Region switch
    {
        "USA" => new(0x3B37B4, 0x3B4920, 0x80, 0x3B5144, 0x3B53A0, 0x3B556C, 0x3C23D4, 0x22B088),
        "Japan" => new(0x3CD06C, 0x3CE1E8, 0x40, 0x3CEBE4, 0x3CEE40, 0x3CF00C, 0x3E626C, 0x244598),
        _ => new(0x42F2BC, 0x430438, 0x40, 0x430E34, 0x431090, 0x43125C, 0x43E0C4, 0x2A67E8)
    };

    internal const int TitleTiles = 288, TitleWest = 0x100;       // so viele Kacheln, ab 100 die westliche Zeile "A Link to the Past"

    /// <summary>Die Kacheln von Schrift und Hintergrund, 4 Bit je Punkt wie auf dem GBA, die westliche Zeile schon eingesetzt.</summary>
    public byte[] TitleGraphics()
    {
        byte[] tiles = Unpack(TitleAt.Tiles), west = Unpack(TitleAt.West);
        Array.Resize(ref tiles, TitleTiles * 32);
        Array.Copy(west, 0, tiles, TitleWest * 32, Math.Min(west.Length, 32 * 32));
        return tiles;
    }

    /// <summary>Die Karten (32 x 32) der Schrift und des Hintergrunds hintereinander. In den Sprachen ausser Englisch steht wie im Original das TM an der Stelle des R.</summary>
    public ushort[] TitleMaps(bool english)
    {
        ushort[] Map(int at) { var raw = Unpack(at); return Enumerable.Range(0, 1024).Select(i => (ushort)(raw[2 * i] | raw[2 * i + 1] << 8)).ToArray(); }
        var logo = Map(TitleAt.Logo);
        int Strip(int at)
        {
            for (; Word(at) != 0xFFFF; at += 4 + 2 * (Word(at + 2) & 0x3FFF))
                for (int i = 0; i < (Word(at + 2) & 0x3FFF); i++) logo[(Word(at) >> 1) + i & 1023] = (ushort)Word(at + 4 + 2 * i);
            return at + 2;
        }
        int next = Strip(TitleAt.Strips);
        if (!english && Region == "Europa") Strip(next);
        return logo.Concat(Map(TitleAt.Back)).ToArray();
    }

    /// <summary>Die Farben: 8 Reihen des Hintergrunds (die Reihen 2 bis 9 des GBA), danach 7 der Sprites.</summary>
    /// <summary>Das Eisblau, vor dem das GBA einen Spielstand waehlen laesst, von dunkel nach hell. Dieses Menue laeuft nicht durch die Helligkeitskurve.</summary>
    public ushort[] IceColors() => Enumerable.Range(0, 16).Select(i => (ushort)Word(Region switch { "USA" => 0x44F354, "Japan" => 0x473084, _ => 0x4CAEE4 } + 2 * i)).ToArray();

    public ushort[] TitleColors() => Enumerable.Range(0, 15 * 16).Select(i => (ushort)Word(TitleAt.Colors + 2 * i)).ToArray();

    // die Sprites liegen in 32 Kacheln breiten Reihen
    private void TitlePiece(byte[] sheet, int tile, int wide, int high, Action<int, int, int> put)
    {
        for (int y = 0; y < high; y++)
            for (int x = 0; x < wide; x++)
            {
                int at = (tile - TitleAt.FirstPiece + y / 8 * 32 + x / 8) * 32 + y % 8 * 4 + x % 8 / 2;
                if (at < sheet.Length && (sheet[at] >> (x & 1) * 4 & 15) is > 0 and var c) put(x, y, c);
            }
    }

    /// <summary>
    /// Das Schwert in zehn Stuecken zu 16 x 16, Farbnummern: acht untereinander, dann der linke und der rechte Fluegel des Griffs. Auf dem GBA besteht jeder Fluegel aus zwei
    /// Stuecken (12F418 bis 12F5A4); hier liegen sie in einem, das <see cref="WingUp"/> Punkte hoeher sitzt.
    /// </summary>
    public byte[] TitleSword()
    {
        var sheet = Unpack(TitleAt.Pieces);
        var to = new byte[10 * 256];
        for (int n = 0; n < 8; n++) TitlePiece(sheet, 0x100 + 2 * n, 16, 16, (x, y, c) => to[n * 256 + y * 16 + x] = (byte)c);
        void Wing(int n, int small, int smallX, int large)
        {
            void Put(int x, int y, int c) { y += WingUp - 8; if (y is >= 0 and < 16) to[n * 256 + y * 16 + x] = (byte)c; }
            TitlePiece(sheet, small, 8, 8, (x, y, c) => Put(x + smallX, y, c));
            TitlePiece(sheet, large, 16, 16, (x, y, c) => Put(x, y + 8, c));
        }
        Wing(8, 0xDE, 8, 0x110);
        Wing(9, 0xDF, 0, 0x112);
        return to;
    }
    internal const int WingUp = 4;

    /// <summary>
    /// Die blinkende Startzeile in einer Sprache und die Jahreszeile, je ein Bild so breit wie das GBA (240 x 16), an ihrem Platz von links (12EB64 bis 12F09C, 5. Farbreihe der Sprites).
    /// </summary>
    public ModImage TitleLine(string language, bool copyright)
    {
        var sheet = Unpack(TitleAt.Pieces);
        var to = new uint[240 * 16];
        int colors = TitleAt.Colors + 2 * (8 * 16 + 5 * 16);
        void Put(int left, int tile, int wide, int high) => TitlePiece(sheet, tile, wide, high, (x, y, c) => to[y * 240 + left + x] = Rgb(Word(colors + 2 * c)));
        if (copyright)
        {
            // "(c) 1991 - 2002  Nintendo"; die Europa-Fassung nimmt statt der 2 am Ende die 3
            int[] row = { 0xE0, 0xE1, 0xE2, 0xE3, 0xE4, 0xE5, 0xE6, Region == "Europa" ? 0xEE : 0xE7, 0, 0xE8, 0xE9, 0xEA, 0xEB, 0xEC, 0xED };
            for (int i = 0; i < row.Length; i++) if (row[i] != 0) Put(64 + 8 * i, row[i], 8, 8);
            return new ModImage(240, 16, to);
        }
        var (word, at, start) = Region != "Europa" ? ("en", 0x54, 0) : language switch
        {
            "fr" => ("fr", 0x52, 0x82),
            "de" => ("de", 0x54, 0x7E),
            "es" => ("es", 0x58, 0x7C),
            "it" => ("it", 0x58, 0x7C),
            _ => ("en", 0x54, 0)
        };
        if (word == "en") { Put(at, 0x8D, 72, 16); return new ModImage(240, 16, to); }
        var (tile, wide) = word switch { "fr" => (0x40, 48), "de" => (0x46, 40), "es" => (0x4B, 32), _ => (0x50, 32) };
        Put(at, tile, wide, 16);
        Put(start, 0x55, 32, 16);
        return new ModImage(240, 16, to);
    }
}
