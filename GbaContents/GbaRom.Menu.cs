using Triforge.Api;

namespace GbaContents;

// Das Inventar: was es nur auf dem GBA gibt. Das "Schwert der Vier" anstelle von Kristallen und Amuletten (AA040) und das Feld fuer den Korb des Holzfaellers
// neben dem Herzteil (AA47C). Welche Kacheln und Farben das sind, steht in der ROM.
public sealed partial class GbaRom
{
    // Sheets: je Sprache drei gepackte Blaetter (Kacheln 0 bis 17F), Fourth: das vierte (180 bis 1FF), Title: das Wort, Swords und Field: Kartenworte
    // Names: sechs Tabellen mit je einem Zeiger je Sprache auf die Namen der Gegenstaende, Letter: die Kachel mit dem A der breiten Schrift
    private sealed record MenuPlaces(int Sheets, int Fourth, int Title, int Swords, int Field, int Names, int Letter);

    private static readonly Dictionary<string, MenuPlaces> s_menus = new()
    {
        ["Europa"] = new(0x2A7154, 0x16D6FC, 0x16D67C, 0x16D36C, 0x16D3AC, 0x16F7A8, 0x150),
        ["USA"] = new(0x22B9E4, 0x16BE94, 0x16BE14, 0x16BBA0, 0x16BBE0, 0x16DF40, 0x150),
        ["Japan"] = new(0x244F04, 0x16D294, 0x16D214, 0x16CF04, 0x16CF44, 0x16F340, 0x180),
    };

    // die Sprachen in der Reihenfolge der ROM; eine, die sie nicht hat, steht auf Englisch da
    private int MenuLanguage(string language) => _at.Name == "Japan" ? 0 : _at.Name == "USA" ? 1 : Array.IndexOf(new[] { "ja", "us", "en", "fr", "de", "es", "it" }, language) is > 1 and var own ? own : 2;

    /// <summary>Der Schriftzug "Schwert der Vier", zwei Kachelreihen; die neunte Kachel gehoert schon zum Rahmen.</summary>
    public ModImage MenuTitle(string language)
    {
        int own = MenuLanguage(language), wide = _at.Name == "USA" ? 8 : 9, from = Pointer(s_menus[_at.Name].Title + 4 * own);
        var draw = MenuTiles(own);
        var to = new uint[72 * 16];
        for (int i = 0; i < (wide == 8 ? 8 : 18); i++) draw(to, 72, i % wide * 8, i / wide * 8, Word(from + 2 * i));
        return new ModImage(72, 16, to, 72, 16);
    }

    /// <summary>
    /// Die Namen der Gegenstaende, wie das GBA sie im Inventar schreibt, je 64 x 16. Der Reihe nach die Tabellen aus der ROM (Europa AADBA): 24 Plaetze des Menues, acht Fuellungen
    /// der Flasche, das Pulver, zwei Floeten, der Spiegel und drei Boegen (mit Pfeilen, ohne, mit Silberpfeilen).
    /// </summary>
    public ModImage MenuNames(string language)
    {
        int own = MenuLanguage(language), frame = 0;
        var draw = MenuTiles(own);
        uint ink = MenuColors()[8 * 16 + 2];       // die Schrift; die Flaeche dahinter ist im Feld des SNES schwarz
        int count = s_names.Sum(t => t.Count), wide = count * 64;
        var to = new uint[wide * 16];
        foreach (var (table, many) in s_names)
            for (int n = 0, from = Pointer(s_menus[_at.Name].Names + 28 * table + 4 * own); n < many; n++, frame++)
                for (int i = 0; i < 16; i++) draw(to, wide, frame * 64 + i % 8 * 8, i / 8 * 8, Word(from + 32 * n + 2 * i));
        for (int i = 0; i < to.Length; i++) if (to[i] != ink) to[i] = 0xFF000000;
        return new ModImage(wide, 16, to, 64, 16);
    }
    private static readonly (int Table, int Count)[] s_names = { (0, 24), (1, 8), (2, 1), (4, 2), (3, 1), (5, 3) };

    /// <summary>Die breite Schrift des Menues: A bis Z und 0 bis 9, je 8 x 8 Punkte, 1 wo Farbe ist. Die Ziffern sind die der Anzeige.</summary>
    public byte[] MenuLetters()
    {
        var at = s_menus[_at.Name];
        int own = MenuLanguage("en");
        var to = new byte[36 * 64];
        for (int n = 0; n < 36; n++)
        {
            int tile = n < 26 ? at.Letter + n : 0x90 + n - 26, ink = n < 26 ? 2 : 14;
            var data = Unpack(Pointer(tile < 0x180 ? at.Sheets + 12 * own + 4 * (tile >> 7) : at.Fourth + 4 * own));
            for (int i = 0; i < 64; i++) if ((data[(tile & 127) * 32 + (i >> 1)] >> (i & 1) * 4 & 15) == ink) to[n * 64 + i] = 1;
        }
        return to;
    }

    /// <summary>Die vier Schwerter, je zwei Bilder von 16 x 16: noch nicht geholt, geholt. Gruen, rot, blau, violett.</summary>
    public ModImage MenuSwords() => MenuField(s_menus[_at.Name].Swords, 8);

    /// <summary>Das Feld rechts neben dem Herzteil: das "?", solange Link keinen Korb hat, dann der leere Korb und die zehn Dinge, die darin sein koennen.</summary>
    public ModImage MenuBasket() => MenuField(s_menus[_at.Name].Field, 12);

