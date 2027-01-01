using Triforge.Api;

namespace GbaContents;

public sealed class GbaContentsMod : Mod
{
    public override string Id => "GbaContents";
    public override string Name => "Advance Mode";
    public override Version Version => typeof(GbaContentsMod).Assembly.GetName().Version is { } v ? new(v.Major, v.Minor, v.Build) : new(0, 0, 0);       // steht nur in GbaContents.csproj
    public override string Author => "pxl_moon";
    public override string Description => "Früher Test: der Palast der vier Schwerter mit Gegnern, Rätseln, vier Bossen und dem Kampf gegen die vier Links, gelesen aus deiner eigenen GBA-ROM. "
        + "Die Mod enthält keine ROM, Grafik, Musik oder Texte aus dem Spiel. Du brauchst deine eigene ROM von A Link to the Past & Four Swords.\n\n"
        + "Early test: the Palace of the Four Sword with its enemies, puzzles, four bosses and the fight against the four Links, read from your own GBA ROM (Europe, USA or Japan). No ROM and no game data are included.";

    private const string Old = "meine-gba-rom.gba";         // so lag sie bis 0.4.0 im Ordner der Mod
    internal string Roms => _ctx.PathOf("roms");

    private ModContext _ctx;
    internal string Status => _status?.Invoke() ?? Say.Two("Noch keine GBA-ROM ausgewählt.", "No GBA ROM chosen yet.");
    private Func<string> _status;          // erst beim Lesen: dann stimmt die Sprache auch nach einem Wechsel
    /// <summary>Ein gebauter Teil des Palasts.</summary>
    internal sealed class Place
    {
        public Palace.Part Part;
        public RoomId Id;
        public GbaRom.Room Read;
        public List<GbaPack.Half> Halves;                // die Fallgitter auf halbem Weg
        public GbaRom.Room Other;                        // derselbe Raum, alles Veraenderliche im anderen Zustand
        public byte[] Kinds, LowKinds;                   // wie Link sie erlebt; LowKinds: das untere Stockwerk
        public byte[] OtherKinds, OtherLow;
        public readonly List<Palace.Pot> Pots = new();
        public readonly List<(int X, int Y)> Torches = new();
        public readonly List<Puzzles.Patch> Pegs = new();
        public readonly List<int> Listed = new();        // welchen Platz die Gegner des Raums in der Liste der ROM haben
        public readonly Dictionary<(int X, int Y), int> LikeLikes = new();
        public List<(GbaRom.Moving Tile, ModImage Picture)> Moving, Burning;      // Burning: die Flammen brennender Fackeln
        public readonly List<(Facing Side, RoomArea Area)> Exits = new();
        public uint[] Low;                               // das untere Stockwerk (BDa), hinter allem gezeichnet
        public ModImage LowPicture;
    }

    internal readonly List<Place> Places = new();
    private readonly List<WorldLight> _lights = new();
    private int _shown = -1, _phase, _wait;
    private bool _ready;
    private GbaPack _rom;
    internal GbaPack Pack => _rom;
    internal Doorkeeper Keeper;
    private Hud _hud;
    private GbaCamera _camera;
    private Inventory _inventory;
    private GbaInventory _board;
    private RetroSet _feats;
    private Shovel _shovel;
    private Digging _digging;
    private Icons _icons;
    private Outside _outside;
    private LikeLike _likeLike;
    private Mosaic _mosaic;
    internal FourLinks Links;
    internal Puzzles Puzzles;
    internal Arrival Arrival;
    private Fallen _beaten;
    internal Bosses Bosses;
    internal Swords Swords;
    internal Torches Torches;
    private Water _water;
    private Dive _dive;
    private Signs _signs;
    private SparklingRocks _rocks;
    private Ponds _ponds;
    private GanonArm _arm;
    private WitchChin _chin;                         // Broadcast Mode liest und stellt _chin.On: nicht umbenennen
    internal Ending Ending;
    private Counters _counters;
    private Maple _maple;                            // Broadcast Mode liest und stellt _maple.On: nicht umbenennen
    private Bird _bird;
    private FluteSpot _spot;
    private Prowlers _prowlers;
    private Shops _shops;
    private Title _title;
    private Texts _texts;
    private Presets _presets;
    private QuestBook _quests;
    internal Lumberjack Lumberjack;
    private Statues _statues;
    private Hurricane _hurricane;
    private GbaSounds _sounds;
    internal GbaColors Colors;
    private readonly Dash _dash = new();
    private Digits _digits;
    private Nameplate _plate;
    private Textbox _text;
    private FloorSign _sign;
    private LampCone _cone;
    private bool _lit;                               // Triforges Lichteffekt, wie er beim Bau der dunklen Raeume war
    internal Nameplate Plate => _plate;
    internal static string Language => Game.Launch.Has("GBA_SPRACHE") ? Game.Launch.Get("GBA_SPRACHE") : Game.Edition.Language switch { "us" => "en", "fr-c" => "fr", var own => own };       // so nennt Triforge das Englisch der USA und das Franzoesisch Kanadas.       // Testschalter: Texte der ROM in einer anderen Sprache

    internal Place Here => _ready && Game.World.IsIndoors ? Places.Find(p => p.Id == Game.World.Room) : null;

    public override void LoadServer(ModServer server) { }

    public override void Load(ModContext ctx)
    {
        _ctx = ctx;
        Latch();
        Keeper = new Doorkeeper(ctx, _plate = new Nameplate(ctx));
        _plate.InPalace = () => Here != null;
        _camera = new GbaCamera(ctx) { Original = n => _shops?.IsEntrance(n) == true ? 0x88 : Here != null ? 0x85 : n < GbaCamera.Added ? n : -1, Here = () => Here?.Part.Room ?? Game.Memory.dungeon_room_index };
        _text = new Textbox(ctx, _camera);
        _sign = new FloorSign();
        _hud = new Hud(ctx, _camera);
        _outside = new Outside(ctx);
        _likeLike = ctx.RegisterSprite(new LikeLike(ctx));
        _cone = new LampCone(_camera);
        _mosaic = new Mosaic(_camera) { Seen = ctx.Log };
        Links = ctx.RegisterSprite(new FourLinks(this, ctx));
        _digits = new Digits(ctx);
        Puzzles = new Puzzles(this, ctx);
        Arrival = new Arrival(this);
        _beaten = new Fallen(this, ctx);
        Bosses = new Bosses(this, ctx);
        Swords = new Swords(this, ctx);
        Torches = new Torches(this, ctx);
        _water = new Water(ctx);
        _dive = new Dive(ctx);
        _signs = new Signs(this, ctx);
        _rocks = new SparklingRocks(this, ctx);
        _ponds = new Ponds(ctx, () => _hud.On);
        _arm = new GanonArm(ctx, () => _hud.On);
        _chin = new WitchChin(ctx, () => _hud.On);
        _maple = new Maple(ctx);
        _bird = new Bird(ctx);
        _spot = new FluteSpot(ctx);
        _prowlers = new Prowlers(ctx, _likeLike);
        _shops = new Shops(ctx, _likeLike);
        _title = new Title(ctx);
        Game.Ui.Hud.AddFixed(_title.Paint);
        _texts = new Texts(ctx);
        Lumberjack = new Lumberjack(ctx);                                  // vor den Toenen: er tauscht den Ton fuer "falsch"
        _statues = ctx.RegisterSprite(new Statues(ctx));
        _hurricane = new Hurricane(ctx, () => _ready && (Lumberjack.Done || Game.Launch.Has("GBA_WIRBEL")));       // Testschalter
        Keeper.Earned = () => Game.Memory.death_var2 != 0xFFFF && Lumberjack.Done;                          // die ROM fragt dieselbe Stelle: Ganon ist besiegt
        Keeper.Worthy = () => Easy || Keeper.Earned();
        _quests = new QuestBook(this, ctx, () => Keeper.Worthy());
        _sounds = new GbaSounds(ctx);
        Colors = new GbaColors(ctx, () => { if (_ready) Switch(Chosen); });
        _sounds.Start();
        _icons = new Icons(ctx);
        Func<int> swords = () => Game.Launch.Has("GBA_SCHWERTER") ? int.Parse(Game.Launch.Get("GBA_SCHWERTER")) : Swords.Taken;       // Testschalter
        _inventory = new Inventory(() => Here != null, swords, () => Lumberjack.Basket, () => _texts.Named);
        _digging = new Digging(ctx, () => _hud.On);
        _shovel = ctx.RegisterItem(new Shovel(ctx, _icons, _digging));
        _shovel.Start();
        _board = new GbaInventory(ctx, () => Here != null, swords, () => Lumberjack.Basket, () => _hud.Whole, () => _hud.On, _shovel);
        _feats = new RetroSet(this, ctx, Emblem);
        Keeper.Admits = () => _feats.Admitted(Keeper.Fair);
        Ending = new Ending(this, ctx, _counters = new Counters(ctx));
        s_circle = ctx.Log;
        for (int i = 0; i < Palace.Parts.Length; i++)
            Places.Add(new Place { Part = Palace.Parts[i], Id = Game.World.Rooms.NewId(52, i % 8 * 2, i / 8 * 2) });
        _presets = Chooses();
        _presets.Joined("PondGift");                                                 // seit 0.10.2 auch bei "Only New Content"
        ctx.AddMenu("Advance Mode", Menu);
        ctx.AddMenu(Say.Two("Quest-Buch", "Quest book"), QuestBook.Log);
        // vor der Tuer ist immer die Pyramide der Schattenwelt, auch wenn Link aus der Lichtwelt hineingesetzt wurde; ohne Mondperle ist er dort ein Hase
        Game.Sound.OverworldMusic = chosen => !_inside ? chosen : Game.Memory.link_item_moon_pearl != 0 ? (MusicTrack)9 : (MusicTrack)4;
        if (File.Exists(ctx.PathOf(Old)) && Choose(File.ReadAllBytes(ctx.PathOf(Old)))) File.Delete(ctx.PathOf(Old));       // liegt jetzt unter roms
        else if (GbaPack.Known(Roms) is { Count: > 0 } known) Switch(known.Find(k => k.Sha1 == Chosen).Sha1 ?? known[0].Sha1);
        // das Spiel vergisst die Waende, wenn derselbe Raum noch einmal geladen wird: bei jeder Ankunft neu
        Game.Events.World.RoomEntered.Subscribe(e => { Latch(); _mirror = 0; _sign.Enter(Here?.Part.Name); if (_ready) { Lumberjack.Enter(); _statues.Enter(Lumberjack.Riddle); } if (Here is { } p) { _beaten.Enter(p); Arrival.Enter(p); Ahead(); NoDungeon(); Walls(p); Lamps(p); Storeys(p); _shown = -1; Torches.Enter(p); if (!Peace) { Bosses.Enter(p); Puzzles.Enter(p); } Music(p); if (p.Part.Name == Palace.Entrance) Keeper.Arrive(); } });
        Game.Events.Frame.Ended.Subscribe(e =>
        {
            if (_ready && Open && !Game.World.IsIndoors) Keeper.Outdoors();
            if (Here?.Part.Name != "8A") Links.Leave();
            if (Here == null) _music = MusicTrack.None; else _inside = true;
            if (Here == null && Game.World.IsPlaying) _inside = false;
            if ((Game.Launch.Has("GBA_TEST") || Game.Launch.Has("GBA_TOUR")) && _heard != Game.Sound.LastMusic) _ctx.Log($"MUSIK {(int)(_heard = Game.Sound.LastMusic):X2} in {Here?.Part.Name ?? "draussen"}");
            foreach (var late in _late.Where(l => l != Here).ToArray()) { _late.Remove(late); Build(late, _rom); }
            _camera.Frame();
            _hud.Frame();
            if (Game.Launch.Has("GBA_ORTE") && e.Frame % 300 == 0) _ctx.Log("ORTE " + Hud.Places());
            _plate.Frame();
            _sign.Frame();
            _text.Frame(_hud.Whole && _hud.Size == Hud.Picture.Original, Here != null);       // in "Neu" ist mehr Welt zu sehen: dort bleibt das Feld so gross wie im Spiel, sonst deckt es Link zu
            Dark();
            _outside.Frame(Here is { Part.ByGame: false } own ? new RoomArea((Game.Link.X & ~511) + own.Part.X, (Game.Link.Y & ~511) + own.Part.Y, own.Part.Width, own.Part.Height) : null, Here != null);
            if (e.Frame is 700 or 900 && Game.Launch.Has("GBA_ZAHLWECHSEL")) _digits.On = e.Frame == 700;       // Testschalter
            if (_ready && e.Frame % 400 == 0 && Game.Launch.Has("GBA_VOREIN"))       // Testschalter: der Reihe nach durch diese Voreinstellungen
            {
                var kinds = Game.Launch.Get("GBA_VOREIN").Split(',');
                if (_preset < kinds.Length) _presets.Choose((Presets.Kind)int.Parse(kinds[_preset++]));
                _ctx.Log($"VOREIN {_presets.Now}, anders als neu: {_presets.Differs(Presets.Kind.New)} | anders als GBA: {_presets.Differs(Presets.Kind.Gba)}");
            }
            if (_ready) Bosses.Looks.Always();
            Wounds(Here != null);
            _water.Frame(Here);
            if (_ready) _dive.Frame(Here != null);
            _signs.Frame();
            if (_ready) { _rocks.Frame(); _ponds.Frame(); _arm.Frame(); }
            _counters.Frame();
            if (_ready) { _shovel.Frame(); _digging.Frame(); }
            bool board = _ready && _board.Frame();
            _icons.Frame(!board);
            if (Game.Launch.Has("GBA_VIERTEL")) Game.Memory.link_magic_consumption = 2;       // Testschalter
            _digits.Frame();
            if (!board) _inventory.Frame();
            _maple.Frame();
            _chin.Frame();
            if (_ready) { _bird.Frame(); _shops.Frame(); _spot.Frame(); _title.Frame(); _texts.Frame(); }
            if (_ready) { Lumberjack.Frame(); _hurricane.Frame(); _quests.Frame(); }
            _feats.Frame();
            Colors.Frame();
            if (Here == null && Colors.Sparks) Sparks();
            _sounds.Frame(Here != null || Ending.Runs);
            Ending.Frame();
            List();
            if (Game.Launch.Has("GBA_MENUE") && _ready && Game.World.IsPlaying && ++_shownMenu == 60)       // Testschalter: das Menue der Mod mit diesen Gruppen offen, "*" alle
            {
                foreach (string name in Game.Launch.Get("GBA_MENUE").Split(',')) _unfolded.Add(name);
                Game.Ui.Screens.Open(Menu());
            }
            if (_watch && _ready && Game.World.IsPlaying) { _watch = false; Ending.Start(); }
            if (Game.Launch.Has("GBA_ABSPANN") && _ready && !_ended && Game.World.IsPlaying && ++_waited > 60) _ended = Ending.Start(int.Parse(Game.Launch.Get("GBA_ABSPANN").TrimEnd('+')), !Game.Launch.Get("GBA_ABSPANN").EndsWith('+'));       // Testschalter: eine Szene, mit + ab ihr alle
            if (Here == null) { Puzzles.Leave(); Arrival.Leave(); }
            PictureSettings.Bright(Here != null);
            _beaten.Frame();
            if (Here is not { } p) { Rescue(); return; }
            Arrival.Frame();
            NoDungeon();
            Keeper.Frame();
            KeepMusic();
            if (Game.Memory.hud_floor_changed_timer != 0)        // nach einem Sturz; Triforges eigene Anzeige bleibt aus, siehe FloorSign
            {
                if (Game.Launch.Has("GBA_BLICK")) _ctx.Log($"ETAGE {e.Frame} {p.Part.Name} M{Game.Memory.main_module_index:X}/{Game.Memory.submodule_index:X} {Game.Memory.hud_floor_changed_timer}");
                _sign.Show(p.Part.Name);
                Game.Memory.hud_floor_changed_timer = 0;
            }
            Torches.Frame(p);
            Flicker(p);
            Floors(p);
            Circle();
            Storey(p);
            _mosaic.Frame(p.Low);
            if (SparksStay) Sparks();
            _dash.Frame(p);
            if (Peace) return;
            Bosses.Frame(p);
            Bosses.Draw(p);
            Puzzles.Frame(p);
            Swords.Frame(p);
        });
        Game.Events.Player.ItemUsing.Subscribe(e => { if ((int)e.Item == Mirror) { _mirror = 3; _counters.MirrorTaken(); } });
        Game.Events.Input.Read.Subscribe(e => { if (Here != null && Textbox.Carries(e, Mirror)) _mirror = 3; });
        Game.Events.Game.Reset.Subscribe(e => Links.Leave());
        // ein geladener Spielstand springt mitten in einen Kampf, dessen Ablauf nur die Mod kennt: er beginnt neu
        Game.Events.Game.StateLoaded.Subscribe(e => { _title.Forget(); _dive.Forget(); _signs.Forget(); _rocks.Forget(); _ponds.Forget(); _camera.Forget(); if (_ready) Lumberjack.Forget(); Restart(); });
        // --GBA_HERZEN=1: zum entspannten Ausprobieren, Link verliert keine Herzen (Treffer, Stuerze und was am Leben direkt zieht)
        if (Game.Launch.Has("GBA_HERZEN"))
        {
            Game.Events.Player.Damaging.Subscribe(e => e.Amount = 0);
            Game.Events.Player.FallHurting.Subscribe(e => e.Amount = 0);
            Game.Events.Frame.Ended.Subscribe(e => { if (Game.World.IsPlaying) Game.Memory.link_health_current = Game.Memory.link_health_capacity; });
            _ctx.Log("TESTHILFE: Link verliert keine Herzen");
        }
        if (Game.Launch.Has("GBA_TEST") || Game.Launch.Has("GBA_LAUF") || Game.Launch.Has("GBA_TASTEN") || Game.Launch.Has("GBA_TOUR") || Game.Launch.Has("GBA_TUERLOG")) new SelfTest(this, _ctx).Start();
    }

