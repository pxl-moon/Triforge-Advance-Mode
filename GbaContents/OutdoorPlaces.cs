using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Kleine Stellen der Oberwelt, die auf dem GBA anders sind, jede mit eigenem Schalter. Was der Boden fuer Link ist, sagt dort die untere der beiden Karten eines Bildschirms
/// (Europa 15148C, dazu die Tafel der Bodenarten 15F6E0). Das Spiel fragt den Boden nur nach dem Ort, nicht nach Licht- oder Schattenwelt: gesetzt ist deshalb immer nur
/// die Seite, auf der Link gerade ist. Umgestellt wird eine Stelle erst, wenn er weit genug weg ist. Die Figuren stehen in den Listen ab 2A34D0.
/// </summary>
internal sealed class OutdoorPlaces(ModContext ctx)
{
    private const int Graveyard = 0x14, Far = 768;
    private const int Chicken = 0x0B, Zora = 0x52, RedTree = 0xDB, Saved = 3;        // ab hier gilt die dritte Figurenliste der Lichtwelt

    private const uint LightGround = 72 | 152 << 8 | 72 << 16, DarkGround = 144 | 136 << 8 | 80 << 16;       // 2669 und 2A32, wie das Spiel sie setzt

    private readonly record struct Field(int Screen, int X, int Y, int Width, int Height);
    private sealed class Place(string name, bool fresh, bool picture, params Field[] fields)
    {
        public readonly string Name = name;
        public readonly bool Fresh = fresh, Picture = picture;                       // ab Werk; und ob es auch anders aussieht
        public readonly Field[] Fields = fields;
        public bool Stands, Walks;                                                   // steht so; und der Boden ist gerade gesetzt
    }

    private readonly Place[] _places =
    {
        new("GraveLeap", true, false, new(Graveyard, 48, 27, 2, 1), new(Graveyard, 54, 27, 2, 1)),
        new("TowerStairs", true, false, new Field(0x44, 31, 13, 2, 3)),
        new("BridgeRest", false, true, new Field(0x5D, 42, 4, 3, 4)),
        new("TreeLedges", false, false, new(0x1B, 14, 6, 8, 2), new(0x1C, 46, 6, 8, 2), new(0x24, 40, 46, 8, 2), new(0x64, 40, 46, 8, 2), new(0x56, 14, 18, 8, 2),
            new(0x63, 0, 46, 3, 2), new(0x1D, 44, 13, 2, 5), new(0x45, 62, 63, 2, 1)),
        // Die oberste Reihe von Statuen, Hecke, Baumstumpf und Knochenboegen. Das Bild liegt auch im SNES-Spiel schon vor Link, nur der Boden ist dort fest
        new("LowTops", false, false,
            new(0x00, 53, 56, 1, 1), new(0x01, 51, 51, 1, 1), new(0x09, 28, 9, 4, 1), new(0x18, 60, 16, 4, 1), new(0x19, 0, 16, 8, 1), new(0x28, 18, 6, 1, 1),
            new(0x28, 54, 18, 1, 1), new(0x40, 40, 17, 1, 1), new(0x40, 45, 17, 1, 1), new(0x40, 60, 17, 1, 1), new(0x40, 14, 41, 1, 1), new(0x40, 19, 41, 1, 1),
            new(0x40, 28, 41, 1, 1), new(0x40, 33, 41, 1, 1), new(0x40, 53, 56, 1, 1), new(0x41, 1, 17, 1, 1), new(0x41, 12, 45, 1, 1), new(0x41, 17, 45, 2, 1),
            new(0x41, 23, 45, 1, 1), new(0x41, 51, 51, 1, 1), new(0x42, 26, 14, 1, 1), new(0x48, 58, 13, 1, 1), new(0x48, 63, 13, 1, 1), new(0x48, 24, 21, 1, 1),
            new(0x48, 29, 21, 2, 1), new(0x48, 35, 21, 1, 1), new(0x48, 38, 21, 1, 1), new(0x48, 43, 21, 1, 1), new(0x48, 27, 37, 1, 1), new(0x48, 32, 37, 1, 1),
            new(0x48, 10, 59, 1, 1), new(0x50, 27, 32, 1, 1), new(0x50, 33, 32, 1, 1), new(0x50, 38, 32, 1, 1), new(0x68, 18, 6, 1, 1), new(0x68, 54, 18, 1, 1),
            new(0x6D, 40, 9, 4, 1), new(0x6D, 46, 9, 4, 1), new(0x6D, 26, 19, 4, 1), new(0x6D, 40, 19, 4, 1), new(0x6D, 46, 19, 4, 1), new(0x6D, 52, 19, 4, 1)),
        new("PotionTree", false, true, new Field(0x16, 30, 31, 8, 11)),
    };

