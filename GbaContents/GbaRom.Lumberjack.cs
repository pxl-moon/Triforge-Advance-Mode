using Triforge.Api;

namespace GbaContents;

// Der Holzfaeller mit seinen zehn Raetseln: er selbst (Figur F7, Europa 1152E0), sein Korb (Gegenstand 52, Tabellen 16FAA4 und 2A71CA) und die drei
// kleinen Statuen in Links Haus (Figur F3, 11231C). Welche Kacheln und Farbreihen das sind, steht in der ROM.
public sealed partial class GbaRom
{
    private const int People = -0x39E, Folk = -0x79E, Stone = 0x1942;       // Farbreihen, von den Farben der Raeume aus: die der Leute (3), die feste (4) und der Sandstein (10)

    // 2 x 2 Kacheln eines Figurenblatts, 16 Kacheln je Reihe
    private void Piece(int sheet, int tile, Action<int, int, int> put)
    {
        var from = Unpack(Pointer(_at.Sheets - 0x10 + 4 * (0x79 + sheet)));
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
                if ((from[(tile + (y >> 3) * 16 + (x >> 3)) * 32 + (y & 7) * 4 + (x & 7) / 2] >> (x & 1) * 4 & 15) is > 0 and var c) put(x, y, c);
    }

    private void Piece(uint[] to, int wide, int left, int top, int sheet, int tile, int colors) =>
        Piece(sheet, tile, (x, y, c) => to[(top + y) * wide + left + x] = Rgb(Word(_at.Colors + colors + 2 * (c - 1))));

    /// <summary>Der Holzfaeller von vorn, 16 x 26: der Kopf liegt 10 Punkte hoeher ueber dem Koerper (Tabelle 17F128).</summary>
    public ModImage Lumberjack()
    {
        var picture = new uint[16 * 26];
        Piece(picture, 16, 0, 10, 0x6D, 0x08, People);
        Piece(picture, 16, 0, 0, 0x6D, 0x2A, People);
        return new ModImage(16, 26, picture, 16, 26);
    }

    /// <summary>Der leere Korb, den Link hochhaelt.</summary>
    public ModImage Basket()
    {
        var picture = new uint[16 * 16];
        Piece(picture, 16, 0, 0, 0x60, 0x2A, Folk);
        return new ModImage(16, 16, picture, 16, 16);
    }

    /// <summary>
    /// Die Statuen, je 16 x 24: Huhn, Link, Zelda in ihren vier Bildern (Tabelle 17EE54): zweimal Sandstein, dann farbig, dann verwandelt.
    /// Der farbige Link fehlt, er traegt Links eigene Farben: <see cref="StatueLink"/>.
    /// </summary>
    public ModImage Statues()
    {
        const int wide = 12 * 16;
        var picture = new uint[wide * 24];
        for (int who = 0; who < 3; who++)
            for (int look = 0; look < 4; look++)
            {
                if (who == 1 && look > 1) continue;
                int first = (look == 3 ? 6 : 0) + who * 2, left = (who * 4 + look) * 16, colors = look < 2 ? Stone : Folk;
                Piece(picture, wide, left, 8, 0x6E, who == 0 ? first : first + 0x10, colors);
                if (who > 0) Piece(picture, wide, left, 0, 0x6E, first, colors);
            }
        return new ModImage(wide, 24, picture, 16, 24);
    }

    /// <summary>Der farbige Link und der Hase, nebeneinander je 16 x 24: Farbnummern aus Links eigener Farbreihe.</summary>
    public byte[] StatueLink()
    {
        var picture = new byte[32 * 24];
        for (int look = 0; look < 2; look++)
            for (int half = 1; half >= 0; half--) { int left = look * 16, top = half * 8; Piece(0x6E, look * 6 + 2 + half * 0x10, (x, y, c) => picture[(top + y) * 32 + left + x] = (byte)c); }
        return picture;
    }

    /// <summary>Was Link beim Lernen der Wirbelattacke hochhaelt: sein Schwert (Gegenstaende 53 bis 57), das kleine und das grosse, je 16 x 16. Nummern aus der Farbreihe 5.</summary>
    public byte[] OwnSword()
    {
        var picture = new byte[32 * 16];
        foreach (var (left, sheet, tile) in new[] { (4, 0x5A, 0x21), (20, 0x5B, 0x0E) })
            Piece(sheet, tile, (x, y, c) => { if (x < 8) picture[y * 32 + left + x] = (byte)c; });
        return picture;
    }
}