    // alles andere, was in der Spieldatei bleibt, steht dort sofort (Doorkeeper.Paid)
    public override void OnSaving(ModFileData data) => _counters.Save(data);
    private bool _ended;
    private int _waited, _shownMenu, _preset;
    private bool _watch;          // der Knopf fuer den Abspann wurde gedrueckt

    // Die Zeilen liegen in Gruppen, die sich auf- und zuklappen lassen; die Seite entsteht dann neu
    private readonly HashSet<string> _unfolded = new();
    private int _folds;

    private void Group(ModMenu menu, string name, string english, string about, Action<ModMenu> lines)
    {
        bool open = _unfolded.Contains(name);
        menu.Button((open ? "- " : "+ ") + Say.Two(name, english), () => { if (!_unfolded.Remove(name)) _unfolded.Add(name); _folds++; }, about);
        if (open) lines(menu);
    }

    private void PutEnemies(bool on)
    {
        _ctx.Settings.Set("PalaceEnemies", on);
        if (_ready) foreach (var p in Places) if (p == Here) _late.Add(p); else Build(p, _rom);
    }

    // "Only New Content": alles, was es im SNES-Spiel nicht gibt, und sonst nichts geaendert. "GBA Mode": dazu sieht und klingt das ganze Spiel wie auf dem GBA
    private Presets Chooses()
    {
        Action<bool> Put(string key) => v => _ctx.Settings.Set(key, v);
        return new Presets(_ctx)
            .Add("PalaceOpen", () => Open, Put("PalaceOpen"), true, true)
            .Add("PalaceEnemies", () => _ctx.Settings.Get("PalaceEnemies", true), PutEnemies, true, true)
            .Add("PalaceHitGray", () => HitGray, Put("PalaceHitGray"), false, true)
            .Add("PalaceSparks", () => SparksStay, Put("PalaceSparks"), false, true)
            .Add("PalaceBossLooks", () => BossLooksOn, Put("PalaceBossLooks"), true, true)
            .Add("PalaceBossGray", () => BossGray, Put("PalaceBossGray"), false, true)
            .Add("PalaceBossRules", () => _ctx.Settings.Get("PalaceBossRules", true), Put("PalaceBossRules"), true, true)
            .Add("PalaceCurrent", () => _water.ShowsCurrent, v => _water.ShowsCurrent = v, true, true)
            .Add("Diving", () => (int)_dive.Allowed, v => _dive.Allowed = (Dive.Where)v, (int)Dive.Where.Everywhere, (int)Dive.Where.Everywhere)
            .Add("CutSigns", () => _signs.On, v => _signs.On = v, true, true)
            .Add("SparklingRocks", () => _rocks.On, v => _rocks.On = v, true, true)
            .Add("Maple", () => _maple.On, v => _maple.On = v, true, true)
            .Add("BirdFrames", () => _bird.On, v => _bird.On = v, true, true)
            .Add("FluteNinth", () => _spot.On, v => _spot.On = v, true, true)
            .Add("KeepShovel", () => _shovel.On, v => _shovel.On = v, true, true)
            .Add("DigFourWays", () => _digging.FourWays, v => _digging.FourWays = v, true, true)
            .Add("DigFinds", () => _digging.Finds, v => _digging.Finds = v, true, true)
            .Add("DigSpeed", () => _digging.Quick, v => _digging.Quick = v, false, true)
            .Add("WellFloats", () => _ponds.Floats, v => _ponds.Floats = v, false, true)
            .Add("FairyLower", () => _ponds.Lowers, v => _ponds.Lowers = v, false, true)
            .Add("PondGift", () => _ponds.Gives, v => _ponds.Gives = v, true, true)
            .Add("PyramidLikeLikes", () => _prowlers.On, v => _prowlers.On = v, true, true)
            .Add("ShieldShop", () => _shops.Shields, v => _shops.Shields = v, true, true)
            .Add("BeeShop", () => _shops.Bees, v => _shops.Bees = v, true, true)
            .Add("QuestBook", () => _quests.On, v => _quests.On = v, true, true)
            .Add("RetroSet", () => _feats.On, v => _feats.On = v, true, true)
            .Add("RetroBonus", () => _feats.More, v => _feats.More = v, false, false)
            .Add("TitleGold", () => _title.Gold, v => _title.Gold = v, true, true)
            .Add("TitleSword", () => _title.Blade, v => _title.Blade = v, false, true)
            .Add("TitleStart", () => _title.Start, v => _title.Start = v, false, true)
            .Add("TitleRest", () => _title.Rest, v => _title.Rest = v, false, true)
            .Add("TitleLabel", () => _title.Label, v => _title.Label = v, true, true)
            .Add("TextCenter", () => _text.Centered, v => _text.Centered = v, true, true)
            .Add("TextsWhole", () => _texts.Whole, v => _texts.Whole = v, false, true)
            .Add("TextsNames", () => _texts.Named, v => _texts.Named = v, false, true)
            .Add("GbaVoice", () => _sounds.Voice, v => _sounds.Voice = v, false, true)
            .Add("GbaEffects", () => _sounds.Effects, v => _sounds.Effects = v, false, true)
            .Add("GbaMusic", () => _sounds.Music, v => _sounds.Music = v, false, true)
            .Add("GbaMusicPalace", () => _sounds.Music && _sounds.OnlyPalace, v => _sounds.OnlyPalace = v, false, false)
            .Add("GbaColors", () => (int)Colors.Chosen, v => Colors.Chosen = (GbaColors.Level)v, (int)GbaColors.Level.Snes, (int)GbaColors.Level.Gba)
            .Add("GbaIcons", () => _icons.On, v => _icons.On = v, false, true)
            .Add("GbaDungeonColors", () => Colors.Dungeons, v => Colors.Dungeons = v, false, true)
            .Add("GbaHands", () => Colors.Hands, v => Colors.Hands = v, false, true)
            .Add("GbaHits", () => Colors.Hits, v => Colors.Hits = v, false, true)
            .Add("GanonArm", () => _arm.On, v => _arm.On = v, false, true)
            .Add("GanonStaff", () => _arm.Staff, v => _arm.Staff = v, true, false)
            .Add("WitchChin", () => _chin.On, v => _chin.On = v, true, false)
            .Add("GbaSparks", () => Colors.Sparks, v => Colors.Sparks = v, false, true)
            .Add("BildGba", () => (int)_hud.Size, v => _hud.Size = (Hud.Picture)v, (int)Hud.Picture.Off, (int)Hud.Picture.Original)
            .Add("GbaHud", () => _hud.On, v => _hud.On = v, false, true)
            .Add("GbaHudBreite", () => (int)(_hud.On && Hud.IsWide ? _hud.Chosen : Hud.Width.Gba), v => _hud.Chosen = (Hud.Width)v, (int)Hud.Width.Gba, (int)Hud.Width.Gba)
            .Add("HerzWort", () => _hud.Word, v => _hud.Word = v, true, false)
            .Add("GbaInventory", () => _board.On, v => _board.On = v, false, true)
            .Add("GbaBrackets", () => _board.Brackets, v => _board.Brackets = v, false, false)
            .Add("GbaZahlen", () => _digits.On, v => _digits.On = v, false, true)
            .Add("Nameplates", () => _plate.Dungeons, v => _plate.Dungeons = v, false, true)
            .Add("FillOutside", () => _outside.On, v => _outside.On = v, false, false);
    }