    private GbaPack _rom;
    private Delegate _ground;
    private bool _chicken, _zora, _trees;
    private int _leaping, _check, _last = -1, _side = -1;

    /// <summary>Link ist auf dem Friedhof ueber einen Grabstein gesprungen und unten angekommen.</summary>
    public event Action LeaptGrave;

    public bool Graves { get => On("GraveLeap"); set => Put("GraveLeap", value); }
    public bool Stairs { get => On("TowerStairs"); set => Put("TowerStairs", value); }
    public bool Bridge { get => On("BridgeRest"); set => Put("BridgeRest", value); }
    public bool Ledges { get => On("TreeLedges"); set => Put("TreeLedges", value); }
    public bool Tops { get => On("LowTops"); set => Put("LowTops", value); }
    public bool Tree { get => On("PotionTree"); set => Put("PotionTree", value); }
    /// <summary>Das Huhn im Dorf der Verstossenen: 41,51 statt 40,39, wo auf dem GBA der neue Laden steht.</summary>
    public bool Hen { get => On("VillageHen"); set => Put("VillageHen", value); }
    /// <summary>Steht der neue Laden? Dann muss das Huhn auch ohne seinen Schalter weichen, es saesse sonst mitten in der Hauswand.</summary>
    public Func<bool> Shop = () => false;
    /// <summary>Koenig Zora: 59,5 statt 59,4.</summary>
    public bool King { get => On("ZoraPlace"); set => Put("ZoraPlace", value); }
    /// <summary>Drei Baeume ohne rote Rubine, wenn Agahnim im Schloss besiegt ist (Gebiete 18 und 2A, Figur 50 statt DB). Der Baum des Holzfaeller-Raetsels (54) behaelt sie.</summary>
    public bool Trees { get => On("RubyTrees"); set => Put("RubyTrees", value); }

    private bool On(string name) => RebuiltRooms.Testing ? RebuiltRooms.Tested(name) : ctx.Settings.Get(name, _places.FirstOrDefault(p => p.Name == name)?.Fresh ?? false);
    private void Put(string name, bool on) => ctx.Settings.Set(name, on);

    public void Set(GbaPack rom)
    {
        _rom = rom;
        foreach (int screen in _places.SelectMany(p => p.Fields).Select(f => f.Screen).Distinct()) rom.PlaceOutside(screen);
        foreach (var p in _places.Where(p => p.Stands)) { Walk(p, false); Paint(p, true); }
    }

    private static int Here => !Game.World.IsIndoors && Game.World.ModWorld == null && Game.World.Area is { } area && (int)area < 0x80 ? (int)area : -1;

    public void Frame()
    {
        int here = Here;
        foreach (var p in _places)
        {
            bool on = On(p.Name);
            if (on != p.Stands && !Near(p, here))
            {
                Walk(p, false);
                p.Stands = on;
                Paint(p, on);
                ctx.Log($"Ort {p.Name} {(on ? "wie auf dem GBA" : "wie im SNES-Spiel")}");
            }
            bool walks = p.Stands && here >= 0 && p.Fields.Any(f => Side(f.Screen) == Side(here));
            if (walks != p.Walks || walks && p.Walks && _side != Side(here)) Walk(p, walks);
        }
        if (!ReferenceEquals(_ground, Game.Graphics.Palettes.GroundColor))             // jemand hat die Farben umgestellt
        {
            _ground = Game.Graphics.Palettes.GroundColor;
            foreach (var p in _places.Where(p => p.Stands)) Paint(p, true);
        }
        if (here >= 0) _side = Side(here);
        if (here >= 0 && _last < 0) _check = 10;
        _last = here;
        if (_check > 0 && Game.World.IsPlaying && --_check == 0) Free(here);
        Figures();
        Leap(here);
    }
    public void Forget() => (_leaping, _check) = (0, 10);

    private static int Side(int screen) => screen & 0x40;
    private static int WorldX(Field f) => (f.Screen & 7) * 512 + f.X * 8;
    private static int WorldY(Field f) => (f.Screen >> 3 & 7) * 512 + f.Y * 8;
    private static bool Near(Place p, int here) => here >= 0 && p.Fields.Any(f => Side(f.Screen) == Side(here) && Math.Abs(Game.Link.X - WorldX(f)) < Far && Math.Abs(Game.Link.Y - WorldY(f)) < Far);

    // Was der Boden ist: nur die Felder auf Links Seite der Welt
    private void Walk(Place p, bool on)
    {
        var tiles = Game.World.Tiles;
        int side = Here is >= 0 and var here ? Side(here) : -1;
        foreach (var f in p.Fields) tiles.SetOutdoors(null, WorldX(f), WorldY(f), f.Width, f.Height, null);
        p.Walks = on;
        if (!on) return;
        foreach (var f in p.Fields.Where(f => Side(f.Screen) == side))
        {
            var map = _rom.PlaceOutside(f.Screen);
            for (int y = 0; y < f.Height; y++)
                for (int x = 0; x < f.Width; x++) tiles.SetOutdoors(null, WorldX(f) + 8 * x, WorldY(f) + 8 * y, (TileBehavior)map[4096 + (f.Y + y) * 64 + f.X + x]);
        }
    }

