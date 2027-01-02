using System.Reflection;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Raeume, die auf dem GBA anders gebaut sind, jeder mit eigenem Schalter. Der Bau kommt Kachel fuer Kachel aus der ROM (GbaRom.Places.cs), gesetzt wird nur in den Feldern
/// unten und nur, wo sonst der blanke Bau des SNES-Spiels laege. Gespeichert wird nichts, und ein Schalter gilt erst, wenn Link in keinem Raum der Gruppe steht.
/// Eispalast 9E und BE: ein grosser Block ueber der Grube statt zweier kleiner; unten drei Schiebebloecke hinter drei Pflocken statt des Bodenschalters, der Weg nach Sueden
/// steht offen (Kopf 1657EC: Aufgabe 16 wird 0, Tuer 81 von Art 18 zu 0). Turm 4D: Podest und Truhe. Turm 8B: linke Haelfte. Sumpf 36: Nische und zwei Kruege.
/// Schildkroetenfelsen B6: zwei Kristallschalter. Raum 3: ohne das Feld fuer Telepathie (sein Zeichner 81780 tut nichts mehr, das Muster fehlt in der Karte).
/// Hoehle 10C: Europa EF010 vergleicht die ganze Raumnummer, im SNES-Spiel (SpritePrep_Eyegore) gilt 10C als 0C und aus den Eyegores werden Goriyas.
/// </summary>
internal sealed class RebuiltRooms(ModContext ctx)
{
    private const int Telepathy = 0x13, Peg = 0x16, Chest = 0x19, BigBlock = 0x2C, Pot = 0x2F;       // Dinge, die das Spiel selbst stellt
    private const int UpperIce = 0x9E, LowerIce = 0xBE, Secret = 0x003, Cave = 0x10C;
    private const int Eyegore = 0x83, RedEyegore = 0x84;

    // Welche Bloecke schon verschoben oder gefallen sind, merkt sich das Spiel, bis Link den Palast verlaesst: solange wird dort nicht umgebaut
    private const int IcePalace = 18;

    private readonly record struct Field(int Room, int X, int Y, int Width, int Height);
    private sealed class Place(string name, bool fresh, params Field[] fields)
    {
        public readonly string Name = name;
        public readonly bool Fresh = fresh;                                          // ab Werk, wie bei "Only New Content"
        public readonly Field[] Fields = fields;
        public bool Stands;                                                          // so steht es gerade
        public readonly HashSet<int> Foreign = new();                                // hat schon eine andere Mod umgebaut
    }

    private readonly Place[] _places =
    {
        new("RebuiltIce", false, new(UpperIce, 42, 39, 16, 20), new(LowerIce, 37, 44, 22, 10)),
        new("TowerPodium", false, new Field(0x4D, 25, 41, 14, 3)),
        new("TowerPots", false, new Field(0x8B, 5, 7, 22, 40)),
        new("SwampAlcove", false, new(0x36, 2, 4, 15, 12), new(0x36, 36, 10, 1, 5), new(0x36, 27, 10, 1, 5)),
        new("TurtleCrystals", false, new Field(0xB6, 0, 0, 0, 0)),
        new("QuietSecret", false, new Field(Secret, 6, 40, 20, 18)),
        new("CaveEyegores", false, new Field(Cave, 0, 0, 0, 0)),
    };

    private static readonly MethodInfo s_values = Inner.Method("Sprite", "SpritePrep_LoadProperties", 1);
    private static string s_test => PlaceTest.Choice;                                // Testschalter: diese Orte an, alle anderen aus (auch OutdoorPlaces)

    private readonly Dictionary<int, ushort[]> _plain = new();
    private GbaPack _rom;
    private bool _drawing, _listens;
    private int _check;

    /// <summary>Das Blockraetsel im umgebauten Eispalast ist geloest: einer der drei Bloecke ist zur Seite geschoben.</summary>
    public event Action SolvedBlocks;

    public bool Ice { get => On("RebuiltIce"); set => Put("RebuiltIce", value); }
    public bool Podium { get => On("TowerPodium"); set => Put("TowerPodium", value); }
    public bool Pots { get => On("TowerPots"); set => Put("TowerPots", value); }
    public bool Alcove { get => On("SwampAlcove"); set => Put("SwampAlcove", value); }
    public bool Crystals { get => On("TurtleCrystals"); set => Put("TurtleCrystals", value); }
    public bool Quiet { get => On("QuietSecret"); set => Put("QuietSecret", value); }
    /// <summary>Das Feld mit Chris Houlihans Nachricht bleibt auch im Raum des GBA liegen, mit dem Text des SNES-Spiels. Auf dem GBA fehlt das Feld; die ROM hat den Text noch, nur ohne den Namen.</summary>
    public bool Houlihan
    {
        get => ctx.Settings.Get("HoulihanFix", true);
        set { ctx.Settings.Set("HoulihanFix", value); foreach (var p in _places) if (p.Stands && p.Fields.Any(f => f.Room == Secret)) Build(p); }
    }
    internal const int Message = 199;
    public bool Eyegores { get => On("CaveEyegores"); set => Put("CaveEyegores", value); }