    private ModMenu Menu()
    {
        var menu = new ModMenu("Advance Mode", Say.Two("Früher Test", "Early test")).RemadeWhen(() => (_folds, Say.German), Menu)
            .Text(() => Status)
            .Text(() => Say.Two($"Die vier Schwerter: {Swords.Count} von 4", $"The four swords: {Swords.Count} of 4"))
            .Button(Say.Two("GBA-ROM auswählen (.gba)", "Choose GBA ROM (.gba)"), () => Game.Ui.Files.Choose(Say.Two("Deine GBA-ROM", "Your GBA ROM"), new[] { ".gba" }, (name, bytes) =>
            {
                Choose(bytes);
            }), Say.Two("A Link to the Past & Four Swords aus Europa, den USA oder Japan. Sie wird einmal entpackt und liegt dann fertig im Ordner der Mod, nur auf deinem Gerät.", "A Link to the Past & Four Swords from Europe, the USA or Japan. It is unpacked once and then stays in the mod's folder, on your device only."))
            .Choice(Say.Two("GBA-Fassung", "GBA version"), GbaPack.Known(Roms).Select(k => (k.Sha1, Say.Region(k.Region))).DefaultIfEmpty(("", Say.Two("Keine", "None"))).ToArray(), () => Chosen, Switch, Say.Two("Welche deiner entpackten GBA-ROMs die Mod nimmt. Die Fassungen unterscheiden sich vor allem in Sprache und Texten.", "Which of your unpacked GBA ROMs the mod uses. The versions differ mostly in language and texts."), () => GbaPack.Known(Roms).Count > 1);
        menu.Choice(Say.Two("Voreinstellung", "Preset"), new[] { (Presets.Kind.New, "Only New Content"), (Presets.Kind.Gba, "GBA Mode"), (Presets.Kind.Custom, "Custom") }, () => _presets.Now, _presets.Choose,
            Say.Two("Only New Content: alles, was es im SNES-Spiel nicht gibt; der Rest bleibt wie dort. Dazu gehören der Palast, der Holzfäller, Tauchen, Maple, der Vogel, zerschlagene Schilder, funkelnde Steine, die Schaufel neben der Flöte, Graben in vier Richtungen, die Bombe oder der Pfeil am Glücksteich, beide neuen Läden, Nebenquests, Erfolge, der goldene Schriftzug im Titelbild und der Hexenkinn-Fix. GBA Mode: dazu Bild, Texte und Klang wie auf dem GBA. Custom: deine eigene Auswahl. Sie gilt von selbst, sobald du einen Schalter änderst.",
                "Only New Content: everything the SNES game doesn't have; the rest stays as it was. This includes the palace, the lumberjack, diving, Maple, the bird, cut signs, sparkling rocks, the shovel next to the flute, digging in four directions, the bomb or arrow at the Pond of Happiness, both new shops, side quests, achievements, the golden subtitle on the title screen and the witch's chin fix. GBA Mode: also picture, texts and sound as on the GBA. Custom: your own choice. It applies by itself as soon as you change a switch."));
        Group(menu, "Palast der vier Schwerter", "Palace of the Four Sword", Say.Two("Der Palast in der Schattenwelt mit seinen Gegnern und Bossen.", "The palace in the Dark World with its enemies and bosses."), m => m
            .Toggle(Say.Two("   Zugang zum Palast", "   Access to the palace"), () => Open, v => _ctx.Settings.Set("PalaceOpen", v), Say.Two("An: Die Öffnung in der Pyramide führt in den Palast. Der Türsteher lässt Link erst weiter, wenn Ganon besiegt ist und die zehn Rätsel des Holzfällers gelöst sind. Aus: Die Öffnung ist da, führt aber nirgendwohin.", "On: the opening in the pyramid leads into the palace. The doorkeeper only lets Link pass once Ganon is beaten and the lumberjack's ten riddles are solved. Off: the opening is there but leads nowhere."))
            .Toggle(Say.Two("   Gegner im Palast", "   Enemies in the palace"), () => _ctx.Settings.Get("PalaceEnemies", true), PutEnemies, Say.Two("Die Gegner stehen, wo sie in deiner ROM stehen, dazu der Raubschleim des GBA. Gilt ab dem nächsten Betreten eines Raums.", "The enemies stand where your ROM puts them, including the GBA's Like Like. Takes effect the next time you enter a room."), () => _ready)
            .Toggle(Say.Two("      Treffer hellgrau", "      Hits flash light gray"), () => HitGray, v => _ctx.Settings.Set("PalaceHitGray", v), Say.Two("Getroffene Gegner im Palast werden wie auf dem GBA kurz hellgrau. Aus: Sie blitzen bunt wie im SNES-Spiel. Ohne deine Wahl gilt es nur mit GBA-Farben. Für die Bosse gibt es einen eigenen Schalter.", "Enemies hit in the palace briefly turn light gray, as on the GBA. Off: they flash in many colors, as on the SNES. Unless you choose, it is on only with GBA colors. The bosses have their own switch."))
            .Toggle(Say.Two("      Funken behalten ihre Farbe", "      Sparks keep their color"), () => SparksStay, v => _ctx.Settings.Set("PalaceSparks", v), Say.Two("Die Funken im Palast sind wie auf dem GBA türkis und bleiben es. Aus: Sie wechseln schnell die Farbe wie im SNES-Spiel. Ohne deine Wahl gilt es nur mit GBA-Farben.", "The sparks in the palace are turquoise and stay that way, as on the GBA. Off: they change color quickly, as on the SNES. Unless you choose, it is on only with GBA colors."))
            .Toggle(Say.Two("      Bosse: Farben und Bilder vom GBA", "      Bosses: GBA colors and graphics"), () => BossLooksOn, v => _ctx.Settings.Set("PalaceBossLooks", v), Say.Two("Helmasaurus ist grün, Arrghus orange mit Quallen statt Wolken, Blind türkis. Heller wie auf dem GBA sind sie nur mit GBA-Farben. Aus: die Bosse sehen aus wie im SNES-Spiel.", "The Helmasaur King is green, Arrghus is orange with jellyfish instead of puffs, Blind is turquoise. They are as bright as on the GBA only with GBA colors. Off: the bosses look as in the SNES game."))
            .Toggle(Say.Two("      Bosse: Treffer und Tod hellgrau", "      Bosses flash light gray"), () => BossGray, v => _ctx.Settings.Set("PalaceBossGray", v), Say.Two("Helmasaurus, Arrghus, Mothula und Blind werden wie auf dem GBA hellgrau, wenn sie getroffen werden und wenn sie sterben. Aus: Sie blitzen dabei bunt wie die anderen Bosse im Spiel. Ohne deine Wahl gilt es nur mit GBA-Farben.", "The Helmasaur King, Arrghus, Mothula and Blind turn light gray when hit and when they die, as on the GBA. Off: they flash in many colors, like the other bosses in the game. Unless you choose, it is on only with GBA colors."), () => BossLooksOn)
            .Toggle(Say.Two("      Bosse wie auf dem GBA", "      Bosses fight as on the GBA"), () => BossRulesOn, v => _ctx.Settings.Set("PalaceBossRules", v), Say.Two("Die vier Bosse kämpfen wie im Palast des GBA: Blind als Onkel, drei Mothulas, Arrghus unter Strom, die Maske des Helmasaur-Königs wächst nach. Aus: Sie kämpfen wie im SNES-Spiel. Gilt ab dem nächsten Betreten des Raums.", "The four bosses fight as in the GBA palace: Blind poses as Link's uncle, there are three Mothulas, Arrghus is electrified, the Helmasaur King's mask grows back. Off: they fight as on the SNES. Takes effect the next time you enter the room."), () => _ready)
            .Toggle(Say.Two("   Strömung im HD-Wasser", "   Current in HD water"), () => _water.ShowsCurrent, v => _water.ShowsCurrent = v, Say.Two("Im Wasserraum des Palasts zieht das Wasser Link nach unten. An: Auch im HD-Wasser ist zu sehen, wie stark, mit brennender Fackel schwächer. Nur mit Triforges HD-Wasser.", "In the palace's water room, the water pulls Link down. On: HD water also shows how strongly; it is weaker while the torch is lit. Only with Triforge's HD water."), () => PictureSettings.HdWater));
        Group(menu, "Neue Möglichkeiten", "New abilities", Say.Two("Was es im SNES-Spiel nicht gibt: Tauchen, Schilder zerschlagen, funkelnde Steine, Maple, der Vogel mit drei Bildern, ein neunter Landeplatz der Flöte, die Schaufel neben der Flöte, Graben in alle vier Richtungen mit Funden, der Schildladen, der neue Laden im Dorf der Verstoßenen, Einträge im Quest-Buch.", "What the SNES game does not have: diving, cutting signs, sparkling rocks, Maple, the bird with three frames, a ninth flute landing place, the shovel next to the flute, digging in all four directions with finds, the shield shop, the new shop in the Village of Outcasts, entries in the quest book."), m => m
            .Choice(Say.Two("   Tauchen mit den Flossen", "   Diving with the flippers"), new[] { (Dive.Where.Off, Say.Two("Aus", "Off")), (Dive.Where.Palace, Say.Two("Im Palast", "In the palace")), (Dive.Where.Everywhere, Say.Two("Überall", "Everywhere")) }, () => _dive.Allowed, v => _dive.Allowed = v, Say.Two("Beim Schwimmen B (Schwert) drücken: Link taucht wie auf dem GBA kurz unter und nichts trifft ihn. Mit A schwimmt er, ohne zu tauchen. Überall: auch draußen, im SNES-Spiel gibt es das nicht.", "Press B (sword) while swimming: Link ducks under water for a moment, as on the GBA, and nothing hits him. With A he swims without diving. Everywhere: outside too, which the SNES game does not have."))
            .Toggle(Say.Two("   Schilder zerschlagen", "   Cutting signs"), () => _signs.On, v => _signs.On = v, Say.Two("Wie auf dem GBA: Ab dem Master-Schwert zerschlägt Link Schilder mit dem Schwert, auch beim Wirbeln und Rennen. Das Kämpferschwert reicht nicht. Im SNES-Spiel gibt es das nicht.", "As on the GBA: from the Master Sword on, Link cuts signs with his sword, also while spinning or dashing. The Fighter's Sword is not enough. The SNES game does not have this."))
            .Toggle(Say.Two("   Funkelnde Steine", "   Sparkling rocks"), () => _rocks.On, v => _rocks.On = v, Say.Two("Wie auf dem GBA: Kommt Link draußen in ein neues Gebiet, funkelt manchmal ein kleiner heller Stein, in der Schattenwelt ein Schädel. Jeder Schlag mit dem Schwert lässt Rubine herausspringen, nach elf Treffern brennende Bomben. Im SNES-Spiel gibt es das nicht.", "As on the GBA: when Link walks into a new area, a small light rock sometimes sparkles, in the Dark World a skull. Every sword strike makes rupees pop out, and after eleven hits lit bombs. The SNES game does not have this."), () => _ready && SparklingRocks.Works)
            .Toggle(Say.Two("   Maple in der Hexenhütte", "   Maple in the witch's hut"), () => _maple.On, v => _maple.On = v, Say.Two("Hinter dem Tresen der Hexenhütte sitzt Maple wie auf dem GBA. Ihr Bild kommt aus deiner ROM, Angebot und Ablauf bleiben gleich. Der Schalter gilt auch in Broadcast Mode. Ist das nicht installiert, bleibt der Punkt darunter grau.", "Maple sits behind the counter of the witch's hut, as on the GBA. Her picture comes from your ROM; what is for sale and how it works stay the same. The switch also applies in Broadcast Mode. If that is not installed, the line below stays gray."), () => _ready)
            .Toggle(Say.Two("      Maple im BS-Zauberladen", "      Maple in the BS magic shop"), () => _maple.On && BsMaple.On, v => BsMaple.On = v, Say.Two("An: Maple steht auch im Zauberladen der Zukunft. Aus: dort bleibt die Gehilfin der Sendung, und Maple gibt es nur in deiner Zeit. Dafür muss Broadcast Mode installiert sein.", "On: Maple also stands in the future's magic shop. Off: the broadcast's assistant stays there, and Maple is only in your time. Requires Broadcast Mode to be installed."), () => _ready && _maple.On && BsMaple.Runs)
            .Toggle(Say.Two("   Vogel mit drei Flügelbildern", "   Bird flaps in three frames"), () => _bird.On, v => _bird.On = v, Say.Two("Der Vogel der Flöte schlägt wie auf dem GBA mit drei Bildern. Im SNES-Spiel sind nur zwei davon zu sehen, obwohl alle drei da sind.", "The flute's bird flaps in three frames, as on the GBA. The SNES game shows only two of them, although it has all three."))
            .Toggle(Say.Two("   Neunter Landeplatz der Flöte", "   Ninth flute landing place"), () => _spot.On, v => _spot.On = v, Say.Two("Der Vogel der Flöte bringt Link auch auf den Berg über dem Schildkrötenfelsen, wie auf dem GBA. Der Platz steht auf der Karte, sobald der Schildkrötenfelsen in der Schattenwelt offen ist.", "The flute's bird also takes Link to the mountain above Turtle Rock, as on the GBA. The place is on the map once Turtle Rock in the Dark World is open."), () => _ready)
            .Toggle(Say.Two("   Schaufel behalten", "   Keep the shovel"), () => _shovel.On, v => _shovel.On = v, Say.Two("Wie auf dem GBA behält Link die Schaufel, wenn er die Flöte bekommt. Hat er die Flöte schon, ist die Schaufel gleich wieder da. Im GBA-Inventar liegt sie auf ihrem eigenen Platz, im Inventar des SNES-Spiels auf der Seite hinter dem letzten Gegenstand. Läuft die Mod „Keep The Shovel“ mit, übernimmt sie das.", "As on the GBA, Link keeps the shovel when he gets the flute. If he already has the flute, the shovel is back at once. In the GBA inventory it has its own place; in the SNES game's inventory it is on the page after the last item. If the mod \"Keep The Shovel\" is running, that mod takes care of it."), () => _ready && _shovel.Free)
            .Toggle(Say.Two("   Graben in vier Richtungen", "   Digging in four directions"), () => _digging.FourWays, v => _digging.FourWays = v, Say.Two("Wie auf dem GBA gräbt Link auch nach oben und unten, dort, wo er hinsieht, mit eigenen Bildern aus deiner ROM. Im SNES-Spiel gräbt er immer nur links oder rechts neben sich. Läuft die Mod „Keep the Shovel“ mit, übernimmt sie das.", "As on the GBA, Link also digs up and down, where he is looking, with pictures of his own from your ROM. In the SNES game he only ever digs to his left or right. If the mod \"Keep the Shovel\" is running, it takes over."), () => _ready)
            .Toggle(Say.Two("   Funde beim Graben", "   Finds while digging"), () => _digging.Finds, v => _digging.Finds = v, Say.Two("Wie auf dem GBA springt beim Graben manchmal ein Herz, ein kleiner Zauberkrug oder ein Rubin aus der Erde, und an drei Stellen liegt einmalig ein ganzer Haufen Rubine. Im SNES-Spiel findet man nur beim Grabespiel etwas. Läuft die Mod „Keep the Shovel“ mit, gelten deren Funde, dazu unsere drei Haufen.", "As on the GBA, a heart, a small magic jar or a rupee sometimes pops out of the earth, and in three places a whole pile of rupees lies buried once. In the SNES game only the digging game has finds. If the mod \"Keep the Shovel\" is running, its finds apply, plus our three piles."), () => _ready)
            .Toggle(Say.Two("   Graben so schnell wie auf dem GBA", "   Digging as fast as on the GBA"), () => _digging.Quick, v => _digging.Quick = v, Say.Two("Link ist mit einem Loch etwas schneller fertig, in 29 statt 41 Bildern.", "Link finishes a hole a little faster, in 29 instead of 41 frames."), () => _ready)
            .Toggle(Say.Two("   Raubschleime an der Pyramide", "   Like Likes at the pyramid"), () => _prowlers.On, v => _prowlers.On = v, Say.Two("Links neben der Pyramide der Schattenwelt kriechen wie auf dem GBA vier Raubschleime. Sie halten Link fest und fressen seinen Schild. Gilt ab dem nächsten Betreten des Gebiets. Im SNES-Spiel gibt es sie nicht.", "Four Like Likes creep about to the left of the Dark World's pyramid, as on the GBA. They hold Link and eat his shield. Applies the next time you enter the area. The SNES game does not have them."), () => _ready)
            .Toggle(Say.Two("   Schildladen an der Pyramide", "   Shield shop at the pyramid"), () => _shops.Shields, v => _shops.Shields = v, Say.Two("Der Laden neben der Pyramide verkauft wie auf dem GBA Schilde: den einfachen für 50 Rubine und den Feuerschild für 500. Hat ein Raubschleim deinen Spiegelschild gefressen, gibt es ihn hier für 100 zurück, und der Feuerschild kostet nur noch 70. Im SNES-Spiel liegen dort Feuerschild, Biene und Pfeile.", "The shop beside the pyramid sells shields, as on the GBA: the small one for 50 rupees and the Red Shield for 500. If a Like Like has eaten your Mirror Shield, you get it back here for 100, and the Red Shield costs only 70. In the SNES game this shop has the Red Shield, a bee and arrows."), () => _ready)
            .Toggle(Say.Two("   Neuer Laden im Dorf der Verstoßenen", "   New shop in the Village of Outcasts"), () => _shops.Bees, v => _shops.Bees = v, Say.Two("Im Dorf steht wie auf dem GBA ein Haus, wo im SNES-Spiel nur Trümmer liegen. Darin gibt es eine Biene für 8 und eine Fee für 77 Rubine. Die goldene Biene verkauft der Händler erst, wenn du ihm selbst eine gezeigt hast, dann für 88. Haus und Einrichtung stehen wie in deiner ROM.", "As on the GBA, a house stands in the village where the SNES game has only ruins. It sells a bee for 8 and a fairy for 77 rupees. The owner sells the golden bee only after you have shown him one yourself, then for 88. House and furniture stand as in your ROM."), () => _ready)
            .Toggle(Say.Two("   Nebenquests im Quest-Buch", "   Side quests in the quest book"), () => _quests.On, v => _quests.On = v, Say.Two("Die Rätsel des Holzfällers und der Palast stehen im Quest-Buch, sobald sie offenstehen. Das Buch findest du auf der Seite der Mod unter „Advance Mode“. Dort kannst du eine Quest auch in der Anzeige und auf der Karte zeigen lassen.", "The lumberjack's riddles and the palace are in the quest book as soon as they are open. You find the book on the mod's page, below \"Advance Mode\". There you can also show a quest on the HUD and the map.")));
        Group(menu, "Klang", "Sound", Say.Two("Links Stimme, Geräusche und Musik vom GBA. Alles einzeln wählbar.", "Link's voice, sound effects and music from the GBA. Each has its own switch."), m => m
            .Toggle(Say.Two("   Links Stimme", "   Link's voice"), () => _sounds.Voice, v => _sounds.Voice = v, Say.Two("Link ruft wie auf dem GBA: beim Schlagen, Wirbeln, Springen, Fallen und wenn er getroffen wird. Die Rufe entstehen aus deiner ROM.", "Link shouts as on the GBA: when he strikes, spins, jumps, falls or gets hit. The shouts are made from your ROM."), () => _ready)
            .Toggle(Say.Two("   GBA-Geräusche", "   GBA sound effects"), () => _sounds.Effects, v => _sounds.Effects = v, Say.Two("Schwert, Türen, Gegner, Menü und alles andere klingt wie auf dem GBA. Dauergeräusche wie der Regen bleiben die des SNES-Spiels.", "Sword, doors, enemies, menu and everything else sound as on the GBA. Continuous sounds such as rain stay as on the SNES."), () => _ready)
            .Toggle(Say.Two("   GBA-Musik", "   GBA music"), () => _sounds.Music, v => _sounds.Music = v, Say.Two("Alle Stücke in der Fassung des GBA. Beim ersten Mal entstehen sie im Hintergrund aus deiner ROM; bis ein Stück fertig ist, spielt das des SNES-Spiels. Sie brauchen etwa 150 MB.", "Every track in its GBA version. The first time, they are made from your ROM in the background; until a track is ready, the SNES one plays. They take about 150 MB."), () => _ready)
            .Toggle(Say.Two("      Nur im Palast der vier Schwerter", "      Only in the Palace of the Four Sword"), () => _sounds.OnlyPalace, v => _sounds.OnlyPalace = v, Say.Two("An: Draußen bleibt die Musik des SNES-Spiels.", "On: outside, the music of the SNES game stays."), () => _ready && _sounds.Music)
            .Text(() => _sounds.Progress));
        Group(menu, "Farben und Grafik", "Colors and graphics", Say.Two("Farben und Bilder wie auf dem GBA. Alles einzeln wählbar.", "Colors and graphics as on the GBA. Each has its own switch."), m => m
            .Choice(Say.Two("   GBA-Farben", "   GBA colors"), new[] { (GbaColors.Level.Snes, Say.Two("Aus (SNES)", "Off (SNES)")), (GbaColors.Level.Gba, "GBA"), (GbaColors.Level.Strong, Say.Two("GBA, kräftig", "GBA, vivid")) }, () => Colors.Chosen, v => Colors.Chosen = v, Say.Two("Das GBA hellt jede Farbe auf. GBA: die Stufe, die dort ab Werk eingestellt ist. Kräftig: die dritte Stufe aus dem Menü des GBA. Gilt im ganzen Spiel, genau ab dem nächsten Raum oder Gebiet.", "The GBA brightens every color. GBA: the level it is set to by default. Vivid: the third level in the GBA's menu. Applies to the whole game, fully from the next room or area on."), () => _ready)
            .Toggle(Say.Two("   Symbole vom GBA", "   GBA icons"), () => _icons.On, v => _icons.On = v, Say.Two("Die Farben der Gegenstände im Inventar und in der Anzeige: Hammer, Zauberpulver und Schaufel gelb, die Stiefel rot, der Pfeil golden mit blauen Federn.", "The colors of the items in the inventory and the HUD: hammer, Magic Powder and shovel yellow, the boots red, the arrow golden with blue feathers."))
            .Toggle(Say.Two("   Dungeons der Schattenwelt", "   Dark World dungeons"), () => Colors.Dungeons, v => Colors.Dungeons = v, Say.Two("In Dungeons und Höhlen der Schattenwelt haben die Gegner die Farben der Schattenwelt: Qualle und Kyameron sind dort grün statt blau.", "In the dungeons and caves of the Dark World, enemies have the colors of the Dark World: Baris and Kyamerons are green there instead of blue."), () => _ready)
            .Toggle(Say.Two("   Links Hände bleiben hautfarben", "   Link's hands stay bare"), () => Colors.Hands, v => Colors.Hands = v, Say.Two("Mit den Handschuhen werden Links Hände im SNES-Spiel grau oder golden, auf dem GBA nicht.", "With the gloves, Link's hands turn gray or golden on the SNES, but not on the GBA."), () => _ready)
            .Toggle(Say.Two("   Getroffene Gegner hellgrau", "   Enemies flash light gray when hit"), () => Colors.Hits, v => Colors.Hits = v, Say.Two("Im ganzen Spiel, außerhalb des Palasts: Getroffene Gegner werden kurz hellgrau, statt bunt zu blitzen. Für den Palast gibt es dort einen eigenen Schalter.", "In the whole game outside the palace: enemies briefly turn light gray when hit, instead of flashing in many colors. The palace has its own switch for this."), () => _ready)
            .Toggle(Say.Two("   Funken behalten ihre Farbe", "   Sparks keep their color"), () => Colors.Sparks, v => Colors.Sparks = v, Say.Two("Im ganzen Spiel, außerhalb des Palasts: Ein Funke ist türkis oder orange und bleibt es, statt schnell zu wechseln. Für den Palast gibt es dort einen eigenen Schalter.", "In the whole game outside the palace: a spark is turquoise or orange and stays that way, instead of changing quickly. The palace has its own switch for this."), () => _ready)
            .Toggle(Say.Two("   Wunschbrunnen: Gegenstand schwebt", "   Wishing well: item floats"), () => _ponds.Floats, v => _ponds.Floats = v, Say.Two("Der Gegenstand, den die Fee am Wunschbrunnen zeigt, schwebt wie auf dem GBA langsam auf und ab. Im SNES-Spiel steht er still.", "The item shown by the fairy at the wishing well slowly floats up and down, as on the GBA. In the SNES game it stays still."), () => _ready && Ponds.CanFloat)
            .Toggle(Say.Two("   Feen am Wasser stehen tiefer", "   Pond fairies appear lower"), () => _ponds.Lowers, v => _ponds.Lowers = v, Say.Two("Die Fee am Wunschbrunnen, am Glücksteich und in der Pyramide erscheint wie auf dem GBA 10 Punkte tiefer als im SNES-Spiel.", "The fairy at the wishing well, at the Pond of Happiness and in the pyramid appears 10 pixels lower than in the SNES game, as on the GBA."), () => _ready)
            .Toggle(Say.Two("   Glücksteich: Bombe oder Pfeil", "   Pond of Happiness: bomb or arrow"), () => _ponds.Gives, v => _ponds.Gives = v, Say.Two("Lässt die Fee am Glücksteich Link mehr Bomben oder Pfeile tragen, steigt nach dem Gespräch wie auf dem GBA eine Bombe oder ein Pfeil aus ihm auf, mit der Melodie dazu.", "When the fairy at the Pond of Happiness lets Link carry more bombs or arrows, a bomb or an arrow rises from him after the talk, as on the GBA, with the item fanfare."), () => _ready && Ponds.CanGive)
            .Toggle(Say.Two("   Ganons Arm am Dreizack", "   Ganon's trident arm"), () => _arm.On, v => _arm.On = v, Say.Two("Hält Ganon seinen Dreizack, sind Hand und Unterarm wie auf dem GBA gezeichnet. Seine Schatten behalten auch auf dem GBA den alten Arm.", "When Ganon holds his trident, his hand and forearm are drawn as on the GBA. His phantoms keep the old arm, on the GBA too."), () => _ready && GanonArm.Works)
            .Toggle(Say.Two("      Stab-Fix", "      Fixed staff"), () => _arm.On && _arm.Staff, v => _arm.Staff = v, Say.Two("Auf dem GBA verschwindet der Stab in dieser Haltung schon hinter Ganons Schulter. An: Er läuft davor durch bis in die Faust. Nur zusammen mit Ganons Arm vom GBA.", "On the GBA, the staff already disappears behind Ganon's shoulder in this pose. On: it passes in front of it, down to his fist. Only together with the GBA's trident arm."), () => _ready && GanonArm.Works && _arm.On)
            .Toggle(Say.Two("   Hexenkinn-Fix", "   Witch's chin fix"), () => _chin.On, v => _chin.On = v, Say.Two("An: Zwei weiße Punkte unter dem Gesicht der Hexe sind braun, also ihr Kinn. Aus: weiß wie im SNES- und im GBA-Spiel. Gilt, sobald du das Gebiet neu betrittst. Der Schalter gilt auch in Broadcast Mode.", "On: two white dots below the witch's face are brown, as her chin. Off: white, as in the SNES and GBA games. Applies when you next enter the area. The switch also applies in Broadcast Mode.")));
        Group(menu, "Titelbild", "Title screen", Say.Two("Schrift, Schwert und Startzeile des Titelbilds vom GBA. Zu sehen, sobald das Titelbild das nächste Mal kommt.", "The GBA's lettering, sword and start line for the title screen. Shown the next time the title appears."), m => m
            .Toggle(Say.Two("   Goldener Schriftzug", "   Golden subtitle"), () => _title.Gold, v => _title.Gold = v, Say.Two("„A Link to the Past“ steht wie auf dem GBA in Gold auf dem Titelbild. Dazu kommt unten die Jahreszeile des GBA. So siehst du gleich beim Start, dass die Mod läuft.", "\"A Link to the Past\" is golden on the title screen, as on the GBA, with the GBA's copyright line below. It also shows you right at the start that the mod is running."), () => _ready)
            .Toggle(Say.Two("   Schwert vom GBA", "   GBA sword"), () => _title.Blade, v => _title.Blade = v, Say.Two("Das blaue Schwert des GBA-Titelbilds.", "The blue sword of the GBA title screen."), () => _ready)
            .Toggle(Say.Two("   „Drücke Start“", "   \"Press Start\""), () => _title.Start, v => _title.Start = v, Say.Two("Die blinkende Zeile des GBA, in deiner Sprache, wenn deine ROM sie hat. Geht auch auf dem Titelbild des SNES-Spiels.", "The GBA's blinking line, in your language if your ROM has it. Also works on the SNES title screen."), () => _ready)
            .Toggle(Say.Two("   Rote Schrift und Hintergrund", "   Red lettering and background"), () => _title.Rest, v => _title.Rest = v, Say.Two("Der Rest des Titelbilds wie auf dem GBA: „The Legend of Zelda“ in Rot, der Hintergrund und die Jahreszeile.", "The rest of the title screen as on the GBA: \"The Legend of Zelda\" in red, the background and the copyright line."), () => _ready)
            .Toggle(Say.Two("   Name und Version der Mod", "   Mod name and version"), () => _title.Label, v => _title.Label = v, Say.Two("Klein unten links auf dem Titelbild. So siehst du gleich, ob du die neueste Version hast.", "Small in the lower left corner of the title screen. It shows you at a glance whether you have the latest version."), () => _ready));
        Group(menu, "Texte", "Texts", Say.Two("Welche Texte aus deiner ROM kommen und wo das Textfeld steht.", "Which texts come from your ROM and where the text box is."), m => m
            .Toggle(Say.Two("   Textfeld in der Mitte", "   Text box in the middle"), () => _text.Centered, v => _text.Centered = v, Say.Two("Steht das Textfeld oben, ist es im Breitbild genau in der Mitte des Bildschirms. Aus: wie im SNES-Spiel, etwas nach rechts und oben versetzt. Felder unten bleiben, wo sie sind.", "When the text box is in its upper place, a wide picture shows it exactly in the middle of the screen. Off: as in the SNES game, slightly up and to the right. Boxes at the bottom stay where they are."))
            .Choice(Say.Two("   GBA-Texte", "   GBA texts"), new[] { (false, Say.Two("Nur neue Inhalte", "New content only")), (true, Say.Two("Ganzes Spiel", "Whole game")) }, () => _texts.Whole, v => _texts.Whole = v, Say.Two("Nur neue Inhalte: Was es im SNES-Spiel nicht gab, spricht mit den Texten des GBA: der Palast, der Holzfäller, die Namen der Dungeons. Ganzes Spiel: auch alle anderen Gespräche, Schilder und Hinweise. In der Sprache deines Spiels, wenn deine ROM sie hat: Europa Deutsch, Englisch, Französisch, Spanisch und Italienisch, USA Englisch. Sonst bleiben die Texte des Spiels.", "New content only: whatever the SNES game did not have speaks with the GBA's texts: the palace, the lumberjack, the dungeon names. Whole game: also every other conversation, sign and hint. In your game's language if your ROM has it: Europe has English, German, French, Spanish and Italian, USA has English. Otherwise the game's own texts stay."), () => _ready)
            .Toggle(Say.Two("   Geänderte Namen", "   Changed names"), () => _texts.Named, v => _texts.Named = v, Say.Two("Einige Personen, Orte und Gegenstände heißen auf dem GBA anders: Aus dem Zauberer wird der Magier, aus den Pegasus-Schuhen die Pegasus-Stiefel. Gilt in den Gesprächen und Schildern auf Deutsch und Englisch und für die Namen im Inventar. Du kannst sie unabhängig von den übrigen Texten wählen. Solange du hier nichts umstellst, gehen die Namen mit den GBA-Texten.", "Some people, places and items have other names on the GBA: the wise men become the sages, the Good Bee becomes the Golden Bee. Works in German and English conversations and signs and for the names in the inventory. You can choose them independently of the other texts. As long as you leave this alone, the names go with the GBA texts."), () => _ready));
        Group(menu, "Anzeige", "HUD", Say.Two("Herzen, Magie, Zahlen und Namen im Bild.", "Hearts, magic, numbers and names on screen."), m => m
            .Toggle("   GBA HUD", () => _hud.On, v => _hud.On = v, Say.Two("Die Anzeige in der Reihenfolge des GBA: Magie, Vorräte, Herzen ohne Schriftzug, Gegenstand. Die Mod nutzt dafür Triforges Option zum Verschieben der Anzeige; beim Ausschalten kommen deine eigenen Positionen zurück.", "The HUD in the GBA's order: magic, supplies, hearts without the word above them, item. The mod uses Triforge's option to move the HUD for this; when you turn it off, your own positions come back."))
            .Toggle("      GBA", () => _hud.On && _hud.Chosen == Hud.Width.Gba, v => { if (v) _hud.Chosen = Hud.Width.Gba; }, Say.Two("So breit wie auf dem GBA, in der Mitte des Bildes. Nur im Breitbild.", "As wide as on the GBA, in the middle of the screen. Widescreen only."), () => _hud.On && Hud.IsWide)
            .Toggle("      4:3", () => _hud.On && _hud.Chosen == Hud.Width.Snes, v => { if (v) _hud.Chosen = Hud.Width.Snes; }, Say.Two("So breit wie das Bild des SNES.", "As wide as the SNES picture."), () => _hud.On)
            .Toggle(Say.Two("      Breit", "      Wide"), () => _hud.On && _hud.Chosen == Hud.Width.Wide, v => { if (v) _hud.Chosen = Hud.Width.Wide; }, Say.Two("Bis an die Ränder des Bildes. Nur im Breitbild.", "Out to the edges of the screen. Widescreen only."), () => _hud.On && Hud.IsWide)
            .Toggle(Say.Two("   Schriftzug über den Herzen", "   Word above the hearts"), () => _hud.Word, v => _hud.Word = v, Say.Two("Ohne ihn rücken die Herzen nach oben. Der GBA hat keinen; für das GBA HUD wird die Wahl getrennt gemerkt.", "Without it, the hearts move up. The GBA has none; for the GBA HUD, your choice is remembered separately."))
            .Toggle(Say.Two("   GBA-Zahlen", "   GBA numbers"), () => _digits.On, v => _digits.On = v, Say.Two("Die Zahlen für Rubine, Bomben, Pfeile und Schlüssel gerade und kräftig wie auf dem GBA, dazu das ½ über der Magieleiste. Sie kommen aus deiner ROM und gehen mit jeder Anordnung der Anzeige.", "The numbers for rupees, bombs, arrows and keys, straight and bold as on the GBA, plus the ½ above the magic meter. They come from your ROM and work with any HUD layout."), () => _ready)
            .Toggle(Say.Two("   GBA-Inventar", "   GBA inventory"), () => _board.On, v => _board.On = v, Say.Two("Das Inventar wie auf dem GBA: Schaufel und Flöte haben eigene Plätze, alle vier Flaschen stehen in einer Spalte, grüne Klammern zeigen die Auswahl. Bilder, Namen und Wörter kommen aus deiner ROM. Links stehen die Knöpfe, die du in diesem Spiel drückst. Aus: das Inventar des SNES-Spiels.", "The inventory as on the GBA: shovel and flute have their own places, all four bottles stand in one column, green brackets mark your choice. Pictures, names and words come from your ROM. The letters on the left are the buttons you press in this game. Off: the inventory of the SNES game."), () => _ready)
            .Toggle(Say.Two("   GBA-Auswahl im SNES-Inventar", "   GBA cursor in the SNES inventory"), () => _board.Brackets, v => _board.Brackets = v, Say.Two("Im Inventar des SNES-Spiels zeigen die grünen Klammern des GBA die Auswahl statt des Kreises. Das GBA-Inventar hat sie immer.", "In the inventory of the SNES game, the GBA's green brackets mark your choice instead of the circle. The GBA inventory always has them."), () => _ready && !_board.On)
            .Toggle("   Nameplates", () => _plate.Dungeons, v => _plate.Dungeons = v, Say.Two("Beim Betreten eines Dungeons steht sein Name im Bild, wie auf dem GBA. Der Text kommt aus deiner ROM.", "When you enter a dungeon, its name appears on screen, as on the GBA. The text comes from your ROM."), () => _ready));
        Group(menu, "Bild", "Screen", Say.Two("Bildgröße und die Flächen neben den Räumen.", "Screen size and the space beside the rooms."), m => m
            .Choice(Say.Two("   Bildgröße GBA", "   GBA screen size"), new[] { (Hud.Picture.Off, Say.Two("Aus", "Off")), (Hud.Picture.Original, "Original (240 x 160)"), (Hud.Picture.New, Say.Two("Neu (336 x 224)", "New (336 x 224)")) }, () => _hud.Size, v => _hud.Size = v, Say.Two("Das Seitenverhältnis des GBA (3:2) mit schwarzen Balken. Original: genau der Ausschnitt des GBA. Neu: man sieht mehr von der Welt. Zusammen mit dem GBA HUD (GBA) sitzt die Anzeige wie dort.", "The GBA's aspect ratio (3:2) with black bars. Original: exactly what the GBA shows. New: you see more of the world. Together with the GBA HUD (GBA), the HUD sits where it does there."))
            .Toggle("   Fill Space Outside Dungeon (Optional)", () => _outside.On, v => _outside.On = v, Say.Two("Im Breitbild ist neben schmalen Dungeonräumen alles schwarz, auch im normalen Spiel. An: Die Fläche wird mit der Randgrafik des Raums gefüllt und nimmt sein Licht an. Mit einem Bildschirm-Effekt (Röhre usw.) bleibt sie schwarz.", "In widescreen, everything beside narrow dungeon rooms is black, in the regular game too. On: the space is filled with the graphics at the room's edge and takes on its light. With a screen effect (CRT etc.) it stays black.")));
        Group(menu, "Erfolge", "Achievements", Say.Two("Die Erfolge der GBA-Fassung auf RetroAchievements, hier in Triforges eigener Liste. Ohne Konto und ohne Punkte.", "The achievements of the GBA version on RetroAchievements, here in Triforge's own list. No account and no points."), m => m
            .Toggle(Say.Two("   GBA-Satz (62 Erfolge)", "   GBA set (62 achievements)"), () => _feats.On, v => _feats.On = v, Say.Two("Titel und Texte wie auf RetroAchievements, die Bedingungen sind nach den Texten nachgebaut. Viele Ziele hat Triforge auch selbst, dann kommen zwei Meldungen. Nur mit Triforges eigenen Erfolgen; hat dein Profil RetroAchievements gewählt, ruhen sie.", "Titles and texts as on RetroAchievements, the conditions are rebuilt from the texts. Triforge has many of these goals itself, then two cards appear. Only with Triforge's own achievements; they rest if your profile uses RetroAchievements."), () => _ready)
            .Toggle(Say.Two("   Bonus-Satz (19 Erfolge)", "   Bonus set (19 achievements)"), () => _feats.More, v => _feats.More = v, Say.Two("Für Profis: Dungeons mit möglichst wenig Ausrüstung, durchspielen ohne Schwerthieb und ein paar Kuriositäten. Elf weitere aus dem Satz fehlen: Sie brauchen Fehler des Originalspiels oder ließen sich nicht sicher nachbauen.", "For experts: dungeons with as little equipment as possible, beating the game without swinging the sword and a few oddities. Eleven more of the set are missing: they need glitches of the original game or could not be rebuilt reliably."), () => _ready));
        Group(menu, "Testhilfen", "Test options", Say.Two("Sprünge zum Ausprobieren.", "Shortcuts for trying things out."), m => m
            .Toggle(Say.Two("   Türsteher lässt jeden durch (Testhilfe)", "   Doorkeeper lets everyone pass (test)"), () => Easy, v => _ctx.Settings.Set("KeeperEasy", v), Say.Two("An: Er verlangt nur seine 20 Rubine. Aus: Er lässt Link erst durch, wenn Ganon besiegt ist und die zehn Rätsel des Holzfällers gelöst sind.", "On: he only asks for his 20 rupees. Off: he lets Link pass only once Ganon is beaten and the lumberjack's ten riddles are solved."))
            .Button(Say.Two("   Lösung in den Korb (Testhilfe)", "   Put the answer in the basket (test)"), () => { Lumberjack.Solve(); _feats.Solved(true); }, Say.Two("Legt die richtige Lösung des laufenden Rätsels in den Korb. Danach mit dem Holzfäller sprechen.", "Puts the right answer to the current riddle in the basket. Then talk to the lumberjack."), () => _ready && Lumberjack.Riddle is > 0 and < 11)
            .Button(Say.Two("   Rätsel von vorn (Testhilfe)", "   Start the riddles over (test)"), () => { Lumberjack.Restart(); _feats.Solved(false); }, Say.Two("Der Holzfäller beginnt wieder mit dem ersten Rätsel. Die Statuen und die Wirbelattacke sind dann auch wieder weg.", "The lumberjack starts again with the first riddle. The statues and the Hurricane Spin are gone again too."), () => _ready && Lumberjack.Riddle > 0)
            .Button(Say.Two("   Zum Eingang des Palasts", "   To the palace entrance"), () => { if (!Keeper.Fair) _feats.Jumped(); Go(Palace.Entrance, 15, 26); }, Say.Two("Bringt Link in den ersten Raum des Palasts der vier Schwerter.", "Takes Link to the first room of the Palace of the Four Sword."), () => _ready && Open && Game.World.IsPlaying)
            .Button(Say.Two("   Zur großen Halle", "   To the great hall"), () => { if (!Keeper.Fair) _feats.Jumped(); Go(Palace.Hall, 16, 28); }, Say.Two("Von hier gehen alle Flügel ab.", "All wings start here."), () => _ready && Open && Game.World.IsPlaying)
            .Button(Say.Two("   Zum Endkampf (Testhilfe)", "   To the final fight (test)"), () => { _feats.Jumped(); Go("8A", 16, 28); }, Say.Two("Direkt zu den vier Links, ohne Bosse und Schwerter. Wie im Original richtet das Master-Schwert dort nur mit der Drehattacke etwas aus, erst das gehärtete und das goldene Schwert treffen auch so.", "Straight to the four Links, without bosses and swords. As in the original, the Master Sword only harms them with the spin attack; the Tempered and Golden Swords also work with normal strikes."), () => _ready && Open && Game.World.IsPlaying)
            .Button(Say.Two("   Abspann ansehen (Testhilfe)", "   Watch the ending (test)"), () => _watch = true, Say.Two("Der Abspann der Schattenwelt mit der Liste am Ende, ohne den Endkampf. Er beginnt, sobald du das Menü schließt. Danach steht Link am Eingang des Palasts.", "The Dark World ending with the list at the end, without the final fight. It starts as soon as you close the menu. Afterwards Link stands at the palace entrance."), () => _ready && Game.World.IsPlaying)
            .Button(Say.Two("   Zurück zu Links Haus", "   Back to Link's house"), ToHouse, Say.Two("Bringt Link sofort nach Hause.", "Takes Link home at once."), () => Game.World.IsPlaying));
        return menu;
    }