    // Wer mitten im Gebiet weiterspielt, koennte im Festen stehen
    private void Free(int here)
    {
        if (!_places.Any(p => p.Walks && p.Picture && Near(p, here)) || Escape.From(Game.Link.X, Game.Link.Y, 64) is not { } free) return;
        ctx.Log($"Link stand im Festen, von {Game.Link.X},{Game.Link.Y} nach {free.X},{free.Y}");
        (Game.Link.X, Game.Link.Y) = free;
    }

    // Die Farbe hinter den Kacheln steht in keiner Tafel. Ein Kachelbild kennt nur die des SNES-Spiels, mit den Farben des GBA ist sie heller (GbaColors)
    private static uint Ground(uint color) => (color & 0xF8F8F8) is LightGround or DarkGround && Game.Graphics.Palettes.GroundColor is { } shown ? shown(color) : color;

    private void Paint(Place p, bool on)
    {
        if (!p.Picture) return;
        foreach (var f in p.Fields)
        {
            bool dark = Side(f.Screen) != 0;
            Game.World.Tiles.ClearPicture(null, WorldX(f), WorldY(f), f.Width * 8, f.Height * 8, dark);
            if (!on) continue;
            var map = _rom.PlaceOutside(f.Screen);
            var patch = new TilePatch(TileLook.Of((AreaId)f.Screen).WithColors(Ground), f.Width, f.Height);
            for (int y = 0; y < f.Height; y++) for (int x = 0; x < f.Width; x++) patch[x, y] = map[(f.Y + y) * 64 + f.X + x];
            Game.World.Tiles.SetPatch(null, WorldX(f), WorldY(f), patch, TileLayer.Ground, false, dark);
        }
    }

    // ---------------------------------------------------------------- Figuren: gelten, wenn das Gebiet das naechste Mal geladen wird

    private void Figures()
    {
        bool away = Hen || Shop();
        if (away != _chicken) Move(0x58, 40, 39, 41, 51, Chicken, _chicken = away);
        if (King != _zora) Move(0x81, 59, 4, 59, 5, Zora, _zora = King);
        bool bare = Trees && Game.Memory.sram_progress_indicator >= Saved;       // vorher steht an derselben Stelle ein Baum mit einer Fee
        if (bare == _trees) return;
        _trees = bare;
        foreach (var (area, x, y) in new[] { (0x18, 24, 10), (0x2A, 21, 20), (0x2A, 15, 24) })
            if (bare) Game.World.Areas[(AreaId)area].HideGameSprite(x, y); else Game.World.Areas[(AreaId)area].ShowGameSprite(x, y);
        ctx.Log($"Drei Baeume {(bare ? "ohne" : "mit")} rote Rubine");
    }

    private void Move(int number, int x, int y, int toX, int toY, int type, bool on)
    {
        var area = Game.World.Areas[(AreaId)number];
        if (on) { area.HideGameSprite(x, y); area.AddSprite(toX, toY, (SpriteId)type); }
        else { area.RemoveSprite(toX, toY); area.ShowGameSprite(x, y); }
        ctx.Log($"Figur {type:X2} in {number:X2} steht bei {(on ? toX : x)},{(on ? toY : y)}");
    }

    // ---------------------------------------------------------------- der Sprung ueber den Grabstein

    // Die Kanten liegen gleich ueber den beiden Steinen neben dem grossen Grab: wer dort abspringt, landet darunter
    private void Leap(int here)
    {
        var m = Game.Memory;
        if (here != Graveyard || !_places[0].Stands) { _leaping = 0; return; }
        bool air = m.link_player_handler_state is 6 or 11 or 12 or 14 || m.link_auxiliary_state == 2;
        int x = Game.Link.X + 8 - WorldX(new Field(Graveyard, 0, 0, 0, 0)), y = Game.Link.Y - WorldY(new Field(Graveyard, 0, 0, 0, 0));
        if (Game.Launch.Has("GBA_SPRUNG") && (air || _leaping != 0)) ctx.Log($"SPRUNG {x},{y} Zustand {m.link_player_handler_state} {m.link_auxiliary_state} {_leaping}");
        if (_leaping == 0) { if (air && y is > 180 and < 240 && _places[0].Fields.Any(f => x >= f.X * 8 - 8 && x <= (f.X + f.Width) * 8 + 8)) _leaping = 1; return; }
        if (air) return;
        _leaping = 0;
        if (y < 232) return;
        ctx.Log("Ueber einen Grabstein gesprungen");
        LeaptGrave?.Invoke();
    }
}
