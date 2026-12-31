using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Der Bauplan des Palasts der vier Schwerter: welcher Raum der ROM zu welchem Teil wird und welche Tueren zusammengehoeren.
/// Ausgelesen aus den Raumkoepfen der ROM und an einem Durchgang des Originals geprueft. Hier stehen nur Nummern und Orte.
/// </summary>
public static class Palace
{
    /// <summary>Ein Teil des Palasts: Raum der ROM und sein Ausschnitt (Pixel im 512 x 512 grossen Raum).</summary>
    public sealed record Part(string Name, int Room, int X, int Y, int Width, int Height)
    {
        /// <summary>
        /// Ein Viertel oder eine Spalte liegt, wo sie in der ROM liegt, und das Spiel teilt den Raum selbst ein, wie in seinen eigenen Dungeons:
        /// es stellt den Teil in die Bildmitte und zeigt daneben nichts. Verschoben waeren Gegner falsch, die nur das untere Byte ihres Orts ansehen (Blind).
        /// </summary>
        public bool ByGame => Width == 256;
    }

    /// <summary>Eine Tuer: linke obere Kachel (8 Pixel) ihrer zwei Kacheln breiten Oeffnung.</summary>
    public sealed record Door(string Part, Facing Side, int X, int Y);

    /// <summary>Eine Treppe im Raum, 4 x 4 Kacheln. North: sie liegt an der Nordseite des tieferen Bodens.</summary>
    public sealed record Stairs(string Part, int X, int Y, bool North);

    private static Part Quarter(string name, int room, int column, int row) => new(name, room, column * 256, row * 256, 256, 256);

    public const string Hall = "78", Entrance = "88";

    // die Reihenfolge legt die Raumnummern fest: Neues nur hinten anfuegen
    public static readonly Part[] Parts =
    {
        new(Hall, 0x78, 0, 0, 512, 512),
        new(Entrance, 0x88, 112, 0, 288, 512),
        new("9A", 0x9A, 0, 0, 512, 512),
        Quarter("8A", 0x8A, 1, 1),
        Quarter("79b", 0x79, 0, 1), Quarter("79a", 0x79, 0, 0), Quarter("69b", 0x69, 0, 1), Quarter("69a", 0x69, 0, 0),
        new("DD", 0xDD, 256, 0, 256, 512), Quarter("CDb", 0xCD, 1, 1), Quarter("CDa", 0xCD, 1, 0),
        new("E9a", 0xE9, 0, 0, 256, 512), Quarter("BDb", 0xBD, 1, 1), Quarter("BDa", 0xBD, 1, 0), Quarter("ADb", 0xAD, 1, 1), Quarter("ADa", 0xAD, 1, 0),
        new("E9b", 0xE9, 256, 0, 256, 512), Quarter("FCb", 0xFC, 0, 1), Quarter("FCa", 0xFC, 0, 0), Quarter("ECb", 0xEC, 0, 1), Quarter("ECa", 0xEC, 0, 0),
    };

    public static Part Of(string name) => Array.Find(Parts, p => p.Name == name);
    private static Door N(string part, int x, int y) => new(part, Facing.Up, x, y);
    private static Door S(string part, int x, int y) => new(part, Facing.Down, x, y);
    private static Door W(string part, int x, int y) => new(part, Facing.Left, x, y);
    private static Door E(string part, int x, int y) => new(part, Facing.Right, x, y);

    public static readonly (Door A, Door B)[] Ways =
    {
        (N("88", 31, 5), S("78", 31, 59)),
        (E("78", 59, 48), W("79b", 3, 48)), (N("79b", 15, 37), S("79a", 15, 27)), (N("79a", 15, 5), S("69b", 15, 59)), (N("69b", 15, 37), S("69a", 15, 27)),
        (W("78", 3, 48), E("DD", 60, 48)), (N("DD", 47, 5), S("CDb", 47, 59)), (N("CDb", 47, 37), S("CDa", 47, 27)),
        (N("78", 15, 5), N("E9a", 15, 5)), (W("E9a", 3, 48), E("BDb", 59, 48)), (N("BDb", 47, 37), S("BDa", 47, 27)), (N("BDa", 47, 5), S("ADb", 47, 59)), (N("ADb", 47, 37), S("ADa", 47, 27)),
        (N("78", 47, 5), N("E9b", 47, 5)), (E("E9b", 59, 48), W("FCb", 3, 48)), (N("FCb", 15, 37), S("FCa", 15, 27)), (N("FCa", 15, 5), S("ECb", 15, 59)), (N("ECb", 15, 37), S("ECa", 15, 27)),
        (N("78", 31, 5), S("9A", 31, 59)), (N("9A", 47, 5), S("8A", 47, 59)),
    };

    /// <summary>Die Tuer nach draussen.</summary>
    public static readonly Door WayOut = S(Entrance, 31, 59);

