using System.Reflection;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die Felder, in denen Link graebt: ueber die Grenze in das Gebiet nebenan, und am Rand von Baeumen, wo auf dem GBA das Gras unter der Krone weitergeht.
/// Das SNES-Spiel hat dort eine eigene Kachel aus Gras und Blaettern und laesst Link nicht graben; die Blaetter zeichnet die Mod deshalb ueber das Loch.
/// </summary>
internal sealed class DigFields
{
    private const int Map = 0x2000, BaseY = 0x708, MaskY = 0x70A, BaseX = 0x70C, MaskX = 0x70E, Grass = 0x34, Hole = 0xDC9, Chars = 0x2000, Floor = 0, Soil = 0x48;

    // Nicht Teil der Mod-Schnittstelle: Triforges eigener Weg, in der offenen Welt kurz im Gebiet nebenan zu arbeiten. Fehlt er nach einem Update, graebt Link wie bisher nur im eigenen
    private static readonly Type s_open = Type.GetType("Triforge.ZeldaGame.OpenWorld, Triforge.Game");
    private static T Way<T>(string name, params Type[] takes) where T : Delegate =>
        s_open?.GetMethod(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, takes) is { } m ? (T)Delegate.CreateDelegate(typeof(T), m, false) : null;
    private static readonly Func<int, int, bool> s_visit = Way<Func<int, int, bool>>("BeginVisit", typeof(int), typeof(int));
    private static readonly Action s_leave = Way<Action>("EndVisit");
    private static readonly Func<int, int, int> s_other = Way<Func<int, int, int>>("OtherAreaAt", typeof(int), typeof(int));

    private readonly Dictionary<int, int[,]> _maps = new();
    private readonly List<Edge> _edges = new();
    private byte[] _soft;

    private sealed class Edge { public int X, Y, Tile, World, Seen; public ModImage Picture; }

    public void Set(GbaPack rom) { _soft = rom.SoftFields(); _edges.Clear(); _maps.Clear(); }

    private static int Area => Game.World.Area is { } area ? (int)area : 0x80;

    /// <summary>Auf welchem der 128 Bildschirme eine Stelle liegt, -1: keiner davon.</summary>
    public static int Screen(int x, int y) => Area is < 0x80 and var area && x is >= 0 and < 4096 && y is >= 0 and < 4096 ? area & 0x40 | (y >> 9) * 8 + (x >> 9) : -1;

    /// <summary>Hier graebt das Spiel selbst nicht, auf dem GBA geht es aber: nebenan oder am Rand eines Baums.</summary>
    public bool Beyond(int x, int y)
    {
        bool away = s_visit != null && s_leave != null && s_other != null && s_other(x, y) >= 0;
        if (!away) return Extra(x, y) >= 0;
        return Inside(x, y, () => Game.Tools.Shovel.Finds(new Box(x, y, 1, 1), null).Any(h => h.Work == ToolWork.Dig));
    }

    /// <summary>Macht etwas im Gebiet, in dem die Stelle liegt, und mit Gras statt Baumrand unter ihr.</summary>
    public bool Inside(int x, int y, Func<bool> work)
    {
        bool away = s_visit != null && s_leave != null && s_visit(x, y);
        try
        {
            int tile = Extra(x, y), at = tile < 0 ? 0 : Place(x, y);
            if (tile < 0) return work();
            var m = Game.Memory;
            m.SetWord(at, Grass);
            try { return work(); }
            finally
            {
                if (m.Word(at) == Grass) m.SetWord(at, (ushort)tile);
                else if (m.Word(at) == Hole && tile != Grass) { _edges.RemoveAll(e => e.X == (x & ~15) && e.Y == (y & ~15)); _edges.Add(new Edge { X = x & ~15, Y = y & ~15, Tile = tile, World = Screen(x, y) & 0x40 }); }
            }
        }
        finally { if (away) s_leave(); }
    }

    // wo das Spiel die Kachel dieser Stelle hat (Overworld_GetTileAttributeAtLocation)
    private static int Place(int x, int y)
    {
        var m = Game.Memory;
        return Map + ((((y & ~15) - m.Word(BaseY) & m.Word(MaskY)) * 8 | (x >> 3) - m.Word(BaseX) & m.Word(MaskX)) & ~1);
    }

