using System.Security.Cryptography;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Liest Raeume aus der GBA-ROM des Spielers. Hier stehen nur Fundstellen, nie Inhalte aus dem Spiel.
/// Fassungen: Europa (AZLP), USA (AZLE), Japan (AZLJ).
/// </summary>
public sealed partial class GbaRom
{
    private const int Rooms = 304;

    /// <summary>Wo die Tabellen in einer Fassung liegen. Sheets: das erste Hintergrundblatt.</summary>
    private sealed record Places(string Name, string Sha1, int Maps, int Headers, int Sheets, int MainSets, int ExtraSets,
        int ColorSets, int Colors, int CommonKinds, int ExtraKinds, int TextKey, int[] Texts, int Entrances, int Hud,
        int Figures, int FigureSets, int LikeLike, int FigureColors, int Poses, int PoseTiles, int LinkTiles, int LinkColors);

    private static readonly Places[] s_known =
    {
        new("Europa", "3BB7F97ADA7D60D8D334B271084EFFD1DB853B32",
            0x1630A4, 0x1657EC, 0x2A68C0, 0x2A6C6C, 0x2A6FD4, 0x2A73DC, 0x439C48, 0x15F8E0, 0x15FF60, 0x182538, new[] { 0x1917AC, 0x1A684C, 0x1B994C, 0x1CFA8C, 0x1E4AAC }, 0x152690, 0x2F58A8, 0x2A4550, 0x2A6D94, 0x2AFF9C, 0x4394CA, 0x16A94C, 0x2A613C, 0x2A7F9C, 0x17EF08),
        new("USA", "A272055ABBBF6C26B0CD54C87395D01699589161",
            0x1618D8, 0x164020, 0x22B150, 0x22B4FC, 0x22B864, 0x22BC6C, 0x3BDF58, 0x15E114, 0x15E794, 0x180CD0, new[] { 0x180CE8 }, 0x150EC4, 0x27A228, 0x228DF0, 0x22B624, 0x23482C, 0x3BD7DA, 0x169180, 0x22A9DC, 0x22C82C, 0x17D6A0),
        new("Japan", "FB3803F6A806154DC93541D17A6D53203CB339EE",
            0x162C3C, 0x165384, 0x244670, 0x244A1C, 0x244D84, 0x24518C, 0x3E1DF0, 0x15F478, 0x15FAF8, 0x1820D0, Array.Empty<int>(), 0x152228, 0x293658, 0x242300, 0x244B44, 0x24DD4C, 0x3E1672, 0x16A4E4, 0x243EEC, 0x245D4C, 0x17EAA0),
    };

    private readonly Places _at;
    private readonly byte[] _rom;
    private GbaRom(byte[] rom, Places at) => (_rom, _at) = (rom, at);

    /// <summary>Die Fassung der ROM.</summary>
    public string Region => _at.Name;
    public string Sha1 => _at.Sha1;
    internal byte[] Bytes => _rom;

    public static GbaRom Open(byte[] file, out Func<string> problem)
    {
        problem = null;
        if (file.Length < 0xC0 || System.Text.Encoding.ASCII.GetString(file, 0xAC, 3) != "AZL")
            problem = () => Say.Two("Das ist nicht A Link to the Past & Four Swords für den GBA.", "This is not A Link to the Past & Four Swords for the GBA.");
        else
        {
            string sha1 = Convert.ToHexString(SHA1.HashData(file));
            if (s_known.FirstOrDefault(k => k.Sha1 == sha1) is { } at) return new GbaRom(file, at);
            problem = () => Say.Two("Diese ROM ist verändert oder unbekannt.\nIhre Prüfsumme (SHA-1): {0}\nEs gehen nur diese drei Fassungen, unverändert:\n",
                "This ROM has been changed or is unknown.\nIts checksum (SHA-1): {0}\nOnly these three versions work, unchanged:\n", sha1) + string.Join("\n", s_known.Select(k => $"{Say.Region(k.Name)}: {k.Sha1}"));
        }
        return null;
    }

    private int Word(int at) => _rom[at] | _rom[at + 1] << 8;
    private int Pointer(int at) => (int)(BitConverter.ToUInt32(_rom, at) - 0x08000000);

    /// <summary>
    /// Die zehn Ziffern der Anzeige und das Zeichen fuer halbe Magie, 8 x 8, Farbnummern 0 bis 3. Das Blatt hat dieselbe Ordnung wie das des SNES-Spiels (6B),
    /// nur sind die vier Farben je Kachel schon in eine der vier Farbgruppen verschoben.
    /// </summary>
    public byte[][] Digits()
    {
        // dahinter das "1/2" ueber der Magieleiste: Kacheln F7, 51, FA. 51 liegt im Blatt des Menues, das in jeder Fassung direkt davor steht
        int menu = _at.Hud - 4;
        while (_rom[menu] != 0x10 || _rom[menu + 1] != 0 || _rom[menu + 2] != 0x10 || _rom[menu + 3] != 0) menu -= 4;
        byte[] hud = Unpack(_at.Hud), other = Unpack(menu);
        byte[] Tile(byte[] sheet, int t) => Enumerable.Range(0, 64).Select(i => (byte)(sheet[t * 32 + i / 2] >> (i & 1) * 4 & 3)).ToArray();
        return Enumerable.Range(16, 10).Select(t => Tile(hud, t)).Append(Tile(hud, 0x77)).Append(Tile(other, 0x51)).Append(Tile(hud, 0x7A)).ToArray();
    }

    /// <summary>
    /// Der neunte Landeplatz der Floete: Gebiet, X und Y von Link. Die Tafel (Europa 1522E4, je 20 Byte) beginnt in jeder Fassung
    /// mit denselben acht Plaetzen.
    /// </summary>
    public ushort[] FluteSpot()
    {
        int table = _rom.AsSpan().IndexOf(new byte[] { 3, 0, 9, 6, 0xF0, 2, 0x33, 3, 0x78, 6 }), ninth = table + 8 * 20;
        if (table < 0) throw new InvalidDataException("Die Landeplaetze der Floete fehlen");
        return new[] { (ushort)Word(ninth), (ushort)Word(ninth + 8), (ushort)Word(ninth + 6) };
    }