    private bool On(string name) => s_test != null ? Tested(name) : ctx.Settings.Get(name, _places.First(p => p.Name == name).Fresh);
    private void Put(string name, bool on) => ctx.Settings.Set(name, on);
    internal static bool Tested(string name) => s_test == "alle" || s_test.Split(',').Contains(name);
    internal static bool Testing => s_test != null;

    public void Set(GbaPack rom)
    {
        _rom = rom;
        foreach (int room in _places.SelectMany(p => p.Fields).Select(f => f.Room).Where(r => r != Cave).Distinct()) rom.Place(room);
        foreach (var p in _places) if (p.Stands) Build(p);                           // eine andere Fassung der ROM
        if (_listens) return;
        _listens = true;
        Game.Events.World.RoomDrawn.Subscribe(e => Drawn(e.Room));
        Game.Events.World.BlockRested.Subscribe(e =>
        {
            if (Here != LowerIce || !_places[0].Stands || (e.X, e.Y) == (e.FromX, e.FromY)) return;
            ctx.Log($"Eispalast: Block von {e.FromX & 511},{e.FromY & 511} nach {e.X & 511},{e.Y & 511}, Raetsel geloest");
            SolvedBlocks?.Invoke();
        });
    }

    private static int Here => Game.World.IsIndoors && Game.World.Room is { } room ? (int)room : -1;

    public void Frame()
    {
        int here = Here;
        bool rests = Abroad.Now;                                                    // in der Zukunft von Broadcast Mode bleibt alles, wie es war
        foreach (var p in _places)
        {
            bool on = On(p.Name) && !rests;
            if (on == p.Stands || p.Fields.Any(f => f.Room == here) || p.Name == "RebuiltIce" && here >= 0 && Game.Memory.cur_palace_index_x2 == IcePalace) continue;
            p.Stands = on;
            if (on) Build(p); else Restore(p);
        }
        if (here == Cave && _places[6].Stands && s_values != null) Wake();
        if (_check > 0 && Game.World.IsPlaying && --_check == 0) Free();
    }

    // ---------------------------------------------------------------- die Listen: gelten ab dem naechsten Betreten

    private void Build(Place p)
    {
        foreach (int number in p.Fields.Select(f => f.Room).Distinct().Where(r => r != Cave))
        {
            var room = Game.World.Rooms[(RoomId)number];
            if (room.IsChanged && !_mine.Contains(number)) { p.Foreign.Add(number); ctx.LogWarning($"Raum {number:X2} hat schon eine andere Mod umgebaut, er bleibt so"); continue; }
            p.Foreign.Remove(number);
            _mine.Add(number);
            room.Set(Rebuilt(room, number));
        }
        ctx.Log($"Umbau {p.Name} steht");
    }
    private readonly HashSet<int> _mine = new();

    private void Restore(Place p)
    {
        foreach (int number in p.Fields.Select(f => f.Room).Distinct()) if (_mine.Remove(number)) Game.World.Rooms[(RoomId)number].Reset();
        ctx.Log($"Umbau {p.Name} ist weg");
    }

    private static bool Movable(RoomObject o) => o.SpecialId is { } id && (int)id is Peg or Chest or BigBlock or Pot;

    private RoomDefinition Rebuilt(Room room, int number)
    {
        var to = room.Original;
        var from = _rom.Place(number);
        foreach (var layer in to.Objects) layer.RemoveAll(o => Movable(o) || number == Secret && !Houlihan && o.SpecialId is { } id && (int)id == Telepathy);
        for (int i = 0; i < from.Things.Length; i += 4)
            if (RoomObject.FromStored(from.Things[i + 1], from.Things[i + 2], from.Things[i + 3]) is var o && Movable(o)) to.Objects[from.Things[i]].Add(o);
        for (int i = 0; i < from.Doors.Length; i += 2)
            foreach (var layer in to.Doors)
                if (layer.FindIndex(d => d.Lo == from.Doors[i]) is >= 0 and var at && layer[at].Type != from.Doors[i + 1]) layer[at] = RoomDoor.FromStored(from.Doors[i], from.Doors[i + 1]);
        to.Secrets.Clear();
        for (int i = 0; i < from.Secrets.Length; i += 3) to.Secrets.Add(RoomSecret.FromStored((ushort)(from.Secrets[i] | from.Secrets[i + 1] << 8), from.Secrets[i + 2]));
        to.Blocks.Clear();
        for (int i = 0; i < from.Blocks.Length; i += 2) to.Blocks.Add(RoomBlock.FromStored((ushort)(from.Blocks[i] | from.Blocks[i + 1] << 8)));
        // dieselben Figuren an anderer Stelle; die Fallen zaehlt das GBA um eins weiter, ihre Art bleibt die des SNES-Spiels
        if (to.Sprites.Count * 3 == from.Figures.Length && to.Sprites.Select((s, i) => s.Type + (s.IsTrap ? 1 : 0) == from.Figures[3 * i + 2]).All(same => same))
            for (int i = 0; i < to.Sprites.Count; i++) to.Sprites[i] = RoomSprite.FromStored(from.Figures[3 * i], from.Figures[3 * i + 1], to.Sprites[i].Type);
        else ctx.LogWarning($"Raum {number:X2}: die Figuren der ROM passen nicht, sie bleiben stehen");
        to.Tag1 = (RoomTag)from.Tag;
        return to;
    }