    // Die Kachel am Rand eines Baums, in der nur die GBA-Fassung graben laesst, sonst -1. Was die Kachel zur Wand macht, bleibt eine Wand: dort graebt er nicht
    private int Extra(int x, int y)
    {
        int screen = Screen(x, y);
        if (_soft == null || screen < 0) return -1;
        int column = x >> 4 & 31, row = y >> 4 & 31, n = row * 32 + column, tile = Game.Memory.Word(Place(x, y));
        if ((_soft[screen * 128 + n / 8] >> n % 8 & 1) == 0 || GbaRom.Soft.Contains(tile)) return -1;
        if (!_maps.TryGetValue(screen, out var map)) _maps[screen] = map = Game.World.Overworld.GameScreenMap((AreaId)screen);
        return tile == map[row, column] && Game.World.Overworld.Map16Behaviors(tile).All(b => b is Floor or Soil) ? tile : -1;
    }

    // ---------------------------------------------------------------- die Blaetter ueber dem Loch

    /// <summary>Jedes Bild: was vom Baum in ein gegrabenes Feld ragt.</summary>
    public void Draw()
    {
        if (_edges.Count == 0 || !Game.World.IsPlaying || Game.World.IsIndoors) return;
        int world = Area & 0x40;
        for (int i = _edges.Count - 1; i >= 0; i--)
        {
            var e = _edges[i];
            if (e.World != world || Area >= 0x80) continue;
            int tile = Game.World.Overworld.TileAt(e.X + 8, e.Y + 8);
            if (tile == -1) continue;
            if (tile != Hole) { _edges.RemoveAt(i); continue; }
            Paint(e);
            Game.Graphics.DrawWorld(e.Picture, 0, e.X, e.Y - 1, s_style);          // der Boden steht im Bild eine Zeile hoeher als die Figuren
        }
    }
    private static readonly PictureStyle s_style = new() { InFront = true, Priority = 3, Blended = true };

    // die Kachel, wie sie gerade im Bildspeicher steht, ohne die Grasflaeche (die hat nur die Farbe des Bodens oder gar keine)
    private void Paint(Edge e)
    {
        var screen = Textbox.Screen;
        if (screen == null) { e.Picture ??= new ModImage(16, 16, new uint[256]); return; }
        var parts = Parts(e.Tile);
        int look = 17;
        foreach (int part in parts)
        {
            for (int i = 0; i < 16; i++) look = look * 31 + screen[Chars + (part & 0x3FF) * 16 + i & 0x7FFF];
            for (int i = 1; i < 16; i++) look = look * 31 + Game.Memory.Get_main_palette_buffer((part >> 10 & 7) * 16 + i);
        }
        if (e.Picture != null && e.Seen == look) return;
        e.Seen = look;
        var picture = new uint[256];
        for (int q = 0; q < 4; q++)
        {
            int part = parts[q], from = Chars + (part & 0x3FF) * 16;
            if ((part & 0x3FF) == (Plain & 0x3FF)) continue;
            for (int y = 0; y < 8; y++)
            {
                int line = (part & 0x8000) != 0 ? 7 - y : y, low = screen[from + line & 0x7FFF], high = screen[from + 8 + line & 0x7FFF];
                for (int x = 0; x < 8; x++)
                {
                    int bit = (part & 0x4000) != 0 ? x : 7 - x, color = low >> bit & 1 | (low >> bit + 8 & 1) << 1 | (high >> bit & 1) << 2 | (high >> bit + 8 & 1) << 3;
                    if (color != 0) picture[((q >> 1) * 8 + y) * 16 + (q & 1) * 8 + x] = Textbox.Color(Game.Memory.Get_main_palette_buffer((part >> 10 & 7) * 16 + color));
                }
            }
        }
        e.Picture = new ModImage(16, 16, picture);
    }

    private const int Plain = 0x08AA, Looks = 70;          // die Grasflaeche; kMap16ToMap8, die Tafel des Spiels
    private static readonly Func<int, int, ushort> s_part = Type.GetType("Triforge.ZeldaGame.Assets, Triforge.Game") is { } t
        && t.GetMethod("GetAssetU16", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, new[] { typeof(int), typeof(int) }) is { } m ? (Func<int, int, ushort>)Delegate.CreateDelegate(typeof(Func<int, int, ushort>), m, false) : null;
    private static int[] Parts(int tile) => Enumerable.Range(0, 4).Select(q => s_part == null || s_part(Looks, Grass * 4) != Plain ? Plain : s_part(Looks, tile * 4 + q)).ToArray();
}