    /// <summary>Treppen, auf denen Link huepft. In BDa verbinden sie zwei Stockwerke, in E9a nicht.</summary>
    /// Etage laut Aufnahme des Originals: rechter Fluegel KG1, linker KG2, sonst Erdgeschoss.
    public static int Floor(string part) => part[..2] switch { "E9" => part == "E9b" ? -1 : -2, "FC" or "EC" => -1, "BD" or "AD" => -2, _ => 0 };

    public static readonly Stairs[] Steps = { new("BDa", 40, 10, true), new("BDa", 52, 20, false), new("E9a", 14, 12, true), new("E9a", 14, 46, false) };

    /// <summary>Ein Krug (Kacheln); Low: im unteren Stockwerk.</summary>
    public readonly record struct Pot(int X, int Y, bool Low);

    /// <summary>In diesen Teilen wartet ein Boss; hinter ihnen liegt ein Schwertraum.</summary>
    public static readonly string[] BossRooms = { "69b", "CDb", "ADb", "ECb", "8A" };

    /// <summary>Die Fallgitter eines Teils: Tueren, die in der ROM geschlossen gezeichnet sind.</summary>
    public static IEnumerable<Door> Gates(string part) => Ways.SelectMany(w => new[] { w.A, w.B })
        .Where(d => d.Part == part && Of(part).Room is not (0x78 or 0x88 or 0x9A) && (d.Side == Facing.Up && d.Y == 37 || d.Side == Facing.Down && d.Y == 59));

    // unter diesen Kruegen liegt ein Bodenschalter (Tabelle der Verstecke, Europa 2A1C24, Eintrag 88); Kacheln der ROM
    private static readonly (string Part, int X, int Y)[] s_switches = { ("BDb", 38, 57), ("FCb", 25, 48) };
    public static (int X, int Y)? SwitchOf(string part) => Array.Find(s_switches, s => s.Part == part) is { Part: not null } s ? (s.X, s.Y) : null;

    /// <summary>Das einzige Versteck mit Inhalt: Herzen.</summary>
    public static readonly (string Part, int X, int Y) Hearts = ("BDb", 38, 39);

    // die Wechselboeden 13 und 14 der ROM (Europa 164B2A, 164B5F): was in dem einen Loch ist, ist im anderen Boden. Kacheln der ROM
    private static readonly (int X, int Y)[] s_holes = { (50, 39), (42, 43), (46, 43), (42, 47), (38, 51), (42, 51), (46, 51), (50, 55) };
    private static readonly (int X, int Y)[] s_floors = { (42, 39), (38, 43), (50, 43), (54, 43), (50, 47), (50, 51), (54, 51), (42, 55) };
    private static readonly (int X, int Y)[] s_stars = { (46, 47), (46, 49), (56, 47), (56, 49), (38, 55), (40, 55), (40, 57), (48, 55), (48, 57), (54, 55), (56, 55), (54, 57) };
    internal static readonly Puzzles.Patch[] StarFloors = s_holes.Concat(s_floors).Select(h => new Puzzles.Patch(h.X, h.Y, 4, 4))
        .Concat(s_stars.Select(s => new Puzzles.Patch(s.X, s.Y, 2, 2))).ToArray();

    /// <summary>Die Treppe in E9a, die erst erscheint, wenn die Gegner besiegt sind (Marke 40).</summary>
    internal static readonly Puzzles.Patch[] HiddenStairs = { new(14, 46, 4, 4), new(13, 50, 6, 1) };

    /// <summary>Der fallende Boden in 79b: Anfang in Pixeln der ROM, dann je Schritt 16 Pixel (Europa 174354).</summary>
    public static readonly (int X, int Y, string Way) Ring = (64, 400, "DD" + new string('R', 7) + new string('U', 6) + new string('L', 7) + "DD");

    /// <summary>Wie <see cref="Change"/> mit allem, was sich im Raum aendern kann, im anderen Zustand: Gitter offen, Kruege weg, Boeden, Sterne und Pfloecke getauscht.</summary>
    public static void Other(int room, int[][] maps, Func<int, int, int[]> other)
    {
        OpenGates(room, maps, other);
        foreach (var (x, y, low) in Pots(maps))
        {
            bool under = s_switches.Any(s => Of(s.Part).Room == room && (s.X, s.Y) == (x, y));
            for (int i = 0; i < 4; i++)
                maps[low ? 1 : 0][(y + (i >> 1)) * 64 + x + (i & 1)] = 0x3000 | (i & 1) << 10 | (under ? 0x10B : 0x10E) + (i >> 1) * 16;
        }
        foreach (var (x, y) in Torches(maps))
            for (int i = 0; i < 4; i++) maps[0][(y + (i >> 1)) * 64 + x + (i & 1)] = 0x31C0 | (i & 1) << 10 | i >> 1;
        if (room == 0xBD)
        {
            var was = (int[])maps[0].Clone();
            foreach (var (x, y) in s_holes) Copy(maps[0], x, y, 4, 4, s_floors[0].X, s_floors[0].Y, was);
            foreach (var (x, y) in s_floors) Copy(maps[0], x, y, 4, 4, s_holes[0].X, s_holes[0].Y, was);
            foreach (var (x, y) in s_stars) for (int i = 0; i < 4; i++) maps[0][(y + (i >> 1)) * 64 + x + (i & 1)] ^= 0x1ED ^ 0x1EE;
        }
        foreach (var map in maps)
            for (int i = 0; i < map.Length; i++) if ((map[i] & 0x1F8) == 0x1D0) map[i] ^= 4;      // Pfloecke: 1D0-1D3 oben, 1D4-1D7 unten
        if (room == 0xE9) Staircase(maps, other);
    }