    /// <summary>
    /// Die Buchstaben der Etage (<see cref="FloorSign.Letters"/>), je 8 x 16, Farbnummern: 6 weiss, 7 schwarzer Rand. Sie liegen in den Blaettern des Menues,
    /// oben und unten getrennt: 561 deutsch, 558 franzoesisch, 564 spanisch, 567 italienisch, 555 englisch, die Ziffern in 554; in jeder Fassung an derselben Stelle der Tabelle.
    /// Die Ziffern stehen in der Tabelle 16F88C (oben) und 16F8A2 (unten): 3 und 8 sind oben und unten dieselbe Kachel, unten gespiegelt (hier: negativ).
    /// </summary>
    public byte[] FloorLetters()
    {
        var pieces = new List<(int Sheet, int Upper, int Lower)> { (561, 0x0D, 0x1D), (561, 0x0E, 0x1E), (561, 0x0F, 0x1F), (554, 0x1E, 0x20), (554, 0x0F, 0x1F),
            (554, 0x08, 0x18), (554, 0x09, 0x19), (554, 0x09, -0x09), (554, 0x0A, 0x1A), (554, 0x0B, 0x1B), (554, 0x0C, 0x1C), (554, 0x0D, 0x18), (554, 0x1D, -0x1D), (555, 0x0F, 0x1F) };
        for (int i = 0x0A; i < 0x10; i++) pieces.Add((558, i, i + 16));
        for (int i = 0x0C; i < 0x10; i++) pieces.Add((564, i, i + 16));
        for (int i = 0x0C; i < 0x10; i++) pieces.Add((567, i, i + 16));
        var to = new byte[pieces.Count * 128];
        for (int n = 0; n < pieces.Count; n++)
        {
            var data = Unpack(Pointer(_at.Sheets + 4 * pieces[n].Sheet));
            for (int i = 0; i < 128; i++)
            {
                int tile = i < 64 ? pieces[n].Upper : pieces[n].Lower, k = i & 63;
                if (tile < 0) (tile, k) = (-tile, k ^ 56);
                to[n * 128 + i] = (byte)(data[tile * 32 + k / 2] >> (k & 1) * 4 & 15);
            }
        }
        return to;
    }

    /// <summary>Eine Figur eines Raums, wie das Spiel sie speichert: Zeile, Spalte (mit Stockwerk und Unterart), Nummer.</summary>
    public sealed record Figure(byte Row, byte Column, byte Type)
    {
        public int X => Column & 31;
        public int Y => Row & 31;
        /// <summary>Eine Falle des Raums (herabfallender Boden ...), keine Figur.</summary>
        public bool IsTrap => Column >= 0xE0;
    }

    /// <summary>Was die 16 Waffenarten jeder Figur antun (je eine Zeile 0 bis 7 der Schadenstabelle). Es liegt genau vor dieser Tabelle, 16 Byte je Figur; ohne Fund: null.</summary>
    public byte[] Wounds()                            // alle auf einmal
    {
        int table = _rom.AsSpan().IndexOf(new byte[] { 0, 1, 32, 255, 252, 251, 0, 0, 0, 2, 64, 4 }) - 0x1000;
        return table < 0 ? null : _rom[table..(table + 0x1000)];
    }

    /// <summary>Die Figuren eines Raums (16-Pixel-Kacheln).</summary>
    public List<Figure> Figures(int room)
    {
        var all = new List<Figure>();
        for (int at = Pointer(_at.Figures + 4 * room) + 1; _rom[at] != 0xFF; at += 3) all.Add(new(_rom[at], _rom[at + 1], _rom[at + 2]));
        return all;
    }

    /// <summary>Werden die Figuren des Raums nach Stockwerk sortiert? Das Byte vor ihrer Liste, wie im SNES-Spiel; im Palast nur in BD.</summary>
    public bool SortsFigures(int room) => _rom[Pointer(_at.Figures + 4 * room)] != 0;

    /// <summary>Der Grafiksatz der Figuren eines Raums: seine Nummer und seine vier Blaetter (FF: das vorige bleibt). Die Nummern sind die des SNES-Spiels.</summary>
    public (byte Set, byte[] Sheets) FigureSet(int room)
    {
        byte set = _rom[Pointer(_at.Headers + 4 * room) + 3];
        return (set, _rom.AsSpan(_at.FigureSets + 4 * (set + 0x40), 4).ToArray());
    }

    /// <summary>Die Farbreihe, in die jede getroffene Figur wechselt.</summary>
    public uint[] HitColors() => Enumerable.Range(0, 16).Select(i =>
    {
        int v = Word(_at.Colors + 0x1900 + 2 * i);
        uint Up(int n) => (uint)((n & 31) << 3 | (n & 31) >> 2);
        return 0xFF000000 | Up(v >> 10) << 16 | Up(v >> 5) << 8 | Up(v);
    }).ToArray();

    /// <summary>
    /// Die drei Helligkeitskurven, je 32 Stufen (Europa 2A75D6): Das GBA schickt jede Farbe beim Laden durch die Kurve, die im Menue des Spiels
    /// eingestellt ist (1346F8, Wahl im Speicher bei 3000007). 0: wie sie ist, 1: heller, so ab Werk (14DE8F), 2: mit mehr Kontrast.
    /// </summary>
    public ushort[] Curves() => Enumerable.Range(0, 3 * 32).Select(i => (ushort)Word(_at.ColorSets + 0x1FA + 2 * i)).ToArray();

    /// <summary>Die Farben der Raeume in der Ordnung des SNES-Spiels: 17 Saetze zu 6 Reihen zu 15 (der achtzehnte und die folgenden sind dort leer).</summary>
    public ushort[] RoomColors() => Enumerable.Range(0, 17 * 90).Select(i => (ushort)Word(_at.Colors + i / 90 * 192 + i % 90 / 15 * 32 + 2 * (1 + i % 15))).ToArray();

    /// <summary>Die Farben der Gebiete, der dritte Satz: 13 Reihen zu 7, ohne die erste (auf dem GBA leer).</summary>
    public ushort[] AreaColors() => Enumerable.Range(0, 13 * 7).Select(i => (ushort)Word(_at.Colors + 0x1022 + i / 7 * 32 + 2 * (i % 7))).ToArray();