    // Etage wie im Original (rechter Fluegel KG1, linker KG2). Die Anzeige oben rechts: FloorSign.
    private static void Storeys(Place p)
    {
        Game.Memory.dung_cur_floor = Game.Memory.dung_cur_floor_cached = (byte)Palace.Floor(p.Part.Name);
    }

    internal void Sheet(string file)          // Testschalter GBA_BOGEN
    {
        var to = new uint[20 * 16 * 7 * 16];
        for (int n = 0; n < 140; n++)
        {
            var one = n < 120 ? _board.Symbol(n) : n < 123 ? Emblem(n + 80) : n == 123 ? _board.Symbol(190) : null;
            if (one != null) for (int p = 0; p < 256; p++) to[(n / 20 * 16 + p / 16) * 320 + n % 20 * 16 + p % 16] = one.GetPixel(p % 16, p / 16);
        }
        using var stream = File.Create(file);
        new ModImage(320, 112, to).SavePng(stream);
    }

    // ein Symbol fuer die Erfolge: 200 alle vier Schwerter nebeneinander, 201 der Rubin, 202 das Herz, sonst die Tafel des Inventars
    private ModImage Emblem(int n)
    {
        if (_rom == null || n < 200) return _rom == null ? null : _board.Symbol(n);
        if (n > 200) return _rom.Tokens().Crop((n - 201) * 16, 0, 16, 16, false);
        var (from, to) = (_rom.HeldSwords(), new uint[256]);
        for (int i = 0; i < 256; i++) to[i] = from.GetPixel(i % 16 / 4 * 16 + 6 + i % 4, i / 16);
        return new ModImage(16, 16, to);
    }

