using Triforge.Api;

namespace GbaContents;

public sealed partial class GbaContentsMod : Mod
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
    private RebuiltRooms _rooms;
    private OutdoorPlaces _outdoors;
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
    internal Breaking Breaking;
    internal LampFlame Flame;
    internal Trees Trees;
    private Finds _finds;
    private FluteCancel _cancel;
    private GbaSounds _sounds;
    private PlaceMusic _tunes;
    private SoundFixes _fixes;
    private KlangTest _klang;
    private SaveMenu _save;
    private StartPlaces _starts;
    private TextSpeed _pace;
    private FileSelect _files;
    internal GbaColors Colors;
    private readonly Dash _dash = new();
    private Digits _digits;
    private Nameplate _plate;
    private Textbox _text;
    private FloorSign _sign;
    private LampCone _cone;
    private EnemyRules _enemies;
    private Versions _versions;
    private SmallLooks _small;
    private Flashes _flashes;
    private EastSign _east;
    private DarkRooms _dark;
    private RockSpots _feet;
    private StoryBar _story;
    private MapEdge _edge;
    private Proof _proof;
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
        _sign = new FloorSign(ctx);
        _hud = new Hud(ctx, _camera);
        _outside = new Outside(ctx);
        _likeLike = ctx.RegisterSprite(new LikeLike(ctx));
        _cone = new LampCone(_camera);
        _enemies = new EnemyRules(ctx);
        _versions = new Versions(ctx);
        _small = new SmallLooks(ctx);
        _flashes = new Flashes(ctx);
        _east = new EastSign(ctx);
        _dark = new DarkRooms(ctx, _cone);
        _feet = new RockSpots();
        _story = new StoryBar(ctx);
        _edge = new MapEdge(ctx);
        if (Proof.Wanted) (_proof = new Proof(ctx, _enemies, _small, _flashes, () => Colors)).Start();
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
        _rooms = new RebuiltRooms(ctx);
        _outdoors = new OutdoorPlaces(ctx) { Shop = () => _shops?.Bees == true };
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
        Breaking = new Breaking(this, ctx, _signs);
        Flame = new LampFlame(ctx);
        Trees = new Trees(ctx);
        _finds = new Finds(ctx);
        _cancel = new FluteCancel(this, ctx);
        if (Game.Launch.Has("GBA_GEGEN")) new ItemTest(this, ctx).Start();
        _quests = new QuestBook(this, ctx, () => Keeper.Worthy());
        _sounds = new GbaSounds(ctx);
        Colors = new GbaColors(ctx, () => { if (_ready) Switch(Chosen); });
        (_tunes, _fixes, _klang) = (new PlaceMusic(ctx, () => _hud.On), new SoundFixes(ctx, () => _hud.On), new KlangTest(ctx));
        (_save, _starts, _pace) = (new SaveMenu(ctx, () => _hud.On), new StartPlaces(ctx, () => _hud.On), new TextSpeed(ctx, () => _hud.On));
        _files = new FileSelect(ctx, () => _hud.On, _pace, Colors, _sounds); _files.Start(); _sounds.Select = () => _files.Music; _sounds.Quiet = () => _files.Quiet;
        _save.Start(); _starts.Start();
        _fixes.Start();                                                              // vor den Toenen: er tauscht den Ton der Schritte, GbaSounds setzt danach den der ROM ein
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
        _own = new OwnFeats(this, ctx, _feats, _counters, Emblem);
        _rim = new MapRim(ctx);
        _outdoors.LeaptGrave += () => Deeds.Tell("tombstone");
        _rooms.SolvedBlocks += () => Deeds.Tell("block");
        Trees.Spat += () => Deeds.Tell("tree");
        Flame.EnemyBurnt += () => Deeds.Tell("lamp");
        Breaking.BushFlattened += () => Deeds.Tell("bush");
        s_circle = ctx.Log;
        for (int i = 0; i < Palace.Parts.Length; i++)
            Places.Add(new Place { Part = Palace.Parts[i], Id = Game.World.Rooms.NewId(52, i % 8 * 2, i / 8 * 2) });
        _presets = Chooses();
        _presets.Joined("PondGift");                                                 // seit 0.10.2 auch bei "Only New Content"
        ctx.AddMenu("Advance Mode", Menu);
        ctx.AddMenu(Say.Two("Quest-Buch", "Quest book"), QuestBook.Log);
        // vor der Tuer ist immer die Pyramide der Schattenwelt, auch wenn Link aus der Lichtwelt hineingesetzt wurde; ohne Mondperle ist er dort ein Hase
        Game.Sound.OverworldMusic = chosen => !_inside ? _tunes.Choose(chosen) : Game.Memory.link_item_moon_pearl != 0 ? (MusicTrack)9 : (MusicTrack)4;
        if (File.Exists(ctx.PathOf(Old)) && Choose(File.ReadAllBytes(ctx.PathOf(Old)))) File.Delete(ctx.PathOf(Old));       // liegt jetzt unter roms
        else if (GbaPack.Known(Roms) is { Count: > 0 } known) Switch(known.Find(k => k.Sha1 == Chosen).Sha1 ?? known[0].Sha1);
        // das Spiel vergisst die Waende, wenn derselbe Raum noch einmal geladen wird: bei jeder Ankunft neu
        Game.Events.World.RoomEntered.Subscribe(e => { Latch(); _feet.Enter(); /* 0.11B */ _mirror = 0; _sign.Enter(Here?.Part.Name); if (_ready) { Lumberjack.Enter(); _statues.Enter(Lumberjack.Riddle); } if (Here is { } p) { _beaten.Enter(p); Arrival.Enter(p); Ahead(); NoDungeon(); Walls(p); Lamps(p); Storeys(p); _shown = -1; Torches.Enter(p); if (!Peace) { Bosses.Enter(p); Puzzles.Enter(p); } Music(p); if (p.Part.Name == Palace.Entrance) Keeper.Arrive(); } });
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
            _sign.Frame(Here != null);
            _text.Frame(_hud.Whole && _hud.Size == Hud.Picture.Original, Here != null);       // in "Neu" ist mehr Welt zu sehen: dort bleibt das Feld so gross wie im Spiel, sonst deckt es Link zu
            Dark();
            if (_ready) { _enemies.Frame(Here != null); _small.Frame(Here != null); _flashes.Frame(); _east.Frame(); _story.Frame(); _edge.Frame(); _feet.Frame(Colors.Chosen != GbaColors.Level.Snes, Here != null); }
            _versions.Frame();
            _proof?.Frame();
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
            if (_ready) { _rooms.Frame(); _outdoors.Frame(); }
            if (_ready) { PlaceTest.Colors ??= n => Colors.Chosen = (GbaColors.Level)n; PlaceTest.Frame(e.Frame, _ctx.Log); }          // nur mit Testschalter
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
            if (_ready && _rom.Late() is { } why) _ctx.LogWarning($"Das Paket liess sich nicht ergaenzen: {why.Message}");
            if (_ready) { Lumberjack.Frame(); _hurricane.Frame(); _quests.Frame(); }
            if (_ready) { Breaking.Frame(); Flame.Frame(); Trees.Frame(); }
            _feats.Frame();
            _own.Frame();
            if (_ready) _rim.Frame();
            if (!_grown && e.Frame > 30) { _grown = true; _presets.Grow(Before, Followers); }
            Colors.Frame();
            if (Here == null && Colors.Sparks) Sparks();
            _klang.Frame(); _tunes.Frame(); _fixes.Frame(); _save.Frame(); _starts.Frame(); _pace.Frame(); _files.Frame();
            if (_ready && Colors.Stale) Switch(Chosen);                                 // der Spielstand hat eine eigene Helligkeit
            _sounds.Frame(Here != null || Ending.Runs);
            Ending.Frame();
            List();
            if (Game.Launch.Has("GBA_MENUE") && _ready && Game.World.IsPlaying && ++_shownMenu == 60)       // Testschalter: das Menue der Mod, oder gleich eine seiner Seiten
            {
                if (Game.Launch.Get("GBA_MENUE") == "erfolge")      // Triforges eigene Liste, nur fuer das Bild
                {
                    var ui = typeof(Triforge.Presentation.Ui.UiPainter).Assembly;
                    ui.GetType("Triforge.Presentation.Ui.UiScreens").GetMethod("Open", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic).Invoke(null, new[] { Activator.CreateInstance(ui.GetType("Triforge.Presentation.Ui.AchievementsScreen")) });
                }
                else Game.Ui.Screens.Open(PageNamed(Game.Launch.Get("GBA_MENUE"))());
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
        Game.Events.Game.Reset.Subscribe(e => { Links.Leave(); _save.Forget(); _starts.Forget(); });
        // ein geladener Spielstand springt mitten in einen Kampf, dessen Ablauf nur die Mod kennt: er beginnt neu
        Game.Events.Game.StateLoaded.Subscribe(e => { _title.Forget(); _dive.Forget(); _signs.Forget(); _rocks.Forget(); _ponds.Forget(); _fixes.Forget(); _save.Forget(); _starts.Forget(); /* 0.11D */ _camera.Forget(); if (_ready) Lumberjack.Forget(); Restart(); /* 0.11B */ _dark.Forget(); _feet.Enter(); });
        Game.Events.Game.StateLoaded.Subscribe(e => _outdoors.Forget());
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
    // Die Schalter von 0.10.6, und die davon, die bis dahin dem GBA HUD folgten, solange der Spieler sie nie selbst gestellt hatte
    private const string Before = "PalaceOpen PalaceEnemies PalaceHitGray PalaceSparks PalaceBossLooks PalaceBossGray PalaceBossRules PalaceCurrent Diving CutSigns SparklingRocks Maple BirdFrames FluteNinth KeepShovel DigFourWays DigFinds DigSpeed WellFloats FairyLower PondGift PyramidLikeLikes ShieldShop BeeShop QuestBook RetroSet RetroBonus TitleGold TitleSword TitleStart TitleRest TitleLabel TextCenter TextsWhole TextsNames GbaVoice GbaEffects GbaMusic GbaMusicPalace GbaColors GbaIcons GbaDungeonColors GbaHands GbaHits GanonArm GanonStaff WitchChin GbaSparks BildGba GbaHud GbaHudBreite HerzWort GbaInventory GbaBrackets GbaZahlen Nameplates FillOutside";
    private static readonly string[] Followers = { "DigSpeed", "WellFloats", "FairyLower", "GanonArm", "GanonStaff", "WitchChin", "GbaInventory" };
    private OwnFeats _own;
    private MapRim _rim;
    private bool _grown;
    private bool _ended;
    private int _waited, _shownMenu, _preset;
    private bool _watch;          // der Knopf fuer den Abspann wurde gedrueckt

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
            .Add("GraveLeap", () => _outdoors.Graves, v => _outdoors.Graves = v, true, true)
            .Add("TowerStairs", () => _outdoors.Stairs, v => _outdoors.Stairs = v, true, true)
            .Add("TreeLedges", () => _outdoors.Ledges, v => _outdoors.Ledges = v, false, true)
            .Add("LowTops", () => _outdoors.Tops, v => _outdoors.Tops = v, false, true)
            .Add("BridgeRest", () => _outdoors.Bridge, v => _outdoors.Bridge = v, false, true)
            .Add("PotionTree", () => _outdoors.Tree, v => _outdoors.Tree = v, false, true)
            .Add("VillageHen", () => _outdoors.Hen, v => _outdoors.Hen = v, false, true)
            .Add("ZoraPlace", () => _outdoors.King, v => _outdoors.King = v, false, true)
            .Add("RubyTrees", () => _outdoors.Trees, v => _outdoors.Trees = v, false, true)
            .Add("RebuiltIce", () => _rooms.Ice, v => _rooms.Ice = v, false, true)
            .Add("TowerPodium", () => _rooms.Podium, v => _rooms.Podium = v, false, true)
            .Add("TowerPots", () => _rooms.Pots, v => _rooms.Pots = v, false, true)
            .Add("SwampAlcove", () => _rooms.Alcove, v => _rooms.Alcove = v, false, true)
            .Add("TurtleCrystals", () => _rooms.Crystals, v => _rooms.Crystals = v, false, true)
            .Add("CaveEyegores", () => _rooms.Eyegores, v => _rooms.Eyegores = v, false, true)
            .Add("QuietSecret", () => _rooms.Quiet, v => _rooms.Quiet = v, false, true)
            .Add("HoulihanFix", () => _rooms.Houlihan, v => { _rooms.Houlihan = v; _texts.Again(); }, true, true)
            .Add("MusicLibrary", () => _tunes.Library, v => _tunes.Library = v, false, true)
            .Add("MusicSouth", () => _tunes.SouthOfVillage, v => _tunes.SouthOfVillage = v, false, true)
            .Add("MusicSmithy", () => _tunes.AtSmithy, v => _tunes.AtSmithy = v, false, true)
            .Add("WishMusic", () => _fixes.Wishes, v => _fixes.Wishes = v, true, true)
            .Add("PortalJingle", () => _fixes.Portals, v => _fixes.Portals = v, true, true)
            .Add("TreeItemSound", () => _fixes.Trees, v => _fixes.Trees = v, true, true)
            .Add("HoleSound", () => _fixes.Holes, v => _fixes.Holes = v, true, true)
            .Add("SwampSteps", () => _fixes.Steps, v => _fixes.Steps = v, false, true)
            .Add("FileSelect", () => _files.On, v => _files.On = v, false, true)
            .Add("SelectMusic", () => _files.Music, v => { _files.Music = v; _sounds.Again(); }, false, true)
            .Add("SaveMenu", () => _save.On, v => _save.On = v, false, true)
            .Add("StartPlaces", () => _starts.On, v => _starts.On = v, false, true)
            .Add("StartHearts", () => _starts.Hearts, v => _starts.Hearts = v, false, true)
            .Add("TextSpeed", () => _pace.All, v => _pace.All = v, false, true)
            .Add("PyramidLikeLikes", () => _prowlers.On, v => _prowlers.On = v, true, true)
            .Add("ShieldShop", () => _shops.Shields, v => _shops.Shields = v, true, true)
            .Add("BeeShop", () => _shops.Bees, v => _shops.Bees = v, true, true)
            .Add("QuestBook", () => _quests.On, v => _quests.On = v, true, true)
            .Add("RetroSet", () => _feats.On, v => _feats.On = v, true, true)
            .Add("MapRim", () => _rim.On, v => _rim.On = v, false, true)
            .Add("OwnFeats", () => _own.On, v => _own.On = v, true, true)
            .Add("RetroBonus", () => _feats.More, v => _feats.More = v, false, false)
            .Add("TitleGold", () => _title.Gold, v => _title.Gold = v, true, true)
            .Add("TitleSword", () => _title.Blade, v => _title.Blade = v, false, true)
            .Add("TitleStart", () => _title.Start, v => _title.Start = v, false, true)
            .Add("TitleRest", () => _title.Rest, v => _title.Rest = v, false, true)
            .Add("TitleLabel", () => _title.Label, v => _title.Label = v, true, true)
            .Add("FluteCancel", () => _cancel.On, v => _cancel.On = v, true, true)
            .Add("FindsMagic", () => _finds.Magic, v => _finds.Magic = v, true, true)
            .Add("BowArrows", () => _finds.Quiver, v => _finds.Quiver = v, true, true)
            .Add("SpinGrass", () => Breaking.SpinGrass, v => Breaking.SpinGrass = v, true, true)
            .Add("SpinLedges", () => _hurricane.Ledges, v => _hurricane.Ledges = v, false, true)
            .Add("HammerBreaks", () => Breaking.HammerBreaks, v => Breaking.HammerBreaks = v, true, true)
            .Add("GoldenPots", () => Breaking.GoldenPots, v => Breaking.GoldenPots = v, true, true)
            .Add("ArrowPots", () => Breaking.ArrowPots, v => Breaking.ArrowPots = v, false, true)
            .Add("PowderPots", () => Breaking.PowderPots, v => Breaking.PowderPots = v, false, true)
            .Add("BoomerangCuts", () => Breaking.BoomerangCuts, v => Breaking.BoomerangCuts = v, false, true)
            .Add("FireBurns", () => Breaking.FireBurns, v => Breaking.FireBurns = v, false, true)
            .Add("LampHurts", () => Flame.On, v => Flame.On = v, false, true)
            .Add("GbaDamage", () => Damage, v => Damage = v, false, true)
            .Add("TreesTalk", () => Trees.On, v => Trees.On = v, false, true)
            .Add("TextCenter", () => _text.Centered, v => _text.Centered = v, true, true)
            .Add("TextsWhole", () => _texts.Whole, v => _texts.Whole = v, false, true)
            .Add("TextsNames", () => _texts.Named, v => _texts.Named = v, false, true)
            .Add("GbaVoice", () => _sounds.Voice, v => _sounds.Voice = v, false, true)
            .Add("GbaEffects", () => _sounds.Effects, v => _sounds.Effects = v, false, true)
            .Add("GbaMusic", () => _sounds.Music, v => _sounds.Music = v, false, true)
            .Add("GbaMusicPalace", () => _sounds.Music && _sounds.OnlyPalace, v => _sounds.OnlyPalace = v, false, false)
            .Add("GbaColors", () => (int)Colors.Base, v => Colors.Base = (GbaColors.Level)v, (int)GbaColors.Level.Snes, (int)GbaColors.Level.Gba)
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
            .Add("GbaFloors", () => _sign.On, v => _sign.On = v, false, true)
            .Add("GermanFloorFix", () => _sign.Right, v => _sign.Right = v, true, true)
            .Add("Nameplates", () => _plate.Dungeons, v => _plate.Dungeons = v, false, true)
            .Add("FillOutside", () => _outside.On, v => _outside.On = v, false, false)
            .Add("MothulaGold", () => _enemies.Moth, v => _enemies.Moth = v, true, true)
            .Add("GanonTorches", () => _versions.GanonTorches, v => _versions.GanonTorches = v, true, true)
            .Add("BossDeathQuiet", () => _enemies.Quiet, v => _enemies.Quiet = v, false, true)
            .Add("GeldmenQuick", () => _enemies.Geldmen, v => _enemies.Geldmen = v, false, true)
            .Add("GoriyasWalk", () => _enemies.Goriyas, v => _enemies.Goriyas = v, false, true)
            .Add("StalfosRising", () => _enemies.Rising, v => _enemies.Rising = v, false, true)
            .Add("CrowsBold", () => _enemies.Crows, v => _enemies.Crows = v, false, true)
            .Add("EtherFlash", () => _flashes.EtherFlash, v => _flashes.EtherFlash = v, false, false)
            .Add("DarkLightning", () => _flashes.Storm, v => _flashes.Storm = v, true, true)
            .Add("TowerSeal", () => _small.Seal, v => _small.Seal = v, true, true)
            .Add("OctorokStones", () => _small.Stones, v => _small.Stones = v, false, true)
            .Add("EastSign", () => (int)_east.Chosen, v => _east.Chosen = (EastSign.Kind)v, (int)EastSign.Kind.Own, (int)EastSign.Kind.Gba)
            .Add("BombBlink", () => _small.Blink, v => _small.Blink = v, false, true)
            .Add("BombShadow", () => _versions.BombShadow, v => _versions.BombShadow = v, false, true)
            .Add("BigBombGrows", () => _small.Grows, v => _small.Grows = v, false, true)
            .Add("WallDustGone", () => _small.NoDust, v => _small.NoDust = v, false, true)
            .Add("DarkRoomCone", () => _dark.On, v => _dark.On = v, false, true)
            .Add("ConeStays", () => _dark.Stays, v => _dark.Stays = v, false, true)
            .Add("KodongoFire", () => _dark.FireHides, v => _dark.FireHides = v, false, true)
            .Add("MapEdge", () => _edge.On, v => _edge.On = v, true, true)
            .Add("IntroSpears", () => _versions.Spears, v => _versions.Spears = v, false, true)
            .Add("StoryBar", () => _story.On, v => _story.On = v, false, true)
            ;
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
        GbaPack.Missing = what => _ctx.Log($"PAKET fehlt {what}");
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
                _title.Read(rom);
                rom.Save();
                _ctx.Settings.Set("GbaRom", rom.Sha1);
                _status = () => Say.Two("ROM erkannt ({0}). Den Palast gibt es nur im Standardspiel, nicht in {1}.", "ROM recognized ({0}). The palace only exists in the standard game, not in {1}.", Say.Region(rom.Region), Game.Edition.Name);
                _ctx.Log(Status);
                return true;
            }
            Colors.Set(rom);
            rom.Wounds(0);                                // vor Save() lesen, sonst oeffnet jeder Start die ganze ROM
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
            _rim.Set(rom);
            _camera.Set(rom);
            _cone.Set(rom.LampCones());
            _sign.Set(rom.FloorLetters(), rom.Region);
            _lit = LampCone.ByGame;
            Lap("Vier Links");
            foreach (var p in Places) Build(p, rom);
            if (Game.Launch.Has("GBA_TEST")) foreach (var w in Palace.Ways) foreach (var d in new[] { w.A, w.B }) _ctx.Log($"ANKUNFT {d.Part} {d.Side} {d.X},{d.Y}: {Inside(d)}");
            Lap("Raeume bauen");
            if (!Peace) Bosses.Prepare();
            Keeper.Set(Of(Palace.Entrance).Id, rom);
            _digits.Set(rom);
            _title.Set(rom);
            _title.Read(rom);
            _texts.Set(rom);
            _save.Set(rom); _starts.Set(rom); _files.Set(rom);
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
            _enemies.Set(rom);
            _east.Set(rom);
            _feet.Set(rom);
            _rooms.Set(rom);
            _outdoors.Set(rom);
            Lumberjack.Set(rom);
            _statues.Set(rom);
            _sounds.Set(rom);
            Bosses.Set(rom, GbaContentsMod.Language);
            Ending.Set(rom, GbaContentsMod.Language);
            _ready = true;
            _feats.Set(); _own.Set();
            _plate.Set(rom, GbaContentsMod.Language);
            // was erst im Spiel gebraucht wird, gleich mit ins Paket: sonst oeffnet jeder Start dafuer die ganze ROM
            rom.Select(Language);
            for (int n = 390; n <= 396; n++) rom.Asked(n, Language);
            Lap("Rest");
            rom.Save();
            _ctx.Settings.Set("GbaRom", rom.Sha1);
            _status = () => Say.Two("ROM erkannt ({0}). Der Palast ist bereit.", "ROM recognized ({0}). The palace is ready.", Say.Region(rom.Region));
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
        bool own = Here is { } here && IsDark(here) && m.dung_want_lights_out == 0;
        if (_ready && _dark.Frame(own)) return;                            // die dunklen Raeume des uebrigen Spiels
        _cone.Frame(own, Torches.Light);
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
    // Anfang: mit dem Schalter "GbaDamage" gelten die Werte der ROM (17F18C) auch draussen, fuer alle Figuren. Ausgenommen Mothula (88): sie hat ihren eigenen Schalter
    private const int Mothula = 0x88, AllTypes = 0xD8;
    private (bool Palace, bool All) _wounds;
    private readonly HashSet<int> _wounded = new();
    internal bool Damage { get => _ctx.Settings.Get("GbaDamage", false); set => _ctx.Settings.Set("GbaDamage", value); }
    private void Wounds(bool here)
    {
        var want = (here, Damage && !Abroad.Now);
        if (want == _wounds || _rom == null) return;
        // das Spiel fuellt seine Schadenstabelle erst in der Dateiauswahl; vorher gibt es nichts zu vergleichen
        if (!Enumerable.Range(0, AllTypes * 16).Any(i => Game.Memory.Get_enemy_damage_data(i) != 0)) return;
        _wounds = want;
        var types = new HashSet<int>();
        if (here) types.UnionWith(Places.SelectMany(p => _rom.Figures(p.Part.Room)).Where(f => !f.IsTrap && f.Type < AllTypes).Select(f => (int)f.Type));
        if (want.Item2) types.UnionWith(Enumerable.Range(0, AllTypes).Where(t => t != Mothula));
        foreach (int type in _wounded.Except(types).ToArray()) { _wounded.Remove(type); Game.Sprites[(SpriteId)type].WeaponRows = null; if (Logs) _ctx.Log($"WUNDEN {type:X2} wie im Spiel"); }
        foreach (int type in types.Except(_wounded).ToArray())
        {
            var rows = _rom.Wounds(type);
            if (rows == null) return;
            var own = Enumerable.Range(0, 16).Select(i => Game.Memory.Get_enemy_damage_data(type * 16 + i) & 15).ToArray();
            if (rows.Select(r => (int)r).SequenceEqual(own)) continue;
            _wounded.Add(type);
            Game.Sprites[(SpriteId)type].WeaponRows = rows.Select((r, i) => r == own[i] ? -1 : r).ToArray();
            if (Logs) _ctx.Log($"WUNDEN {type:X2} {string.Join(" ", rows.Select((r, i) => r == own[i] ? "-" : $"{i}:{own[i]}>{r}"))}");
        }
    }
    private static readonly bool Logs = Game.Launch.Has("GBA_TEST") || Game.Launch.Has("GBA_GEGEN");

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