    /// <summary>Maple aus der Hexenhuette: zwei Bilder nebeneinander, je 16 x 28. Der Koerper (Kachel 4C, dann 4E) liegt 12 Pixel tiefer und vor dem Kopf (4A), Farbreihe 3 der Lichtwelt.</summary>
    public ModImage Maple()
    {
        var sheet = Unpack(_at.LikeLike);
        var colors = FigureColors().Light;
        var picture = new uint[32 * 28];
        void Put(int tile, int left, int top)
        {
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    int c = sheet[(tile + (y >> 3) * 32 + (x >> 3)) * 32 + (y & 7) * 4 + (x & 7) / 2] >> (x & 1) * 4 & 15;
                    if (c != 0) picture[(top + y) * 32 + left + x] = Rgb(colors[30 + c - 1]);
                }
        }
        for (int frame = 0; frame < 2; frame++) { Put(0x4A, frame * 16, 0); Put(0x4C + 2 * frame, frame * 16, 12); }
        return new ModImage(32, 28, picture, 16, 28);
    }

    /// <summary>Der Raubschleim: zwei Bilder nebeneinander, je 16 x 16. Die linke Haelfte ist gezeichnet, die rechte ihr Spiegelbild.</summary>
    public ModImage LikeLike(bool struck)
    {
        var sheet = Unpack(_at.LikeLike);
        var picture = new uint[32 * 16];
        for (int frame = 0; frame < 2; frame++)
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 8; x++)
                {
                    int tile = 4 + frame + (y >> 3) * 32, c = sheet[tile * 32 + (y & 7) * 4 + x / 2] >> (x & 1) * 4 & 7;
                    if (c == 0) continue;
                    int v = Word(struck ? _at.Colors + 0x1900 + 2 * c : _at.FigureColors + 2 * (c - 1));
                    uint Up(int n) => (uint)((n & 31) << 3 | (n & 31) >> 2);
                    picture[y * 32 + frame * 16 + x] = picture[y * 32 + frame * 16 + 15 - x] = 0xFF000000 | Up(v >> 10) << 16 | Up(v >> 5) << 8 | Up(v);
                }
        return new ModImage(32, 16, picture, 16, 16);
    }

    /// <summary>Die drei Schilde, wie sie am Boden liegen: nebeneinander, je 16 x 16, als Nummern der Farben. Der erste ist nur 8 breit (Kacheln 206, 207, 209).</summary>
    public byte[] DroppedShields()
    {
        var sheet = Unpack(_at.LikeLike);
        var marks = new byte[48 * 16];
        foreach (var (kind, tile, wide) in new[] { (0, 6, 8), (1, 7, 16), (2, 9, 16) })
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < wide; x++)
                    marks[y * 48 + kind * 16 + x] = (byte)(sheet[(tile + (y >> 3) * 32 + (x >> 3)) * 32 + (y & 7) * 4 + (x & 7) / 2] >> (x & 1) * 4 & 15);
        return marks;
    }

    // Farben eines der vier Schwerter: vier Reihen zu 16 hintereinander, gruen, rot, blau, violett
    private uint SwordColor(int sword, int c)
    {
        int v = Word(_at.Colors + 0x1A20 + 32 * sword + 2 * c);
        uint Up(int n) => (uint)((n & 31) << 3 | (n & 31) >> 2);
        return 0xFF000000 | Up(v >> 10) << 16 | Up(v >> 5) << 8 | Up(v);
    }

    /// <summary>Die vier Schwerter, wie sie im Sockel stecken: vier Bilder nebeneinander, je 16 x 32.</summary>
    public ModImage PedestalSwords() => Swords(Unpack(_at.LikeLike), 32, (x, y) => (y < 16 ? 0x40 : 0x42) + x / 8 + (y >> 3 & 1) * 32);

    /// <summary>Das kleine Schwert, das Link hochhaelt, in den vier Farben: je 16 x 16, das Schwert in der Mitte.</summary>
    public ModImage HeldSwords() => Swords(Unpack(Pointer(_at.Sheets - 0x10 + 4 * 212)), 16, (x, y) => x is < 4 or > 11 ? -1 : 0xE + (y >> 3) * 16, 4);

    /// <summary>Die vier Schwerter, wie sie vor und nach dem Endkampf fliegen: vier Bilder nebeneinander, je 16 x 32.</summary>
    public ModImage FlyingSwords() => Swords(Unpack(_at.LikeLike), 32, (x, y) => y < 16 ? 0x40 + x / 8 + (y >> 3) * 32 : x < 8 ? -1 : 0x44 + (y >> 3 & 1) * 32);

    /// <summary>
    /// Einer der vier Links in allen Haltungen (Bilder zu 64 x 64, sein Platz bei 24, 28). Er ist aus Links eigenen Kacheln und Haltungen
    /// zusammengesetzt (Europa A75CC), traegt Links jetziges Schwert und Schild und die Farben <paramref name="who"/>; 4: grau, getroffen.
    /// </summary>
    public ModImage EvilLink(int who, (int Group, int Way, int Step)[] poses, int sword, int shield)
    {
        const int size = 64, across = 16;
        int high = (poses.Length + across - 1) / across * size, wide = across * size;
        var picture = new uint[wide * high];
        static uint Rgb(int v) { uint Up(int n) => (uint)((n & 31) << 3 | (n & 31) >> 2); return 0xFF000000 | Up(v >> 10) << 16 | Up(v >> 5) << 8 | Up(v); }
        var own = new uint[16];
        var blade = new uint[16];
        int bladeAt = _at.Colors - 0x200 + 2 * Word(_at.LinkTiles - 0xC38 + 2 * sword);
        for (int i = 0; i < 16; i++)
        {
            own[i] = who == 4 ? Rgb(Word(_at.Colors + 0x1900 + 2 * i)) : Rgb(Word(_at.LinkColors + 32 * who + 2 * i));
            blade[i] = who == 4 ? own[i] : i is >= 8 and < 12 ? Rgb(Word(bladeAt + 2 * (i - 8))) : 0xFF000000;
        }
        var gear = Gear(sword, shield);
        int Table(int europe) => _at.Poses + europe - 0x16A94C;
        int Small(int europe) => _at.PoseTiles + europe - 0x2A613C;
        for (int n = 0; n < poses.Length; n++)
        {
            var (group, way, step) = poses[n];
            int pose = Word(Table(0x16C8E4) + group * 2 + Word(Table(0x16CA24) + way)) + step, order = _rom[Table(0x16C6DE) + pose];
            int Slot(int table) => _rom[(int)(BitConverter.ToUInt32(_rom, Table(table)) & 0x1FFFFFF) + order];
            var pieces = new List<(int Slot, int X, int Y, int Size, byte[] From, int At, int Row, bool Turned, bool Upside, uint[] Colors)>();
            int i = _rom[Table(0x16B4AE) + pose];
            if (i <= 0x1C)
            {
                int wideness = _rom[Table(0x16CBD3) + i] >> 1 == 1 ? 16 : 8, from = Word(Small(0x2A613C) + (_rom[Table(0x16CB7A) + i] & ~1)) - 0x8000;
                int left = (sbyte)_rom[Table(0x16BABD) + pose], top = (sbyte)_rom[Table(0x16B8B8) + pose] - 4;
                for (int q = 0, seen = 0; q < 3; q++)
                {
                    int entry = Word(Table(0x16ACFA) + 2 * (i * 3 + q)), tile = entry & 0x1FF;
                    if (entry == 0xFFFF) continue;
                    int at = (tile & 0x20) != 0 ? from + (tile - 0x25) * 32 + 0x180 : from + (tile - 5 & 15) * 32;
                    pieces.Add((Slot(0x16CACC) + 4 * seen++, left + q % 2 * 8, top + q / 2 * 8, wideness, gear, at, 0x180, (entry & 0x4000) != 0, (entry & 0x8000) != 0, (entry >> 9 & 7) == 0 ? own : blade));
                }
            }
            i = _rom[Table(0x16B6B3) + pose];
            if (i < 8)
            {
                int entry = Word(Table(0x16AED4) + 6 * i);
                pieces.Add((Slot(0x16CADC), (sbyte)_rom[Table(0x16C0B7) + pose], (sbyte)_rom[Table(0x16BEB2) + pose] - 5, 16, gear,
                    Word(Small(0x2A614C) + (_rom[Table(0x16CB5E) + i] & ~1)) - 0x8000, 0xC0, (entry & 0x4000) != 0, (entry & 0x8000) != 0, own));
            }
            int body = Word(Table(0x16AF6C) + 2 * pose), place = Table(0x16A94C) + 3 * body, flips = _rom[place + 2], slot = Slot(0x16CAD4);
            if ((flips & 0xF0) != 0xF0) pieces.Add((slot, (sbyte)_rom[place + 1], (sbyte)_rom[place] - 4, 16, _rom, _at.LinkTiles + Word(Small(0x2A629C) + 2 * body) - 0x8000, 0x200, (flips & 0x40) != 0, (flips & 0x80) != 0, own));
            if ((flips & 15) != 15) pieces.Add((slot + 4, 0, 4, 16, _rom, _at.LinkTiles + Word(Small(0x2A6506) + 2 * body) - 0x8000, 0x200, (flips & 4) != 0, (flips & 8) != 0, own));
            // was weiter vorn in der Liste steht, liegt vorn
            foreach (var p in pieces.OrderByDescending(p => p.Slot))
                for (int y = 0; y < p.Size; y++)
                    for (int x = 0; x < p.Size; x++)
                    {
                        int at = p.At + (y >> 3) * p.Row + (x >> 3) * 32 + (y & 7) * 4 + (x & 7) / 2;
                        if (at < 0 || at >= p.From.Length) continue;
                        int c = p.From[at] >> (x & 1) * 4 & 15, px = 24 + p.X + (p.Turned ? p.Size - 1 - x : x), py = 28 + p.Y + (p.Upside ? p.Size - 1 - y : y);
                        if (c != 0 && px is >= 0 and < size && py is >= 0 and < size) picture[(n / across * size + py) * wide + n % across * size + px] = p.Colors[c];
                    }
        }
        return new ModImage(wide, high, picture, size, size);
    }

    // Schwert und Schild der getragenen Stufe, wie das Spiel sie in den Speicher legt (Europa 1304E0, 130F14)
    private byte[] Gear(int sword, int shield)
    {
        var to = new byte[0x1000];
        byte[] blades = Unpack(_at.LinkTiles + 0x27ABC), shields = Unpack(_at.LinkTiles + 0x27DE0);
        int at = 2 * Word(_at.LinkTiles - 0xDE4 + 2 * sword);
        if (at == 0)
        {
            Array.Copy(blades, 0, to, 0x380, 0x180);
            Array.Copy(blades, 0x200, to, 0x500, 0x180);
        }
        else
        {
            Array.Copy(blades, at, to, 0x380, 0x80);
            Array.Copy(blades, 0x400, to, 0x400, 0x100);
            Array.Copy(blades, 0x200 + at, to, 0x500, 0x80);
            Array.Copy(blades, 0x600, to, 0x580, 0x100);
        }
        at = 2 * Word(_at.LinkTiles - 0xDDA + 2 * shield);
        Array.Copy(shields, at, to, 0x680, 0xC0);
        Array.Copy(shields, 0x200 + at, to, 0x740, 0xC0);
        return to;
    }

    private ModImage Swords(byte[] sheet, int high, Func<int, int, int> tileAt, int right = 0)
    {
        var picture = new uint[64 * high];
        for (int sword = 0; sword < 4; sword++)
            for (int y = 0; y < high; y++)
                for (int x = 0; x < 16; x++)
                {
                    int tile = tileAt(x, y), px = x - right & 7;
                    if (tile < 0) continue;
                    int c = sheet[tile * 32 + (y & 7) * 4 + px / 2] >> (px & 1) * 4 & 15;
                    if (c != 0) picture[y * 64 + sword * 16 + x] = SwordColor(sword, c);
                }
        return new ModImage(64, high, picture, 16, high);
    }

    /// <summary>Entpackt einen LZ77-Block des GBA.</summary>
    /// <summary>
    /// Die vier festen Farbreihen der Figuren (1 bis 4), je 15 Farben: erst die der Lichtwelt, dann die der Schattenwelt. Gefunden an der ersten Reihe,
    /// sie steht in jeder Fassung gleich in der ROM, je Reihe 16 Plaetze (EU: 43944A).
    /// </summary>
    public (ushort[] Light, ushort[] Dark) FigureColors()
    {
        var first = new byte[10];
        int[] row = { 31 | 31 << 5 | 31 << 10, 25 | 6 << 5 | 2 << 10, 7 | 16 << 5 | 7 << 10, 10 | 22 << 5 | 18 << 10, 5 | 5 << 5 | 5 << 10 };
        for (int i = 0; i < 5; i++) (first[2 * i], first[2 * i + 1]) = ((byte)row[i], (byte)(row[i] >> 8));
        int at = _rom.AsSpan().IndexOf(first);          // die erste Fundstelle ist ein anderer Satz: es zaehlt die, der die Schattenwelt mit derselben Anfangsfarbe folgt
        while (at >= 0 && !_rom.AsSpan(at + 128, 4).SequenceEqual(first.AsSpan(0, 4)))
            at = _rom.AsSpan(at + 2).IndexOf(first) is >= 0 and var next ? at + 2 + next : -1;
        if (at < 0) return (new ushort[60], new ushort[60]);
        ushort[] Rows(int from) => Enumerable.Range(0, 60).Select(i => (ushort)Word(from + 32 * (i / 15) + 2 * (i % 15))).ToArray();
        return (Rows(at), Rows(at + 128));
    }

    /// <summary>Ein ganzes Figurenblatt (Nummern wie im SNES-Spiel), so gepackt, wie das SNES-Spiel es speichert: 64 Kacheln zu 24 Byte.</summary>
    public byte[] FigureSheet(int sheet)
    {
        var data = Unpack(Pointer(_at.Sheets - 0x10 + 4 * (0x79 + sheet)));
        var made = new byte[64 * 24];
        for (int i = 0; i < 64 * 64; i++)
        {
            int c = data[i / 2] >> (i & 1) * 4 & 7, tile = i >> 6, y = i >> 3 & 7, bit = 7 - (i & 7), at = tile * 24;
            made[at + 2 * y] |= (byte)((c & 1) << bit);
            made[at + 2 * y + 1] |= (byte)((c >> 1 & 1) << bit);
            made[at + 16 + y] |= (byte)((c >> 2 & 1) << bit);
        }
        return made;
    }

    private byte[] Unpack(int at)
    {
        if (_rom[at] != 0x10) throw new InvalidDataException($"Kein LZ77-Block bei {at:X}");
        var to = new byte[_rom[at + 1] | _rom[at + 2] << 8 | _rom[at + 3] << 16];
        at += 4;
        for (int n = 0; n < to.Length;)
        {
            int flags = _rom[at++];
            for (int bit = 0x80; bit != 0 && n < to.Length; bit >>= 1)
                if ((flags & bit) == 0) to[n++] = _rom[at++];
                else
                {
                    int a = _rom[at++], b = _rom[at++], back = ((a & 15) << 8 | b) + 1;
                    for (int k = (a >> 4) + 3; k > 0 && n < to.Length; k--, n++) to[n] = to[n - back];
                }
        }
        return to;
    }

    /// <summary>
    /// Ein Raum: Boden (deckend), was ueber Link liegt, und was jede der 64 x 64 Kacheln fuer ihn ist. Bei zwei Stockwerken
    /// steht in Low und LowKinds das untere, sonst sind sie null. Warps: die Warp-Felder (Kacheln).
    /// </summary>
    public sealed record Room(uint[] Ground, uint[] Above, byte[] Kinds, uint[] Low, byte[] LowKinds, List<Moving> Moving,
        List<(int X, int Y)> Flames, List<(int X, int Y)> Warps);

    /// <summary>Bewegte Kacheln nebeneinander (Flammen, Wasser): drei Bilder, je Width x 8 Kacheln-Pixel, Platz in Kacheln.</summary>
    public sealed record Moving(int X, int Y, int Width, bool Above, uint[] Frames);

    // die 512 Hintergrundkacheln eines Raums im Palast, eine Farbnummer je Pixel
    private byte[] Tiles(int extra)
    {
        // der Eingang bestimmt den Hauptsatz der Grafik: Datensaetze zu 44 Byte, 85 (hexadezimal) ist der Palast, Byte 30 der Satz
        int main = _rom[_at.Entrances + 44 * 0x85 + 30];
        var tiles = new byte[512 * 64];
        for (int slot = 0; slot < 8; slot++)
        {
            int sheet = _rom[_at.MainSets + 8 * main + slot];
            if (slot is >= 3 and <= 6 && _rom[_at.ExtraSets + 4 * extra + slot - 3] is var other and not 0xFF) sheet = other;
            var data = Unpack(Pointer(_at.Sheets + 4 * sheet));
            for (int i = 0; i < Math.Min(data.Length, 2048); i++)
            {
                tiles[(slot * 4096) + 2 * i] = (byte)(data[i] & 15);
                tiles[(slot * 4096) + 2 * i + 1] = (byte)(data[i] >> 4);
            }
        }
        return tiles;
    }

    /// <summary>
    /// Der Schein der Lampe in dunklen Raeumen: vier Kegel zu 96 x 96 untereinander (hoch, runter, links, rechts), 0 = Loch, sonst schwarz. In der
    /// Karte des Raums E9 stehen sie auf der mittleren Ebene in den vier Vierteln, je 12 x 12 Kacheln ab Kachel (10, 10) des Viertels.
    /// </summary>
    public byte[] LampCones()
    {
        var map = Map(0xE9, 1);
        var tiles = Tiles(_rom[Pointer(_at.Headers + 4 * 0xE9) + 2]);
        var to = new byte[4 * 96 * 96];
        for (int i = 0; i < to.Length; i++)
        {
            int way = i / (96 * 96), y = i / 96 % 96 + 80 + (way >> 1) * 256, x = i % 96 + 80 + (way & 1) * 256, w = map[(y >> 3) * 64 + (x >> 3)];
            to[i] = tiles[(w & 0x1FF) * 64 + ((w & 0x800) != 0 ? 7 - (y & 7) : y & 7) * 8 + ((w & 0x400) != 0 ? 7 - (x & 7) : x & 7)];
        }
        return to;
    }

    /// <summary>
    /// Ein Fallgitter auf halbem Weg (Europa 169118): zwoelf Kacheln, Spalte fuer Spalte, vier breit und drei hoch. Oben und unten haben eigene Bilder.
    /// Die Tabelle liegt in jeder Fassung gleich weit hinter den Raumkoepfen.
    /// </summary>
    public int[] HalfGate(bool up) => Enumerable.Range(0, 12).Select(i => Word(Pointer(_at.Headers + 0x392C + (up ? 4 : 20)) + 2 * i)).ToArray();

    /// <summary>
    /// Liest einen Raum. <paramref name="change"/> darf die drei Ebenen vorher umbauen (offene Tueren), mit Kacheln aus der ROM.
    /// <paramref name="flooded"/>: Ebene 1 ist Wasser, das durchsichtig ueber dem Boden steht. <paramref name="twoFloors"/>: Ebene 1 ist ein eigenes Stockwerk.
    /// </summary>
    public Room Read(int room, Action<int[][]> change = null, bool flooded = false, bool twoFloors = false)
    {
        int head = Pointer(_at.Headers + 4 * room), colorSet = _rom[head + 1], extra = _rom[head + 2];

        var tiles = Tiles(extra);

        var colors = new uint[16 * 16];
        int from = _at.Colors + 192 * _rom[_at.ColorSets + 4 * colorSet];
        for (int i = 0; i < 96; i++)
        {
            int c = Word(from + 2 * i);
            uint Up(int v) => (uint)((v & 31) << 3 | (v & 31) >> 2);
            colors[32 + i] = 0xFF000000 | Up(c >> 10) << 16 | Up(c >> 5) << 8 | Up(c);
        }

        // Kacheln 1B0-1CF tauscht das Spiel im Lauf aus: je Bild eine Reihe zu 16 aus Blatt 5D und eine aus Blatt 5C
        var moving = new byte[3][];
        for (int f = 0; f < 3; f++)
        {
            moving[f] = (byte[])tiles.Clone();
            for (int part = 0; part < 2; part++)
            {
                var data = Unpack(Pointer(_at.Sheets + 4 * (part == 0 ? 0x5D : 0x5C)));
                for (int i = 0; i < 16 * 32; i++)
                {
                    int to = (0x1B0 + 16 * part) * 64 + 2 * i;
                    moving[f][to] = (byte)(data[f * 512 + i] & 15);
                    moving[f][to + 1] = (byte)(data[f * 512 + i] >> 4);
                }
            }
        }
        tiles = moving[0];

        var maps = new[] { Map(room, 0), Map(room, 1), Map(room, 2) };
        change?.Invoke(maps);
        int[] floor = maps[0], under = maps[1], top = maps[2];
        uint[] low = null;
        var ground = new uint[512 * 512];
        if (twoFloors) { low = new uint[512 * 512]; Array.Fill(low, 0xFF000000u); Paint(low, under, tiles, colors); }
        else { Array.Fill(ground, 0xFF000000u); if (!flooded) Paint(ground, under, tiles, colors); }
        Paint(ground, floor, tiles, colors);
        if (flooded)
        {
            var over = new uint[512 * 512];
            Paint(over, under, tiles, colors);
            for (int i = 0; i < over.Length; i++) if (over[i] != 0) ground[i] = Half(ground[i], over[i]);
        }
        var above = new uint[512 * 512];
        Paint(above, top, tiles, colors);

        // bewegte Kacheln, je Reihe zu Streifen zusammengefasst
        static bool Moves(int w) => (w & 0x1FF) is >= 0x1B0 and <= 0x1CF;
        var moves = new List<Moving>();
        var flames = new List<(int, int)>();
        foreach (bool over in new[] { false, true })
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    bool At(int i) => over ? Moves(top[i]) : Moves(floor[i]) || !twoFloors && Moves(under[i]);
                    if (!over && (floor[y * 64 + x] & 0x5FF) == 0x1C2) flames.Add((x * 8 + 8, y * 8 + 8));   // linke obere Ecke einer Lampe
                    if (!At(y * 64 + x)) continue;
                    int n = 1;
                    while (x + n < 64 && At(y * 64 + x + n)) n++;
                    int wide = n * 8;
                    var frames = new uint[wide * 3 * 8];
                    for (int f = 0; f < 3; f++)
                        for (int py = 0; py < 8; py++)
                            for (int px = 0; px < wide; px++)
                            {
                                int i = y * 64 + x + px / 8;
                                uint c;
                                if (over) c = Pixel(top[i], px & 7, py, moving[f], colors);
                                else
                                {
                                    uint a = Pixel(floor[i], px & 7, py, moving[f], colors), b = Pixel(under[i], px & 7, py, moving[f], colors);
                                    c = flooded && b != 0 ? Half(a, b) : a != 0 ? a : twoFloors ? 0 : b;
                                    if (c == 0 && !twoFloors) c = 0xFF000000;
                                }
                                frames[py * wide * 3 + f * wide + px] = c;
                            }
                    moves.Add(new Moving(x, y, n, over, frames));
                    if (!over)
                        for (int py = 0; py < 8; py++)
                            for (int px = 0; px < wide; px++) ground[(y * 8 + py) * 512 + x * 8 + px] = frames[py * wide * 3 + px];
                    x += n;
                }

        // was eine Kachel ist: 0-13F und 1C0-1FF fuer alle gleich, 140-1BF nach dem Kachelsatz des Raums
        var kindOf = new byte[512];
        Array.Copy(_rom, _at.CommonKinds, kindOf, 0, 0x140);
        Array.Copy(_rom, _at.CommonKinds + 0x140, kindOf, 0x1C0, 0x40);
        Array.Copy(_rom, Pointer(_at.ExtraKinds + 4 * extra), kindOf, 0x140, 0x80);
        byte Kind(int w)
        {
            int kind = kindOf[w & 0x1FF];
            return (byte)(kind is >= 0x10 and < 0x1C ? kind | w >> 10 & 3 : kind);     // Schraegen: gespiegelte Kachel, gespiegelte Schraege
        }
        var kinds = floor.Select(Kind).ToArray();
        var warps = new List<(int, int)>();
        for (int i = 0; i < kinds.Length; i++)
        {
            if (kinds[i] == 0x4B) warps.Add((i & 63, i >> 6));
            if (!flooded) continue;
            // auf dem Wasser gilt die Wasserebene: Link schwimmt auch ueber versunkene Mauern, aber nicht durch die Gitter darin
            if (kinds[i] == 0x0A) continue;                                                // die Stufe, an der er aus dem Wasser steigt
            if (Kind(under[i]) is 0x08 or 0x01) kinds[i] = Kind(under[i]);
            else if (kinds[i] is 0x08 or 0x1C) kinds[i] = 0;                       // die Stufen ueber dem Wasser
        }
        return new Room(ground, above, kinds, low, twoFloors ? under.Select(Kind).ToArray() : null, moves, flames, warps);
    }

    private static uint Half(uint a, uint b) => a == 0 ? b : 0xFF000000 | ((a & 0xFEFEFE) >> 1) + ((b & 0xFEFEFE) >> 1);

    /// <summary>Raeume, deren Gruben Link verletzen und zurueckwerfen (Liste des Spiels), statt ihn fallen zu lassen.</summary>
    public bool PitsHurt(int room)
    {
        // die Liste beginnt in jeder Fassung mit denselben Raumnummern wie auf dem SNES und endet mit den Raeumen des Palasts
        for (int at = _at.CommonKinds; at < _at.CommonKinds + 0x20000; at += 2)
        {
            if (Word(at) != 0x72 || Word(at + 2) != 0x82 || Word(at + 4) != 0x40 || Word(at + 6) != 0xC0) continue;
            for (int i = 0; i < 61; i++) if (Word(at + 2 * i) == room) return true;
            return false;
        }
        throw new InvalidDataException("Liste der Gruben nicht gefunden");
    }

    /// <summary>Eine der drei Ebenen, zeilenweise (die ROM hat vier Bloecke zu 32 x 32).</summary>
    public int[] Map(int room, int layer)
    {
        var data = Unpack(Pointer(_at.Maps + 4 * (Rooms * layer + room)));
        var map = new int[64 * 64];
        for (int i = 0; i < map.Length; i++)
        {
            int block = i >> 10, x = (i & 31) + (block & 1) * 32, y = (i >> 5 & 31) + (block >> 1) * 32;
            map[y * 64 + x] = data[2 * i] | data[2 * i + 1] << 8;
        }
        return map;
    }

    /// <summary>Der Tuersteher von vorn, 16 x 24 Pixel: Kopf und Koerper liegen in der ROM getrennt.</summary>
    public uint[] Doorkeeper()
    {
        var sheet = Unpack(Pointer(_at.Sheets - 0x10 + 4 * 142));
        var picture = new uint[16 * 24];
        void Put(int row, int down)                                  // 2 x 2 Kacheln ab der Reihe
        {
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    int two = sheet[((row + y / 8) * 16 + x / 8) * 32 + (y & 7) * 4 + (x & 7) / 2], c = ((x & 1) == 0 ? two : two >> 4) & 7;
                    if (c == 0) continue;
                    int v = Word(_at.Colors - 0x77E + 2 * (c - 1));
                    uint Up(int part) => (uint)((part & 31) << 3 | (part & 31) >> 2);
                    picture[(down + y) * 16 + x] = 0xFF000000 | Up(v >> 10) << 16 | Up(v >> 5) << 8 | Up(v);
                }
        }
        Put(2, 8);
        Put(0, 0);
        return picture;
    }

    /// <summary>Blinds Gestalt vor dem Kampf, 32 x 25 Pixel: der Kopf (Blatt 51, Kachel 08) vor dem halben Koerper (20) und seinem Spiegelbild.</summary>
    public ModImage Uncle()
    {
        var sheet = Unpack(Pointer(_at.Sheets - 0x10 + 4 * 0xCA));
        var picture = new uint[32 * 25];
        void Put(int first, int colors, int left, int top, bool turned)
        {
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    int two = sheet[(first + (y >> 3) * 16 + (x >> 3)) * 32 + (y & 7) * 4 + (x & 7) / 2], c = ((x & 1) == 0 ? two : two >> 4) & 7;
                    if (c == 0) continue;
                    int v = Word(_at.Colors - colors + 2 * (c - 1));
                    uint Up(int part) => (uint)((part & 31) << 3 | (part & 31) >> 2);
                    picture[(top + y) * 32 + left + (turned ? 15 - x : x)] = 0xFF000000 | Up(v >> 10) << 16 | Up(v >> 5) << 8 | Up(v);
                }
        }
        Put(0x20, 0x39E, 0, 9, false);
        Put(0x20, 0x39E, 16, 9, true);
        Put(0x08, 0x71E, 8, 0, false);
        return new ModImage(32, 25, picture, 32, 25);
    }

    /// <summary>Ein Text des Spiels, dazu die Antworten, wenn es eine Frage ist.</summary>
    public sealed record Speech(string Text, string[] Answers);

    /// <summary>Text Nummer <paramref name="number"/> in der Sprache des Spielers (sonst Englisch); null, wenn die Fassung keine lesbaren Texte hat.</summary>
    public Speech Text(int number, string language)
    {
        if (Raw(number, language, out int asked) is not { } all) return null;
        if (asked < 0) return new(Flow(all), Array.Empty<string>());
        return new(Flow(all[..asked]), all[asked..].Split('\n').Select(Flow).Where(a => a != "").ToArray());
    }

    /// <summary>
    /// Der Text Wort fuer Wort mit den Zeichen der ROM: Name des Spielers, Zeilen, Weiterschieben, Warten und Antworten.
    /// Triforge schreibt sie ebenso: 6A [Name], 75 [2], 76 [3], 73 [Scroll], 7E [Waitkey], 68 [Choose]; 01 44 ist der Pfeil vor der Antwort, 01 5C das Bild der Taste B. Null wie bei <see cref="Text"/>.
    /// </summary>
    public string Exact(int number, string language)
    {
        if (Raw(number, language, out _, true) is not { } all) return null;
        int end = all.IndexOf("[End]", StringComparison.Ordinal);
        return (end < 0 ? all : all[..end]).Replace("\n", "").Replace("…", "[...]");
    }

    private static string Command(int code) => code switch
    {
        0x6A => "[Name]", 0x75 => "[2]", 0x76 => "[3]", 0x73 => "[Scroll]", 0x7E => "[Waitkey]", 0x68 => "[Choose]", 0x7F => "[End]", 0x10044 => ">", 0x1005C => "[B]", _ => ""
    };

    /// <summary>Ein Schriftzug: seine Zeilen bleiben, wie sie sind.</summary>
    public string Title(int number, string language) => Raw(number, language, out _) is { } all
        ? string.Join("\n", all.Split('\n').Where(l => l.Trim() != "").Select(l => l.TrimEnd())) : null;

    private static string Flow(string text) => System.Text.RegularExpressions.Regex.Replace(
        System.Text.RegularExpressions.Regex.Replace(text, "(?<=[a-zß-ÿ])-\\s*\\n\\s*(?=[a-zß-ÿ])", ""), "\\s+", " ").Trim();

    /// <summary>
    /// Alle Texte, die es schon im SNES-Spiel gab, in seiner Reihenfolge und in Triforges Schreibweise; null, wenn die ROM diese Sprache nicht hat. Die Befehle tragen
    /// in der ROM dieselben Nummern wie auf dem SNES. 391 bis 398 gibt es nur auf dem GBA, deshalb liegen die letzten sechs des SNES dort ab 399.
    /// </summary>
    public string[] Messages(string language)
    {
        if (_at.Texts.Length == 0 || !(_at.Texts.Length == 1 ? language == "en" : language is "en" or "fr" or "de" or "es" or "it")) return null;
        return Enumerable.Range(0, 397).Select(n =>
        {
            var said = new System.Text.StringBuilder();
            foreach (var (letter, code, length) in Codes(n < 391 ? n : n + 8, language))
            {
                if (code < 0) { if (letter != '\n') said.Append(letter); continue; }
                if (length == 5 && code == 0x7F) break;
                said.Append(length == 5 ? code >= 0x10000 ? $"[Bild {code & 0xFFFF:X2}]" : $"[{Order(code)}]" : length == 6 ? $"[{Order(code >> 8)} {code & 255:D2}]" : "");
            }
            return said.ToString();
        }).ToArray();
    }

    /// <summary>
    /// Buchstaben aus der Schrift der Texte, 8 x 16, in den Farbnummern des SNES (1 Rand, 2 Schrift), mit ihrer Breite (0: das Zeichen gibt es dort nicht, in den USA fehlen die fuer andere Sprachen); null, wenn die Fassung keine lesbaren Texte hat.
    /// Dieselbe Schrift wie auf dem SNES, nur mit mehr Zeichen. Obere und untere Haelfte liegen 16 Kacheln auseinander, im Blatt nach westlichem Zeichensatz.
    /// </summary>
    public (byte[] Pixels, int Width)[] Letters(int[] codes)
    {
        int from = _at.Name switch { "Europa" => 0x431448, "USA" => 0x3B5758, _ => 0 };
        if (from == 0) return null;
        return codes.Select(c =>
        {
            var one = Enumerable.Range(0, 128).Select(i => (byte)(_rom[from + (((c & 0x1F0) * 2 + (c & 15) + i / 64 * 16) * 32) + i % 64 / 2] >> (i & 1) * 4 & 3)).ToArray();
            return (one, Enumerable.Range(0, 128).Where(i => one[i] != 0).Select(i => 1 + i % 8).DefaultIfEmpty().Max());
        }).ToArray();
    }

    private static string Order(int code) => code switch
    {
        0x67 => "NextPic", 0x68 => "Choose", 0x69 => "Item", 0x6A => "Name", 0x6B => "Window", 0x6C => "Number", 0x6D => "Position", 0x6E => "ScrollSpd", 0x6F => "Selchg", 0x71 => "Choose3", 0x72 => "Choose2",
        0x73 => "Scroll", 0x74 => "1", 0x75 => "2", 0x76 => "3", 0x77 => "Color", 0x78 => "Wait", 0x79 => "Sound", 0x7A => "Speed", 0x7E => "Waitkey", _ => $"? {code:X2}"
    };

    // Zeichen fuer Zeichen: ein Buchstabe (Code -1) oder ein Befehl mit seiner Laenge
    private IEnumerable<(char Letter, int Code, int Length)> Codes(int number, string language)
    {
        int from = _at.Texts[_at.Texts.Length == 1 ? 0 : language switch { "fr" => 1, "de" => 2, "es" => 3, "it" => 4, _ => 0 }];
        // verschluesselt; der Schluessel steht in der ROM
        byte At(int i)
        {
            int low = i & 255, v = _rom[from + i] ^ (low - _rom[_at.TextKey + 15 - (i & 15)]);
            if (i >= 0x2B) v -= _rom[from + i - 0x2B];
            return (byte)(v - low ^ _rom[_at.TextKey + (i & 15)]);
        }
        int Big(int i) => At(i) << 24 | At(i + 1) << 16 | At(i + 2) << 8 | At(i + 3);
        int at = 0x20 + Big(0x24) + 8 + Big(0x30 + 4 * number);
        for (int c; (c = At(at)) != 0;)
        {
            if (c != 0x1A) { yield return (c switch { 0x85 => '…', 0x9C => 'œ', _ => (char)c }, -1, 1); at++; continue; }
            int length = At(at + 1), code = 0;
            for (int i = 2; i < length; i++) code = code << 8 | At(at + i);
            yield return ('\0', code, length);
            at += Math.Max(2, length);
        }
    }

    // asked: ab welcher Stelle die Antworten kommen, sonst -1
    private string Raw(int number, string language, out int asked, bool commands = false)
    {
        asked = -1;
        if (_at.Texts.Length == 0) return null;
        var said = new System.Text.StringBuilder();
        foreach (var (letter, code, length) in Codes(number, language))
        {
            if (code < 0) { said.Append(letter); continue; }
            if (length == 5 && (code & 255) == 0x44) asked = said.Length;    // ab hier die Antworten
            if (commands && length == 5) said.Append(Command(code));
            // 79 mit einer Zahl: der Ton fuer richtig (2D) oder falsch (0, Europa 129FBC). Das SNES-Spiel kennt nur den ersten, den zweiten macht der Holzfaeller daraus
            if (commands && length == 6 && (code >> 8 & 255) == 0x79) said.Append("[Sound 45]");
        }
        return said.ToString();
    }

    private static void Paint(uint[] picture, int[] map, byte[] tiles, uint[] colors)
    {
        for (int i = 0; i < map.Length; i++)
            for (int p = 0; p < 64; p++)
            {
                uint c = Pixel(map[i], p & 7, p >> 3, tiles, colors);
                if (c != 0) picture[((i >> 6) * 8 + (p >> 3)) * 512 + (i & 63) * 8 + (p & 7)] = c;
            }
    }

    /// <summary>Ein Pixel einer Kachel der Karte, 0: durchsichtig.</summary>
    private static uint Pixel(int w, int x, int y, byte[] tiles, uint[] colors)
    {
        int c = tiles[(w & 0x1FF) * 64 + ((w & 0x800) != 0 ? 7 - y : y) * 8 + ((w & 0x400) != 0 ? 7 - x : x)];
        return c == 0 ? 0 : colors[(w >> 12) * 16 + c];
    }
}