    private bool Easy => _ctx.Settings.Get("KeeperEasy", false) || Game.Launch.Has("GBA_LEICHT");       // GBA_LEICHT: Testschalter
    internal bool IsOpen => Open;
    private bool Open => _ctx.Settings.Get("PalaceOpen", true) && !Game.Launch.Has("GBA_ZU");       // GBA_ZU: Testschalter

    // Musik wie im Original (6DE70 der ROM): im Bossraum sofort die des Kampfes, bei Blind erst, wenn er sich verwandelt, vor den vier Links wird sie leise
    private void Music(Place p)
    {
        string name = p.Part.Name;
        bool boss = !Peace && Palace.BossRooms.Contains(name) && !Bosses.IsBeaten(name);
        _arriving = 90;
        NoQueue();
        if (boss && name == "8A") { Game.Sound.FadeOutMusic(); _music = MusicTrack.None; }
        else Play(boss && !(name == "ECb" && BossRulesOn) ? Tones.Boss : Tones.Palace);
    }

    // Nach einem Sprung (Warpfeld, Menue) startet das Spiel beim Aufblenden das Stueck, das es sich fuer den Eingang gemerkt hat: die Musik finge
    // von vorn an. FF heisst: nichts gemerkt, was laeuft, laeuft weiter
    private static void NoQueue() => Game.Memory.queued_music_control = 0xFF;

