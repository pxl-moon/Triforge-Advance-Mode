using Triforge.Api;

namespace GbaContents;

// Der Abspann der Schattenwelt: nach dem Endkampf im Palast. Neun Orte draussen, neun Bosse, dann die Liste "Spielstatus".
// Die Ablaeufe stehen in der ROM ab B8DC8 (Europa), hier werden nur ihre Tabellen gelesen.
public sealed partial class GbaRom
{
    /// <summary>
    /// Fundstellen des Abspanns. Scenes: Tabelle der Szenen; Letters und Extra: die Schrift und die Zeichen der Liste; Low und High: ihre Farben.
    /// Je Sprache: Ueberschriften, Zahl der Zeilen, Zeilen mit Zahlen, Zeilen, Ziffern.
    /// </summary>
    private sealed record EndPlaces(int Scenes, int[] Sheets, int Low, int High, Dictionary<string, (int Titles, int Count, int Marks, int Rows, int Digits, int Letters, int Extra)> Lists);

    private static readonly Dictionary<string, EndPlaces> s_endings = new()
    {
        ["Europa"] = new(0x171EB4, new[] { 0x2F4D08, 0x2F5204, 0x2F58A8 }, 0x439A58, 0x43B448, new()
        {
            ["en"] = (0x184754, 0x185564, 0x1854E0, 0x1850E0, 0x18433C, 0x436448, 0x437448),
            ["fr"] = (0x187788, 0x188674, 0x1885F0, 0x1881F0, 0x1872C4, 0x432048, 0x437C48),
            ["de"] = (0x18A6C8, 0x18B58C, 0x18B508, 0x18B108, 0x18A2C0, 0x432048, 0x438448),
            ["es"] = (0x18D82C, 0x18E72C, 0x18E6A8, 0x18E2A8, 0x18D378, 0x432048, 0x437C48),
            ["it"] = (0x19084C, 0x1917A4, 0x191720, 0x191320, 0x190410, 0x432048, 0x437C48),
        }),
        ["USA"] = new(0x171EB4 - 0x1868, new[] { 0x279684, 0x279B88, 0x27A228 }, 0x3BDD68, 0x3BF758, new()
        {
            ["en"] = (0x197DA0, 0x198B9C, 0x198B18, 0x19872C, 0x197978, 0x3BA758, 0x3BB758),
        }),
        ["Japan"] = new(0x171EB4 - 0x468, new[] { 0x292AB8, 0x292FB4, 0x293658 }, 0x3E1C00, 0x3E35F0, new()
        {
            ["ja"] = (0x183D64, 0x184BA0, 0x184B1C, 0x18471C, 0x183984, 0x3CF1EC, 0x3E0DF0),
        }),
    };

    private EndPlaces End => s_endings[_at.Name];
    private (int Titles, int Count, int Marks, int Rows, int Digits, int Letters, int Extra) EndList(string language) =>
        End.Lists.TryGetValue(language, out var own) ? own : End.Lists.Values.First();

    /// <summary>
    /// Eine Szene. Room: draussen die Nummer des Ausgangs, drinnen der Raum. Scroll, Link, Camera: wo Bild und Kamera beginnen. To, Step: wohin das Bild
    /// wandert, alle zwei Bilder ein Schritt. Like: drinnen ein gewoehnlicher Eingang mit denselben Waenden. Time: Dauer in Bildern. Figures: wo die Figuren stehen (volle Weltkoordinaten), Ways: Blickrichtungen.
    /// </summary>
    public sealed record EndScene(bool Outdoors, int Room, int Area, int ScrollX, int ScrollY, int LinkX, int LinkY, int CameraX, int CameraY, int Turn1, int Turn3, int Map,
        int Like, int Sheets, int Colors, int ToX, int ToY, int StepX, int StepY, int Time, (int X, int Y)[] Figures, int[] Ways)
    {
        public int Left => Outdoors ? (Area & 7) * 0x200 : (Room & 15) * 0x200;
        public int Top => Outdoors ? (Area >> 3 & 7) * 0x200 : (Room >> 4) * 0x200;

        /// <summary>
        /// Die Stelle fuer das groessere Bild des Spiels: Die Werte der ROM gelten fuer 240 x 160, hier sind es 256 x 224. Das Bild des GBA sitzt genau in der Mitte,
        /// in den Raeumen der Bosse steht damit der ganze Raum im Bild. Ueber den Rand des Gebiets geht es nicht hinaus und
        /// drinnen nicht tiefer als im Spiel selbst: dort endet das Bild an der unteren Mauer (16 Zeilen unter dem Anfang des Raumviertels).
        /// </summary>
        public (int X, int Y) View(int x, int y) => (Math.Max(Left, x - (256 - 240) / 2), Math.Min(Math.Max(Top, y - (224 - 160) / 2), Outdoors ? 0xFFFF : (ScrollY & 0xFF00) + 0x10));
    }