    // ---------------------------------------------------------------- der Bau: bei jedem Betreten ueber den des SNES-Spiels

    private void Drawn(Room room)
    {
        int number = (int)room.Id;
        if (_drawing || _places.FirstOrDefault(p => p.Stands && p.Fields.Any(f => f.Room == number)) is not { } place || place.Foreign.Contains(number) || number == Cave) return;
        var map = _rom.Place(number).Map;
        var plain = Plain(room, number);
        int count = 0;
        foreach (var f in place.Fields.Where(f => f.Room == number))
            for (int y = f.Y; y < f.Y + f.Height; y++)
                for (int x = f.X; x < f.X + f.Width; x++)
                {
                    int i = y * 64 + x;
                    if (((map[i] ^ plain[i]) & 0xDFFF) == 0 || Game.Memory.Get_dung_bg2(i) != plain[i]) continue;       // gleich, oder da steht ein Krug, ein Block, eine Truhe
                    room.SetDrawnTile(x, y, map[i]);
                    count++;
                }
        _check = 2;
        ctx.Log($"Raum {number:X2} wie auf dem GBA: {count} Kacheln");
    }

    // Der Raum des SNES-Spiels ohne alles, was das GBA nicht in der Karte hat, sondern selbst stellt
    private ushort[] Plain(Room room, int number)
    {
        if (_plain.TryGetValue(number, out var plain)) return plain;
        var bare = room.Original;
        var things = _rom.Place(number).Things;
        for (int layer = 0; layer < 3; layer++)
        {
            bare.Doors[layer].Clear();
            bare.Objects[layer].RemoveAll(o => Movable(o) || o.SpecialId is { } id && (int)id == Telepathy
                || Enumerable.Range(0, things.Length / 4).Any(i => things[4 * i] == layer && (things[4 * i + 1], things[4 * i + 2], things[4 * i + 3]) == (o.B0, o.B1, o.B2)));
        }
        _drawing = true;
        try
        {
            var picture = Game.Graphics.RoomDrawing(bare);
            plain = new ushort[4096];
            for (int i = 0; i < plain.Length; i++) plain[i] = picture.TileAt(i & 63, i >> 6, false);
        }
        finally { _drawing = false; }
        return _plain[number] = plain;
    }

    // Wer mitten im Raum weiterspielt, koennte in einer neuen Mauer stehen: dann auf den naechsten freien Boden
    private void Free()
    {
        int number = Here;
        if (!_places.Any(p => p.Stands && p.Fields.Any(f => f.Room == number && f.Width > 0))) return;
        if (Escape.From(Game.Link.X, Game.Link.Y, 96) is not { } free) return;
        ctx.Log($"Raum {number:X2}: Link stand in einer Mauer, von {Game.Link.X & 511},{Game.Link.Y & 511} nach {free.X & 511},{free.Y & 511}");
        (Game.Link.X, Game.Link.Y) = free;
    }

    // ---------------------------------------------------------------- die Hoehle am Schildkroetenfelsen

    private void Wake()
    {
        var m = Game.Memory;
        for (int k = 0; k < 16; k++)
        {
            if (m.Get_sprite_type(k) is not (Eyegore or RedEyegore) || m.Get_sprite_state(k) != 9 || m.Get_sprite_B(k) == 0) continue;
            m.Set_sprite_B(k, 0);
            s_values.Invoke(null, new object[] { k });
            ctx.Log($"Hoehle 10C: Figur {k} ({m.Get_sprite_type(k):X2}) bleibt ein Eyegore");
        }
    }
}

/// <summary>Der naechste freie Platz fuer Link, falls er in etwas Festem steht.</summary>
internal static class Escape
{
    public static (int X, int Y)? From(int x, int y, int far)
    {
        if (!Solid(x + 8, y + 17)) return null;
        for (int away = 8; away <= far; away += 8)
            for (int dy = -away; dy <= away; dy += 8)
                for (int dx = -away; dx <= away; dx += Math.Abs(dy) == away ? 8 : 2 * away)
                    if (Fits(x + dx, y + dy)) return (x + dx, y + dy);
        return null;
    }

    private static bool Fits(int x, int y)
    {
        for (int dy = 9; dy <= 23; dy += 7) for (int dx = 1; dx <= 15; dx += 7) if (Kind(x + dx, y + dy) != 0) return false;
        return true;
    }

    private static int Kind(int x, int y) => Game.World.Tiles.BehaviorAt(x, y) is { } kind ? (int)kind : 1;
    private static bool Solid(int x, int y) => Kind(x, y) is 1 or 2 or 3 or 0x26 or 0x43;
}