    /// <summary>Ein Stueck beginnen, wenn es nicht schon laeuft.</summary>
    internal void Play(MusicTrack track)
    {
        var last = Game.Sound.LastMusic;
        if (_music == track && (last == track || (int)last >= 0xF0)) return;
        Game.Sound.PlayMusic(_music = track);
    }

    /// <summary>Das Stueck der Liste am Ende des Abspanns gibt es nur auf dem GBA (21): aus der ROM des Spielers.</summary>
    internal void PlayList()
    {
        Game.Sound.PlayMusic(_music = Tones.Silent);
        _list = 3;
    }

    // Triforge merkt sich, was vor einer Musikdatei lief, und spielt es nach ihr weiter: erst muss die Stille angekommen sein, sonst kaeme das Stueck der Szenen zurueck.
    // Wer das Ende wegdrueckt, bevor die Datei aus ist, hoerte ohne StopMusic im Titel weiter die Liste: solange sie laeuft, haelt sie jedes Stueck des Spiels zurueck
    private void List()
    {
        if (_list > 0 && --_list == 0) { if (Game.Sound.PlayMusicAt(_rom.Sound("m21"), -1)) _list = Listing; else _ctx.LogWarning("Die Musik der Liste fehlt."); }
        if (_list == 0 || Ending.Runs) return;
        if (_list == Listing) Game.Sound.StopMusic();
        _list = 0;
    }
    private const int Listing = -1;
    private int _list;
    private MusicTrack _music, _heard;
    private int _arriving;
    private bool _inside;

    // kommt Link nicht durch eine Tuer (Menue, Spielstand), setzt das Spiel kurz danach noch die Musik eines gewoehnlichen Dungeons
    private void KeepMusic()
    {
        if (_arriving == 0) return;
        _arriving--;
        NoQueue();
        var last = Game.Sound.LastMusic;
        if (last == _music || (int)last is 0 or >= 0xF0) return;
        if (_music == MusicTrack.None) Game.Sound.FadeOutMusic(); else Game.Sound.PlayMusic(_music);
    }

    // In der ROM gehoert der Eingang des Palasts (85) zu keinem Dungeon (FF): keine Schluessel, keine Karte. Den Spiegel laesst die
    // Routine des GBA (Europa 6D000) dort trotzdem zu. Das SNES-Spiel fragt nur nach dem Dungeon, deshalb hat der Palast fuer die
    // Dauer des Spiegels eine Nummer, die kein Dungeon hat; danach laedt das Spiel den Eingang neu.
    private const int Mirror = 20, NoneAtAll = 0xFF, Unused = 2 * 15, MirrorFade = 25;

    private int _mirror;                    // so viele Bilder lang gilt eine freie Dungeon-Nummer: das Spiel laesst den Spiegel sonst nicht zu
    private void NoDungeon()
    {
        var m = Game.Memory;
        if (_mirror > 0 && m.main_module_index == 7 && m.submodule_index == 0)
        {
            if (_mirror-- == 3) Keeper.Return();
            m.cur_palace_index_x2 = Unused;
            return;
        }
        if (m.cur_palace_index_x2 == NoneAtAll || m.main_module_index != 7 || m.submodule_index == MirrorFade) return;
        m.cur_palace_index_x2 = NoneAtAll;
        m.link_num_keys = NoneAtAll;
    }

    internal Place Of(string name) => Places.Find(p => p.Part.Name == name);
    internal void Tell(string what) => _ctx.Log(what);
    internal void Go(string part, int tileX, int tileY) { Game.World.Rooms.Enter(Of(part).Id, tileX, tileY); }
    private static void ToHouse() => Game.World.Rooms.Enter((RoomId)0x104, 24, 27);

    private string Chosen => _ctx.Settings.Get("GbaRom", "");

    // eine neue ROM vom Spieler
    internal bool Choose(byte[] file)
    {
        if (GbaPack.Add(Roms, file, out var problem) is { } pack) return Use(pack);
        _status = problem;
        _ctx.LogWarning(problem());
        return false;
    }

    // eine der schon entpackten
    internal void Switch(string sha1) { if (GbaPack.Open(Roms, sha1) is { } pack) Use(pack); }