    private const int FirstDark = 0x14, DarkScenes = 18;

    /// <summary>Die 18 Szenen, von der Ankunft am Palast der Dunkelheit bis zu Ganon.</summary>
    public List<EndScene> EndScenes()
    {
        var all = new List<EndScene>();
        int at = End.Scenes, sheets = at + 0x4C, colors = at + 0x72, toY = at + 0x1D4, toX = at + 0x220, stepY = at + 0x26C, stepX = at + 0x2B8, time = at + 0x304;
        int xs = at + 0x7A0, ys = at + 0x838, last = at + 0x8D0, ways = at + 0x1166;
        int exits = _at.Entrances + 0x14F2F0 - 0x152690;                     // liegt in jeder Fassung gleich weit davor
        for (int n = FirstDark; n < FirstDark + DarkScenes; n++)
        {
            int id = Word(at + 2 * n), row, area, sx, sy, lx, ly, cx, cy, turn1 = 0, turn3 = 0, map = 0, like = 0;
            bool outdoors = id >= 0x1000;
            if (outdoors)
            {
                row = exits;
                while (Word(row) != id) row += 0x34;
                (area, sx, sy, ly, lx, cy, cx) = (_rom[row + 2], Word(row + 0x14), Word(row + 0x16), Word(row + 0x18), Word(row + 0x1A), Word(row + 0x1C), Word(row + 0x1E));
                (turn1, turn3) = (Word(row + 0x20), Word(row + 0x22));
            }
            else
            {
                row = _at.Entrances + 0x2C * id;
                (area, sx, sy, ly, lx, cy, cx) = (0, Word(row + 0x12), Word(row + 0x14), Word(row + 0x16), Word(row + 0x18), Word(row + 0x1A), Word(row + 0x1C));
                id = Word(row);
                while (_rom[_at.Entrances + 0x2C * like + 30] != _rom[row + 30]) like++;
            }
            int left = outdoors ? (area & 7) * 0x200 : (id & 15) * 0x200, top = outdoors ? (area >> 3 & 7) * 0x200 : (id >> 4) * 0x200;
            if (outdoors) map = (Math.Max(top, sy - 32) - top >> 4) * 0x80 + (Math.Max(left, sx - 8) - left >> 4) * 2;       // wo das Bild in der Karte beginnt; das GBA zaehlt hier anders als das SNES
            var figures = new (int X, int Y)[(sbyte)_rom[last + n] + 1];
            for (int i = 0; i < figures.Length; i++) figures[i] = (left + Word(Pointer(xs + 4 * n) + 2 * i), top + Word(Pointer(ys + 4 * n) + 2 * i));
            all.Add(new EndScene(outdoors, id, area, sx, sy, lx, ly, cx, cy, turn1, turn3, map, like, _rom[sheets + n], _rom[colors + n], Word(toX + 2 * n), Word(toY + 2 * n),
                (short)Word(stepX + 2 * n), (short)Word(stepY + 2 * n), Word(time + 2 * n), figures, Enumerable.Range(0, 5).Select(i => (int)_rom[ways + i]).ToArray()));
        }
        return all;
    }

    /// <summary>Die 18 Ueberschriften, je 256 x 16: die Kachelreihen 22 und 23 des Bilds.</summary>
    public ModImage EndTitles(string language)
    {
        var at = EndList(language);
        var draw = EndTiles(language);
        int from = _at.Name == "Europa" && language != "en" ? 0x7800 : 0x6000;
        var to = new uint[256 * 16 * DarkScenes];
        for (int n = 0; n < DarkScenes; n++)
            for (int p = Pointer(at.Titles + 4 * n); Word(p) != 0xFFFF; p += 4 + (Word(p + 2) + 1 >> 1) * 2)
            {
                int place = Word(p) - from, row = place / 32 - 22;
                if (row is 0 or 1) for (int i = 0; i < Word(p + 2) + 1 >> 1; i++) draw(to, 256, (place % 32 + i) * 8, (n * 2 + row) * 8, Word(p + 4 + 2 * i));
            }
        return new ModImage(256, 16 * DarkScenes, to, 256, 16);
    }

    /// <summary>Die Liste ohne ihre Zahlen, in Stuecken von 256 x 256.</summary>
    public ModImage EndList(string language, out int rows)
    {
        var at = EndList(language);
        var draw = EndTiles(language);
        rows = Word(at.Count);
        int high = (rows + 31) / 32 * 256;
        var to = new uint[256 * high];
        for (int n = 0; n < rows; n++)
        {
            int p = Pointer(at.Rows + 4 * n);
            if (Word(p) != 0xFFFF) for (int i = 0; i < Word(p + 2) + 1 >> 1; i++) draw(to, 256, (Word(p) + i) * 8, n * 8, Word(p + 4 + 2 * i));
        }
        return new ModImage(256, high, to, 256, 256);
    }