    /// <summary>Der Rahmen um das Feld, sobald Link den Korb hat, 32 x 32 (Europa AA53C; dieselben Kacheln in jeder Fassung).</summary>
    public ModImage MenuBasketFrame()
    {
        var draw = MenuTiles(MenuLanguage("en"));
        var to = new uint[32 * 32];
        for (int i = 0; i < 16; i++) if (BasketFrame[i] != 0) draw(to, 32, i % 4 * 8, i / 4 * 8, BasketFrame[i]);
        return new ModImage(32, 32, to, 32, 32);
    }

    internal static readonly int[] BasketFrame = { 0xE12A, 0xE12B, 0xE52B, 0xE52A, 0xE129, 0, 0, 0xE529, 0xE139, 0, 0, 0xE539, 0xE13A, 0xE13B, 0xE53B, 0xE53A };

    private const int IconCount = 100, NoIcon = 0xF5;

    /// <summary>Die Symbole der Gegenstaende: je vier Kartenworte. Sie stehen in jeder Fassung direkt vor den vier Schwertern.</summary>
    public ushort[] IconWords()
    {
        int from = s_menus[_at.Name].Swords - 8 * IconCount;
        return Enumerable.Range(0, IconCount).Where(n => Word(from + 8 * n) != NoIcon).SelectMany(n => Enumerable.Range(0, 4).Select(i => (ushort)Word(from + 8 * n + 2 * i))).ToArray();
    }

    /// <summary>Ihre Bilder, je 16 x 16, und dahinter der Pfeil ueber seiner Zahl (zwei Kacheln aus dem Blatt der Anzeige).</summary>
    public ModImage Icons()
    {
        var words = IconWords();
        int count = words.Length / 4 + 1, wide = count * 16;
        var draw = MenuTiles(MenuLanguage("en"));
        var to = new uint[wide * 16];
        for (int i = 0; i < words.Length; i++) draw(to, wide, i / 4 * 16 + i % 2 * 8, i % 4 / 2 * 8, words[i]);
        var bar = Unpack(_at.Hud);
        var colors = MenuColors();
        for (int i = 0; i < 128; i++)
        {
            int x = i & 15, y = i >> 4, color = bar[(x < 8 ? Feathers : Shaft) * 32 + y * 4 + (x % 8 >> 1)] >> (x & 1) * 4 & 15;
            if (color != 0) to[y * wide + (count - 1) * 16 + x] = colors[color];
        }
        return new ModImage(wide, 16, to, 16, 16);
    }

    private const int Feathers = 0x27, Shaft = 0x29, Rupee = 0x28, Heart = 0x20;

    /// <summary>Der Rubin und das volle Herz der Anzeige, auf 16 x 16 verdoppelt: fuer die Erfolge.</summary>
    public ModImage Tokens()
    {
        var bar = Unpack(_at.Hud);
        var colors = MenuColors();
        var to = new uint[32 * 16];
        for (int i = 0; i < to.Length; i++)
        {
            int x = i % 32, y = i / 32, color = bar[(x < 16 ? Rupee : Heart) * 32 + y / 2 * 4 + (x % 16 / 2 >> 1)] >> (x / 2 & 1) * 4 & 15;
            if (color != 0) to[i] = x < 16 ? colors[9 * 16 + (color & 3)] : colors[color];      // der Rubin steht in Farbgruppe 7 des SNES-Spiels, das ist hier Reihe 9: gruen
        }
        return new ModImage(32, 16, to, 16, 16);
    }

    // Reihe 0 bis 7: die Farben der Anzeige zu je vier; in Reihe 0 stehen dahinter Rot, Gelb und Blau (die Farbgruppen 1 bis 3 des SNES-Spiels). Reihe 8 bis 15: das Menue
    private uint[] MenuColors()
    {
        var colors = new uint[256];
        for (int row = 0; row < 8; row++) for (int i = 0; i < 4; i++) colors[row * 16 + i] = Rgb(Word(End.Low + 0x20 * row + 2 * i));
        for (int i = 0; i < 128; i++) colors[128 + i] = Rgb(Word(End.High + 2 * i));
        foreach (var (group, row) in new[] { (1, 8), (2, 11), (3, 10) }) for (int i = 0; i < 4; i++) colors[group * 4 + i] = colors[row * 16 + i];
        return colors;
    }

    private ModImage MenuField(int from, int count)
    {
        var draw = MenuTiles(MenuLanguage("en"));
        var to = new uint[count * 16 * 16];
        for (int i = 0; i < count * 4; i++) draw(to, count * 16, i / 4 * 16 + i % 2 * 8, i % 4 / 2 * 8, Word(from + 2 * i));
        return new ModImage(count * 16, 16, to, 16, 16);
    }

    private Action<uint[], int, int, int, int> MenuTiles(int language)
    {
        var at = s_menus[_at.Name];
        var tiles = new byte[0x4000];
        for (int i = 0; i < 4; i++)
        {
            var data = Unpack(Pointer(i < 3 ? at.Sheets + 12 * language + 4 * i : at.Fourth + 4 * language));
            Array.Copy(data, 0, tiles, i * 0x1000, Math.Min(data.Length, 0x1000));
        }
        var colors = MenuColors();
        return (to, wide, x, y, word) =>
        {
            for (int i = 0; i < 64; i++)
            {
                int px = i & 7, py = i >> 3, sx = (word & 0x400) != 0 ? 7 - px : px, sy = (word & 0x800) != 0 ? 7 - py : py;
                int color = tiles[(word & 0x1FF) * 32 + sy * 4 + (sx >> 1)] >> (sx & 1) * 4 & 15;
                if (color != 0) to[(y + py) * wide + x + px] = colors[(word >> 12) * 16 + color];
            }
        };
    }
}