    private bool Use(GbaPack rom)
    {
        var laps = System.Diagnostics.Stopwatch.StartNew();
        var steps = new List<string>();
        void Lap(string what) { steps.Add($"{what} {laps.ElapsedMilliseconds}"); laps.Restart(); }
        bool fresh = rom.Fresh;
        try
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            _ready = false;
            if (Game.Edition.Code is "pw" or "pr")          // Parallel Worlds hat eine eigene Pyramide: der Eingang passt nur ins Standardspiel
            {
                _digits.Set(rom);
                _title.Set(rom);
                rom.Save();
                _ctx.Settings.Set("GbaRom", rom.Sha1);
                _status = () => Say.Two($"ROM erkannt ({rom.Region}). Den Palast gibt es nur im Standardspiel, nicht in {Game.Edition.Name}.", $"ROM recognized ({Say.Region(rom.Region)}). The palace only exists in the standard game, not in {Game.Edition.Name}.");
                _ctx.Log(Status);
                return true;
            }
            Colors.Set(rom);
            var read = new Dictionary<int, GbaPack.Both>();
            foreach (var p in Places)
            {
                int room = p.Part.Room;
                if (!read.TryGetValue(room, out var all)) read[room] = all = rom.Room(room, Peace);
                (p.Read, p.Other, p.Halves) = (all.Read, all.Other, all.Halves);
                p.Pots.Clear();
                p.Pots.AddRange(all.Pots.Where(q => q.X * 8 >= p.Part.X && q.X * 8 < p.Part.X + p.Part.Width && q.Y * 8 >= p.Part.Y && q.Y * 8 < p.Part.Y + p.Part.Height));
                p.Torches.Clear();
                p.Torches.AddRange(all.Torches.Where(t => t.X * 8 >= p.Part.X && t.X * 8 < p.Part.X + p.Part.Width && t.Y * 8 >= p.Part.Y && t.Y * 8 < p.Part.Y + p.Part.Height));
                Kinds(p);
            }
            Lap("Raeume lesen");
            _likeLike.Set(rom.LikeLike(false), rom.LikeLike(true));
            _likeLike.Lost.Set(rom);
            Links.Set(rom);
            _rom = rom;
            _camera.Set(rom);
            _cone.Set(rom.LampCones());
            _sign.Set(rom.FloorLetters());
            _lit = LampCone.ByGame;
            Lap("Vier Links");
            foreach (var p in Places) Build(p, rom);
            if (Game.Launch.Has("GBA_TEST")) foreach (var w in Palace.Ways) foreach (var d in new[] { w.A, w.B }) _ctx.Log($"ANKUNFT {d.Part} {d.Side} {d.X},{d.Y}: {Inside(d)}");
            Lap("Raeume bauen");
            if (!Peace) Bosses.Prepare();
            Keeper.Set(Of(Palace.Entrance).Id, rom);
            _digits.Set(rom);
            _title.Set(rom);
            _texts.Set(rom);
            Swords.Set(rom);
            _icons.Set(rom);
            _shovel.Forget();
            _inventory.Set(rom, GbaContentsMod.Language);
            _board.Set(rom, GbaContentsMod.Language);
            _maple.Set(rom);
            _spot.Set(rom);
            _digging.Set(rom);
            _prowlers.Set(rom);
            _shops.Set(rom);
            Lumberjack.Set(rom);
            _statues.Set(rom);
            _sounds.Set(rom);
            Bosses.Set(rom, GbaContentsMod.Language);
            Ending.Set(rom, GbaContentsMod.Language);
            _ready = true;
            _feats.Set();
            _plate.Set(rom, GbaContentsMod.Language);
            Lap("Rest");
            rom.Save();
            _ctx.Settings.Set("GbaRom", rom.Sha1);
            _status = () => Say.Two($"ROM erkannt ({rom.Region}). Der Palast ist bereit.", $"ROM recognized ({Say.Region(rom.Region)}). The palace is ready.");
            Lap(fresh ? "Entpackt ablegen" : "Ablegen");
            _ctx.Log($"{Status} {Places.Count} Teile in {clock.ElapsedMilliseconds} ms ({string.Join(", ", steps)})");
            return true;
        }
        catch (Exception e)
        {
            _ready = false;
            _status = () => Say.Two("Der Palast konnte nicht aus der ROM gelesen werden.", "The palace could not be read from the ROM.");
            _ctx.LogError(Status, e);
            return false;
        }
    }

    // was die Kacheln fuer Link sind, in beiden Zustaenden
    private static void Kinds(Place p)
    {
        (p.Kinds, p.LowKinds) = Kinds(p, p.Read, Peace);
        (p.OtherKinds, p.OtherLow) = Kinds(p, p.Other, true);
        p.Pegs.Clear();
        for (int y = 0; y < 63; y++)
            for (int x = 0; x < 63; x++)
                if (p.Kinds[y * 64 + x] is 0x66 or 0x67 || p.LowKinds[y * 64 + x] is 0x66 or 0x67) p.Pegs.Add(new(x, y, 1, 1));
    }

    private static (byte[] Kinds, byte[] Low) Kinds(Place p, GbaRom.Room read, bool stairs)
    {
        // Sternfelder (3A, 3B) macht die Mod selbst, fuer das Spiel sind sie Boden. Warp-Felder (4B) sind die des Spiels, siehe Build
        byte Plain(byte kind) => kind is 0x3A or 0x3B ? (byte)0 : Peace && kind is 0x66 or 0x67 ? (byte)0 : kind;
        bool two = p.Part.Name == "BDa";
        // nur der eigene Ausschnitt, an seinem Platz im neuen Raum; alles andere ist Wand
        byte[] Own(byte[] from)
        {
            var own = new byte[64 * 64];
            Array.Fill(own, (byte)1);
            for (int y = p.Part.Y / 8; y < (p.Part.Y + p.Part.Height) / 8; y++)
                for (int x = p.Part.X / 8; x < (p.Part.X + p.Part.Width) / 8; x++) own[y * 64 + x] = Plain(from[y * 64 + x]);
            return own;
        }
        byte[] kinds = Own(read.Kinds), low = two ? Own(read.LowKinds) : kinds;
        // im Wasser gilt die untere Tabelle: hinein geht es ueber die Kante, heraus nur ueber die Stufen
        if (p.Part.Room == 0xDD)
        {
            low = kinds.Select(k => k is >= 0x28 and <= 0x2F ? (byte)1 : k).ToArray();
            WaterStairs(kinds, low);
        }
        // die Tuer nach draussen: 8E ist im Spiel "Ausgang"
        if (p.Part.Name == Palace.Entrance)
            for (int y = Palace.WayOut.Y; y < 64; y++) kinds[y * 64 + Palace.WayOut.X] = kinds[y * 64 + Palace.WayOut.X + 1] = 0x8E;
        foreach (var s in Palace.Steps)
        {
            if (s.Part != p.Part.Name || !stairs && Palace.HiddenStairs[0].Y == s.Y && s.Part == "E9a") continue;
            foreach (var table in two ? new[] { kinds, low } : new[] { kinds })
                for (int y = 0; y < 4; y++)
                    for (int x = 1; x < 3; x++)
                        table[(s.Y + y) * 64 + s.X + x] = (byte)(y is 0 or 3 ? 0 : (s.North ? 0x1D : 0x3D) + (two ? 1 : 0));
        }
        return (kinds, low);
    }

    // Die beiden Treppen im Wasser (Objekte 133 und 233): das Spiel schreibt ihre Kacheln selbst in die Tabellen (ROM 82E4C und 831F0), anders als es im
    // Raumbild steht. Aus dem Wasser steigt Link erst an der aeussersten Stufe, eine Reihe hinter der 0A des Raumbilds, und neben ihr ist beiderseits Wand
    private static void WaterStairs(byte[] kinds, byte[] low)
    {
        void Row(byte[] table, int at, byte side, byte step) => (table[at], table[at + 1], table[at + 2], table[at + 3]) = (side, step, step, side);
        foreach (int step in Enumerable.Range(64, kinds.Length - 128).Where(i => kinds[i] != 0x0A && kinds[i + 1] == 0x0A).ToList())
        {
            bool down = kinds[step + 1 - 64] == 0x08;               // das Wasser liegt darueber: Treppe nach unten hinaus
            int edge = step + (down ? 64 : -64);
            Row(low, edge, 3, 0x0A);
            Row(low, step, 8, 8);
            Row(kinds, edge, 3, 0);
            if (down) Row(kinds, step, 8, 8); else Row(kinds, step, 1, 0x0A);
        }
    }

    /// <summary>Ein Ausschnitt eines Teils: Boden und was darueber liegt, in einem der beiden Zustaende.</summary>
    internal (ModImage Ground, ModImage Top) Cut(Place p, Puzzles.Patch at, bool other)
    {
        var from = other ? p.Other : p.Read;
        int w = at.Wide * 8, h = at.High * 8;
        var ground = new uint[w * h];
        var top = new uint[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = (at.Y * 8 + y) * 512 + at.X * 8 + x;
                (ground[y * w + x], top[y * w + x]) = (from.Ground[i], from.Above[i]);
                if (p.Low != null) (p.Low[i], p.LowPicture) = (from.Low[i], null);
            }
        return (new ModImage(w, h, ground), new ModImage(w, h, top));
    }

    /// <summary>Eine fallende Bodenkachel (Raumpixel): vier Bilder, immer kleiner.</summary>
    internal ModImage FallingTile(Place p, int left, int top)
    {
        if (_fallen.TryGetValue((left, top), out var done)) return done;
        var strip = new uint[64 * 16];
        for (int f = 0; f < 4; f++)
        {
            int size = 16 - f * 4, edge = f * 2;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    strip[(edge + y) * 64 + f * 16 + edge + x] = p.Read.Ground[(top + y * 16 / size) * 512 + left + x * 16 / size];
        }
        return _fallen[(left, top)] = new ModImage(64, 16, strip, 16, 16);
    }
    private readonly Dictionary<(int, int), ModImage> _fallen = new();

    /// <summary>Die aeusserste offene Kachel einer Tuer, von ihrer Oeffnung nach aussen.</summary>
    internal int Outer(Palace.Door d)
    {
        var kinds = Of(d.Part).OtherKinds;                  // dort stehen die Gitter offen
        int dx = d.Side == Facing.Left ? -1 : d.Side == Facing.Right ? 1 : 0, dy = d.Side == Facing.Up ? -1 : d.Side == Facing.Down ? 1 : 0;
        int x = d.X, y = d.Y;
        bool Free(int cx, int cy) => cx is >= 0 and < 64 && cy is >= 0 and < 64 && kinds[cy * 64 + cx] is 0 or 0x22;
        if (!Free(x, y)) _ctx.LogWarning($"Tuer {d} ist zu: {kinds[y * 64 + x]:X2}");
        while (Free(x + dx, y + dy)) { x += dx; y += dy; }
        return dx != 0 ? x : y;
    }

    /// <summary>
    /// Wo Link steht, wenn er durch die Tuer hereinkommt (Raumpixel, seine linke obere Ecke). Tabelle der ROM (Europa 14E30C): in einer gewoehnlichen Tuer
    /// bleibt er im Rahmen stehen, an einem Fallgitter geht er bis dahinter, damit es zufallen kann. Die Gitter zum Schwertraum haengen nur auf der Seite des
    /// Bossraums, auf der anderen macht die ROM (7FEFC) eine gewoehnliche Tuer daraus. Dieselben Werte zeigt eine Aufnahme des Originals
    /// (1:16:39 und 1:45:18 X 24, 1:21:19 und 1:30:22 X 472, 1:30:52 Y 448). Die beiden Treppen der Halle folgen einer eigenen Regel.
    /// </summary>
    internal (int X, int Y) Inside(Palace.Door d)
    {
        int o = Outer(d);
        bool gate = Palace.Gates(d.Part).Contains(d), stairs = IsStair(d);
        return d.Side switch
        {
            Facing.Up => (d.X * 8, d.Y / 32 * 256 + (gate || stairs ? 48 : 32)),
            Facing.Down => (d.X * 8, d.Y / 32 * 256 + (gate ? 192 : 216)),
            Facing.Left => (o * 8, d.Y * 8 - 8),
            _ => ((o - 1) * 8, d.Y * 8 - 8),
        };
    }

    /// <summary>Die Treppen zwischen der Halle und den dunklen Raeumen.</summary>
    internal bool IsStair(Palace.Door d) => d.Side == Facing.Up && (d.Part[..2] == "E9" || d.Part == Palace.Hall && d.X != 31);

    private RoomPortal Portal(Palace.Door from, Palace.Door to)
    {
        int o = Outer(from);
        var area = from.Side switch
        {
            Facing.Up => new RoomArea(from.X * 8, o * 8 - 8, 16, 16),
            Facing.Down => new RoomArea(from.X * 8, o * 8 - 8, 16, 16),
            Facing.Left => new RoomArea(o * 8 - 8, from.Y * 8 - 8, 20, 24),
            _ => new RoomArea(o * 8 - 4, from.Y * 8 - 8, 20, 24),
        };
        var (x, y) = Arrival.Start(to);
        var facing = to.Side switch { Facing.Up => Facing.Down, Facing.Down => Facing.Up, Facing.Left => Facing.Right, _ => Facing.Left };
        return new RoomPortal(area, from.Side, Of(to.Part).Id, x, y, facing);
    }

    private void Build(Place p, GbaPack rom)
    {
        var part = p.Part;
        var room = new RoomDefinition();
        room.CopyLookFrom(Game.World.Rooms[RoomId.KakarikoElderHouseWest].Definition);
        room.Layout = !part.ByGame ? RoomLayout.OneRoom : part.Height == 256 ? RoomLayout.FourQuarters : RoomLayout.TwoColumns;
        if (part.ByGame) room.ArrivalQuadrant = part.Y / 256 * 2 + part.X / 256;
        // oben laesst Triforge 40 Pixel fuer die Anzeige frei; unten hoert die Kamera wie in jedem Dungeon (SNES und GBA) 16 Pixel vor dem Rand auf
        else room.Bounds = new RoomArea(part.X, part.Y + 40, part.Width, part.Height - 56);
        room.PitsHurt = rom.PitsHurt(part.Room);
        room.SortsSpritesByFloor = rom.SortsFigures(part.Room);
        // das Warp-Feld im Schwertraum fuehrt wie in der ROM ins Reiseziel 0 des Raums, dasselbe wie unter einem Loch. Link behaelt dabei seinen Ort:
        // in der Halle liegen an denselben Stellen die Felder, auf denen er ankommt
        if (p.Read.Warps.Any(w => w.X * 8 >= part.X && w.X * 8 < part.X + part.Width && w.Y * 8 >= part.Y && w.Y * 8 < part.Y + part.Height)) room.HoleDestination = Of(Palace.Hall).Id;
        foreach (var (x, y) in p.Torches) room.Torches.Add(new RoomTorch(x, y));
        if (IsDark(p)) room.LightsOut = LampCone.ByGame;      // mit HD-Licht zeigt Triforge den Schein der Lampe, sonst die Mod den des GBA
        room.Portals.AddRange(Palace.Ways.SelectMany(w => new[] { (From: w.A, To: w.B), (From: w.B, To: w.A) })
            .Where(w => w.From.Part == part.Name).Select(w => { var door = Portal(w.From, w.To); p.Exits.Add((w.From.Side, door.Area)); return door; }));
        bool entrance = part.Name == Palace.Entrance;
        if (entrance)
        {
            // die Tuer nach draussen ist eine Tuer des Spiels, wie unten in der Mitte von Schloss Hyrule
            var castle = Game.World.Rooms[(RoomId)0x61].Definition.Doors;
            for (int list = 0; list < castle.Length; list++)
                foreach (var door in castle[list])
                    if (door.Side == Facing.Down && door.DoorType == RoomDoorType.ExitToOverworld)
                    {
                        room.Doors[list].Add(door);
                    }
        }
        if (!Peace) Inhabit(p, room, rom);
        if (!Peace)
            foreach (var pot in p.Pots)
            {
                room.Objects[pot.Low ? 1 : 0].Add(RoomObject.Pot(pot.X, pot.Y));
                if (Palace.Hearts == (part.Name, pot.X, pot.Y)) room.Secrets.Add(new RoomSecret(pot.X, pot.Y, RoomSecretKind.Heart));
            }
        Game.World.Rooms[p.Id].Set(room);
        Walls(p);
        // im Breitbild sieht man neben einem schmalen Raum mehr als ihn: dort schwarz statt der Waende der Vorlage
        ModImage Whole(uint[] whole, uint around)
        {
            var own = new uint[512 * 512];
            Array.Fill(own, around);
            for (int y = part.Y; y < part.Y + part.Height; y++) Array.Copy(whole, y * 512 + part.X, own, y * 512 + part.X, part.Width);
            return new ModImage(512, 512, own);
        }
        // zwei Stockwerke wie in der ROM: im oberen sind Gruben und Gitterluecken durchsichtig, das untere liegt dahinter (Storey).
        // Wer unten geht, ist damit in den Gruben ganz, durch das Gitter in Stuecken und unter dem festen Boden nicht zu sehen
        (p.Low, p.LowPicture) = (p.Read.Low?.ToArray(), null);
        Game.World.Tiles.SetPictureInRoom(p.Id, 0, 0, Whole(p.Read.Ground, 0), 0, TileLayer.Ground);
        Game.World.Tiles.SetPictureInRoom(p.Id, 0, 0, Whole(p.Read.Above, 0), 0, TileLayer.Top);
        List<(GbaRom.Moving, ModImage)> Strips(IEnumerable<GbaRom.Moving> of) => of.Select(m => (m, new ModImage(m.Width * 24, 8, m.Frames, m.Width * 8, 8))).ToList();
        p.Moving = Strips(p.Read.Moving.Where(m => m.X * 8 >= part.X && m.X * 8 < part.X + part.Width && m.Y * 8 >= part.Y && m.Y * 8 < part.Y + part.Height));
        p.Burning = Strips(p.Other.Moving.Where(m => !m.Above && p.Torches.Any(t => m.X == t.X && m.Width == 2 && m.Y >= t.Y && m.Y < t.Y + 2)));
    }

    // wie im Original nur im Schein der Lampe (GBA_HELL: Testschalter)
    private static bool IsDark(Place p) => p.Part.Room == 0xE9 && !Game.Launch.Has("GBA_HELL");

    private void Dark()
    {
        var m = Game.Memory;
        if (_ready && LampCone.ByGame != _lit)
        {
            _lit = !_lit;
            foreach (var p in Places.Where(IsDark))
                if (p != Here) Build(p, _rom);
                else
                {
                    _late.Add(p);
                    if (_lit || m.dung_want_lights_out == 0) continue;
                    // ab jetzt verdunkelt die Mod: das Bild so gemischt wie in jedem hellen Raum
                    m.dung_want_lights_out = m.hdr_dungeon_dark_with_lantern = m.TS_copy = 0;
                    (m.TM_copy, m.CGADSUB_copy, m.overworld_fixed_color_plusminus) = (0x17, 0x20, 0);
                    (m.COLDATA_copy0, m.COLDATA_copy1, m.COLDATA_copy2) = (0x20, 0x40, 0x80);
                }
        }
        _cone.Frame(Here is { } here && IsDark(here) && m.dung_want_lights_out == 0, Torches.Light);
    }

    private static readonly bool Peace = Game.Launch.Has("GBA_FRIEDEN");       // Testschalter fuer Rundgaenge: keine Gegner, alles offen

    // die beiden Schalter gelten ab dem naechsten Raum: mitten im Kampf umgestellt, bliebe er sonst stecken
    internal bool BossRulesOn { get; private set; }
    internal bool Enemies { get; private set; }
    // Grau und ruhige Funken gehoeren zu den GBA-Farben: ohne sie blitzt alles bunt wie im SNES-Spiel, solange der Spieler nichts anderes waehlt
    internal bool HitGray => !Game.Launch.Has("GBA_OHNEGRAU") && _ctx.Settings.Get("PalaceHitGray", Colors.Chosen != GbaColors.Level.Snes);
    internal bool BossGray => _ctx.Settings.Get("PalaceBossGray", Colors.Chosen != GbaColors.Level.Snes);
    private bool SparksStay => _ctx.Settings.Get("PalaceSparks", Colors.Chosen != GbaColors.Level.Snes);
    internal bool LooksOff;      // nur fuer Testlaeufe
    internal bool BossLooksOn => !LooksOff && _ctx.Settings.Get("PalaceBossLooks", true);
    private void Latch() => (BossRulesOn, Enemies) = (_ctx.Settings.Get("PalaceBossRules", true), WantsEnemies);
    private bool WantsEnemies => _ctx.Settings.Get("PalaceEnemies", true) && !Peace;
    private readonly HashSet<Place> _late = new();

    // Die vier Links tragen immer einen Schild, auch wenn Link keinen hat (ROM A70C8). Sein Bild laedt die ROM nur beim Betreten des Palasts und wenn Link
    // einen Schild bekommt (130F14): nach einem Raubschleim ist es also noch der alte, wer ohne kommt, sieht den einfachen (Tabelle 2A71C2)
    internal int LastShield => Game.Memory.link_shield_type is > 0 and var own ? own : _likeLike.Taken;
    internal void ForgetShield() => _likeLike.Taken = 0;
    internal void LoseShield(int shield) => _likeLike.Taken = shield;      // fuer Tests

    internal void Restart()
    {
        Links.Leave();
        Puzzles.Leave();
        Arrival.Leave();
        _beaten.Restart();
        if (Here is not { } p || !Palace.BossRooms.Contains(p.Part.Name) || Bosses.IsBeaten(p.Part.Name)) return;
        _ctx.Log($"Spielstand mitten im Bossraum {p.Part.Name}: der Kampf beginnt neu");
        Bosses.Looks.Always();             // die Bilder des Bosses laedt das Spiel mit dem Raum: vorher muessen die der ROM an ihrem Platz sein
        Game.World.Rooms.Enter(p.Id, p.Part.X / 16 + 8, 28);
    }

    // Zwischen den Raeumen des Palasts liegen in der Karte leere. Dorthin kommt niemand; wer doch dort steht (alter Zwischenstand), beginnt am Eingang
    private void Rescue()
    {
        if (!_ready || !Game.World.IsPlaying || !Game.World.IsIndoors || Game.World.Room is not { } room || (int)room >> 8 != 0x34 || room == _shops.Room) return;
        _ctx.LogWarning($"Leerer Raum {(int)room:X}: zurueck an den Eingang des Palasts");
        Go(Palace.Entrance, 15, 26);
    }

    // Tuersteher und die vier Links macht die Mod selbst
    private static readonly HashSet<byte> s_own = new() { 0xF5, 0xF6 };

    // die Gegner des Raums, wo sie in der ROM stehen; Grafiksatz und Farben haben dort dieselben Nummern wie im SNES-Spiel
    private void Inhabit(Place p, RoomDefinition room, GbaPack rom)
    {
        var part = p.Part;
        var (set, sheets) = rom.FigureSet(part.Room);
        room.SpriteGraphics = set;
        room.Palette = PaletteOf(part.Room);
        SpriteSheetId? Sheet(int i) => sheets[i] == 0xFF ? null : (SpriteSheetId)sheets[i];
        if (Game.Graphics.SpriteSets.Original(set + 0x40).ToArray().All(x => x == null))             // die Saetze des Palasts sind im SNES-Spiel leer
            Game.Graphics.SpriteSets.Set(set + 0x40, Sheet(0), Sheet(1), Sheet(2), Sheet(3));
        int count = 0, place = -1;
        p.Listed.Clear();
        p.LikeLikes.Clear();
        foreach (var f in rom.Figures(part.Room))
        {
            if (!f.IsTrap) place++;
            if (f.IsTrap || s_own.Contains(f.Type) || !WantsEnemies && f.Type != 0x40) continue;
            if (f.X * 16 < part.X || f.X * 16 >= part.X + part.Width || f.Y * 16 < part.Y || f.Y * 16 >= part.Y + part.Height) continue;
            if (f.Type == 0xF8) { room.ModSprites.Add(new RoomModSprite(_likeLike, f.X * 16, f.Y * 16)); p.LikeLikes[(f.X, f.Y)] = place; }
            else { room.Sprites.Add(RoomSprite.FromStored(f.Row, (byte)(f.Column & 0xE0 | f.X), f.Type)); p.Listed.Add(place); }
            count++;
        }
        if (Game.Launch.Has("GBA_TEST") && count > 0) _ctx.Log($"GEGNER {part.Name}: {count}, Satz {set + 0x40:X2} {Convert.ToHexString(sheets)}");
    }

    // 29 und 2A gibt es im SNES-Spiel nicht: dort der Satz mit denselben Figurenfarben
    private static byte PaletteOf(int room) => room == 0x8A ? (byte)0x21 : (byte)0x0F;

    // die bewegten Kacheln (Flammen, Wasser): wie im Original alle 9 Bilder das naechste von dreien, im Wasserraum ohne brennende Fackel alle 3 (12E1C0)
    private void Flicker(Place p)
    {
        if (--_wait <= 0) (_wait, _phase) = (p.Part.Room == 0xDD && !Torches.Burn ? 3 : 9, (_phase + 1) % 3);
        int shown = _phase;
        if (shown == _shown) return;
        _shown = shown;
        foreach (var (tile, picture) in p.Moving)
            Game.World.Tiles.SetPictureInRoom(p.Id, tile.X * 8, tile.Y * 8, picture, shown, tile.Above ? TileLayer.Top : TileLayer.Ground);
        Torches.Flicker(p, shown);
    }

    // Waehrend der Kreis aufgeht, dreht das Spiel Link nach seiner letzten Laufrichtung. Durch eine Treppentuer oben ist er hinaufgelaufen und kommt
    // herunter: er schaute noch zur Tuer, und im dunklen Raum schien die Lampe auf die Wand darueber
    private static void Ahead()
    {
        var m = Game.Memory;
        if (m.main_module_index == 7 && m.submodule_index == 0xF) m.link_direction_last = (byte)(m.link_direction_facing switch { 0 => 8, 2 => 4, 4 => 2, _ => 1 });
    }

    // Auf dem GBA wirkt manche Magie anders: Stalfos verbrennen nicht sofort, ein Terrorpin friert nicht ein. Gilt fuer die Gegner des Palasts,
    // solange Link darin ist; draussen gelten die Werte des Spiels
    private bool _wounds;
    private void Wounds(bool here)
    {
        if (here == _wounds || _rom == null) return;
        _wounds = here;
        foreach (int type in Places.SelectMany(p => _rom.Figures(p.Part.Room)).Where(f => !f.IsTrap && f.Type < 0xD8).Select(f => (int)f.Type).Distinct())
        {
            var rows = _rom.Wounds(type);
            if (rows == null) return;
            var own = Enumerable.Range(0, 16).Select(i => Game.Memory.Get_enemy_damage_data(type * 16 + i) & 15).ToArray();
            if (rows.Select(r => (int)r).SequenceEqual(own)) continue;
            Game.Sprites[(SpriteId)type].WeaponRows = here ? rows.Select((r, i) => r == own[i] ? -1 : r).ToArray() : null;
            if (Game.Launch.Has("GBA_TEST")) _ctx.Log($"WUNDEN {type:X2} {(here ? string.Join(" ", rows.Select((r, i) => r == own[i] ? "-" : $"{i}:{own[i]}>{r}")) : "wie im Spiel")}");
        }
    }

    // Auf dem GBA behaelt jeder Funke seine Farbe: 5B ist tuerkis (45 in der Wertetabelle ab 2A2FEB), 5C orange (43); ihre Routine (D94D0)
    // dreht nur das Bild. Das SNES-Spiel schaltet beide alle zwei Bilder zwischen Orange und Tuerkis um. Im Palast gibt es nur 5B
    private static void Sparks()
    {
        for (int k = 0; k < 16; k++)
            if (Game.Memory.Get_sprite_state(k) != 0 && Game.Memory.Get_sprite_type(k) is 0x5B or 0x5C)
                Game.Memory.Set_sprite_oam_flags(k, (byte)(Game.Memory.Get_sprite_oam_flags(k) & 0xF0 | (Game.Memory.Get_sprite_type(k) == 0x5B ? 5 : 3)));
    }

    // Der schwarze Kreis an der Tuer deckt nur Ebenen ab, die das Spiel anzeigt. Die obere (Flammen, Aussenwand) ist in diesen Raeumen nicht
    // angemeldet, Triforge zeichnet unsere Bilder darauf trotzdem: solange er auf- oder zugeht, wird sie angemeldet und mit abgedeckt
    private static void Circle()
    {
        var m = Game.Memory;
        int module = (int)m.main_module_index;
        if (module is not (0xF or 0x10) && !(module == 7 && m.submodule_index == 0xF)) return;
        if (m.hdr_dungeon_dark_with_lantern != 0) return;         // im dunklen Raum gehoert die Ebene dem Schein der Lampe
        if (Game.Launch.Has("GBA_STORY")) s_circle($"KREIS M{module:X} S{m.submodule_index:X} TM {m.TM_copy:X} TS {m.TS_copy:X} TMW {m.TMW_copy:X} W12 {m.W12SEL_copy:X}");
        m.TM_copy |= 1;
        if (m.W12SEL_copy != 0) m.TMW_copy |= 1;
    }
    private static Action<string> s_circle;

    // Triforges Licht um die Lampen (eigenes, nicht aus der ROM; sichtbar mit Triforges Lichteffekt)
    private void Lamps(Place p)
    {
        foreach (var light in _lights) light.Remove();
        _lights.Clear();
        int left = Game.Link.X & ~511, top = Game.Link.Y & ~511;
        foreach (var (x, y) in p.Read.Flames)
            if (x >= p.Part.X && x < p.Part.X + p.Part.Width && y >= p.Part.Y && y < p.Part.Y + p.Part.Height)
                _lights.Add(Game.World.Lights.InRoom(p.Id, left + x, top + y, 56, LightColor.Fire, 0.4f));
    }

    // das untere Stockwerk hinter allem, was das Spiel zeichnet
    private static void Storey(Place p)
    {
        if (p.Low == null) return;
        if (p.LowPicture == null)
        {
            var own = new uint[p.Part.Width * p.Part.Height];
            for (int y = 0; y < p.Part.Height; y++) Array.Copy(p.Low, (p.Part.Y + y) * 512 + p.Part.X, own, y * p.Part.Width, p.Part.Width);
            p.LowPicture = new ModImage(p.Part.Width, p.Part.Height, own);
        }
        Game.Graphics.DrawBackdropWorld(p.LowPicture, 0, (Game.Link.X & ~511) + p.Part.X, (Game.Link.Y & ~511) + p.Part.Y);
    }

    // Treppen, Kanten und Wasser: 0 hiesse fuer das Spiel "der Raum darunter", 1: ein zweites Stockwerk im Raum, 2: nur ein Absatz
    private static void Floors(Place p)
    {
        bool two = p.Part.Name == "BDa";
        Game.Memory.kind_of_in_room_staircase = (byte)(two ? 1 : 2);
        if (two || !Game.World.IsPlaying || Game.Memory.link_auxiliary_state != 0) return;
        if (Game.Memory.link_is_in_deep_water != 0)
        {
            if (p.Part.Room == 0xDD && Game.Memory.link_is_on_lower_level == 0) Game.Memory.link_is_on_lower_level = 1;
            return;
        }
        if (Game.Memory.link_player_handler_state != 0) return;
        if (Game.Memory.link_is_on_lower_level != 0) Game.Memory.link_is_on_lower_level = 0;
        if (Game.Memory.link_is_on_lower_level_mirror != 0) Game.Memory.link_is_on_lower_level_mirror = 0;
    }

    private void Walls(Place p)
    {
        // Kruege und Fackeln behalten, was das Spiel ihnen gibt: nur so kann Link sie heben und anzuenden
        var games = (Peace ? p.Torches : p.Pots.Select(q => (q.X, q.Y)).Concat(p.Torches)).SelectMany(q => new[] { 0, 1, 64, 65 }.Select(i => q.Y * 64 + q.X + i)).ToHashSet();
        for (int i = 0; i < 64 * 64; i++)
        {
            if (games.Contains(i)) continue;
            Game.World.Tiles.SetInRoom(p.Id, i & 63, i >> 6, (TileBehavior)p.Kinds[i]);
            Game.World.Tiles.SetInRoom(p.Id, i & 63, i >> 6, (TileBehavior)p.LowKinds[i], upper: true);
        }
    }
}