    /// <summary>In welcher Zeile der Liste die 33 Zahlen stehen (je zwei Zeilen hoch).</summary>
    public int[] EndRows(string language)
    {
        var at = EndList(language);
        var rows = Enumerable.Range(0, Word(at.Count)).Select(n => Pointer(at.Rows + 4 * n)).ToList();
        return Enumerable.Range(0, 33).Select(i => rows.IndexOf(Pointer(at.Marks + 4 * i))).ToArray();
    }

    /// <summary>Die Ziffern 0 bis 9 und der Doppelpunkt, je 8 x 16.</summary>
    public ModImage EndDigits(string language)
    {
        var at = EndList(language);
        var draw = EndTiles(language);
        var to = new uint[11 * 8 * 16];
        for (int i = 0; i < 11; i++)
        {
            draw(to, 88, i * 8, 0, Word(at.Digits + 2 * (i == 10 ? 20 : i)));
            draw(to, 88, i * 8, 8, Word(at.Digits + 2 * (i == 10 ? 21 : 10 + i)));
        }
        return new ModImage(88, 16, to, 8, 16);
    }

    // Der Bildspeicher, wie ihn B96CC fuellt, und eine Kachel daraus (Kartenwort: Nummer, gespiegelt, Farbreihe)
    private Action<uint[], int, int, int, int> EndTiles(string language)
    {
        var at = EndList(language);
        var tiles = new byte[0x8000];
        void Put(byte[] from, int start, int length, int to) => Array.Copy(from, start, tiles, to, length);
        int into = 0x5600;
        foreach (int sheet in End.Sheets) { var data = Unpack(sheet); Put(data, 0, Math.Min(data.Length, tiles.Length - into), into); into = into == 0x5600 ? 0x6000 : 0x7000; }
        if (_at.Name == "Japan") Kana(at.Letters, tiles);
        else Put(_rom, at.Letters, at.Letters is 0x432048 ? 0x1400 : 0x1000, 0x4000);
        Put(_rom, at.Extra, 0x800, 0x5000);
        var colors = new uint[256];
        for (int row = 0; row < 8; row++) for (int i = 0; i < 4; i++) colors[row * 4 + i] = Rgb(Word(End.Low + 0x20 * row + 2 * i));
        for (int i = 0; i < 128; i++) colors[128 + i] = Rgb(Word(End.High + 2 * i));
        return (to, wide, x, y, word) =>
        {
            int tile = 0x4000 + (word & 1023) * 32 & 0x7FFF;
            for (int i = 0; i < 64; i++)
            {
                int px = i & 7, py = i >> 3, sx = (word & 0x400) != 0 ? 7 - px : px, sy = (word & 0x800) != 0 ? 7 - py : py;
                int color = tiles[tile + sy * 4 + (sx >> 1)] >> (sx & 1) * 4 & 15;
                if (color != 0 && x + px >= 0 && x + px < wide) to[(y + py) * wide + x + px] = colors[(word >> 12) * 16 + color];
            }
        };
    }

    private static uint Rgb(int c)
    {
        uint r = (uint)(c & 31), g = (uint)(c >> 5 & 31), b = (uint)(c >> 10 & 31);
        return 0xFF000000 | (b << 3 | b >> 2) << 16 | (g << 3 | g >> 2) << 8 | r << 3 | r >> 2;
    }

    // Die japanische Fassung schneidet ihre schmalen Zeichen beim Laden aus der grossen Schrift (12A490 der Europa-Fassung)
    private void Kana(int letters, byte[] tiles)
    {
        var made = new byte[0x4000];
        for (int from = 0x1400, to = 0; from <= 0x1BFF; from += 0x10, to += 8)
        {
            if ((from & 0x80) != 0) from += 0x80;
            if ((to & 0x80) != 0) to += 0x80;
            int a = letters + from * 4, b = to * 4 + 8;
            for (int row = 2; row < 16; row++)
            {
                uint line = BitConverter.ToUInt32(_rom, a) >> 4 | BitConverter.ToUInt32(_rom, a + 0x20) << 28;
                BitConverter.TryWriteBytes(made.AsSpan(b), line);
                if (row == 7) b += 0x1E0;
                if (row == 9) a += 0x1E0;
                (a, b) = (a + 4, b + 4);
            }
        }
        Array.Copy(made, 0, tiles, 0x4000, 0x1000);
    }
}