    /// <summary>Alle Kruege in den Ebenen 0 und 1 (Kacheln der ROM).</summary>
    public static IEnumerable<Pot> Pots(int[][] maps)
    {
        var all = new List<Pot>();
        for (int layer = 0; layer < 2; layer++)
            for (int i = 0; i < 63 * 64; i++)
                if ((maps[layer][i] & 0x5FF) == 0x101 && (maps[layer][i + 64] & 0x5FF) == 0x11C) all.Add(new(i & 63, i >> 6, layer == 1));
        return all;
    }

    /// <summary>Alle Fackeln, die Link anzuenden kann (Kacheln der ROM): die unbeleuchtete ist 1E0 ueber 1F0, rechts gespiegelt.</summary>
    public static IEnumerable<(int X, int Y)> Torches(int[][] maps) =>
        Enumerable.Range(0, 63 * 64).Where(i => (maps[0][i] & 0x5FF) == 0x1E0 && (maps[0][i + 64] & 0x5FF) == 0x1F0).Select(i => (i & 63, i >> 6)).ToList();

    private static void Copy(int[] to, int toX, int toY, int w, int h, int fromX, int fromY, int[] from)
    {
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) to[(toY + y) * 64 + toX + x] = from[(fromY + y) * 64 + fromX + x];
    }

    /// <summary>Im Raum CD fehlt in der Karte der ROM das untere Gitter (sie zeichnet es erst im Spiel darueber): dasselbe Bauteil steht in AD an derselben Stelle.</summary>
    public static void CloseGates(int room, int[][] maps, Func<int, int, int[]> other)
    {
        if (room != 0xCD) return;
        foreach (int layer in new[] { 0, 2 }) Copy(maps[layer], 46, 59, 4, 3, 46, 59, other(0xAD, layer));
    }

    /// <summary>Alle Gitter eines Raums auf halbem Weg. Die aeusserste Reihe liegt wie im Original auch ueber Link.</summary>
    public static void HalfGates(int room, int[][] maps, Func<bool, int[]> half)
    {
        foreach (var door in Parts.Where(p => p.Room == room).SelectMany(p => Gates(p.Name)))
        {
            bool up = door.Side == Facing.Up;
            var tiles = half(up);
            for (int i = 0; i < 12; i++)
            {
                int at = ((up ? 36 : 59) + i % 3) * 64 + door.X - 1 + i / 3;
                maps[0][at] = tiles[i];
                if (i % 3 == (up ? 0 : 2)) maps[2][at] = tiles[i];
            }
        }
    }

    // die Kacheln einer offenen Tuer aus der ROM ueber die geschlossenen Gitter
    private static void OpenGates(int room, int[][] maps, Func<int, int, int[]> other)
    {
        foreach (var part in Parts.Where(p => p.Room == room))
            foreach (var door in Gates(part.Name))
            {
                bool up = door.Side == Facing.Up;
                foreach (int layer in new[] { 0, 2 })
                    Copy(maps[layer], door.X - 1, up ? 36 : 59, 4, 3, up ? 30 : 14, up ? 4 : 27, other(up ? 0x88 : 0x69, layer));
            }
    }

    // die Treppe, die im Original erst nach einem Raetsel erscheint (gleiches Bauteil wie in Raum BD), und der Boden davor
    private static void Staircase(int[][] maps, Func<int, int, int[]> other)
    {
        Copy(maps[0], 14, 46, 4, 4, 52, 20, other(0xBD, 1));
        Copy(maps[0], 13, 50, 6, 1, 46, 55, other(0xDD, 0));
    }

    /// <summary>Nur fuer Rundgaenge im Test: alles offen und Bruecken ueber die Gruben.</summary>
    public static void Change(int room, int[][] maps, Func<int, int, int[]> other)
    {
        OpenGates(room, maps, other);
        if (room == 0xE9) Staircase(maps, other);
        if (room == 0xBD) for (int x = 50; x < 54; x += 2) Copy(maps[0], x, 39, 2, 4, 54, 39, maps[0]);
        if (room == 0xFC)
        {
            Copy(maps[0], 14, 43, 4, 3, 14, 40, maps[0]);
            Copy(maps[0], 14, 11, 4, 2, 14, 9, maps[0]);
            Copy(maps[0], 14, 21, 4, 2, 14, 19, maps[0]);
        }
    }
}
