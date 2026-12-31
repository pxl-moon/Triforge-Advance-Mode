using System.Reflection;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Der Abspann der Schattenwelt, den es nur auf dem GBA gibt: nach dem Sieg ueber die vier Links neun Orte der Schattenwelt, neun Bosse und zuletzt die
/// Liste "Spielstatus". Aufbau, Zeiten, Figuren, Ueberschriften und Liste stehen in der ROM des Spielers (<see cref="GbaRom.EndScenes"/>), die Ablaeufe
/// ab B8DC8 (Europa) sind hier nachgebaut. Orte, Raeume, Figuren und das Dreieck am Ende macht das Spiel mit denselben Routinen wie im Abspann der Lichtwelt:
/// dort haengt sich die Mod an die ersten beiden Schritte und an die der Liste. Fehlt nach einem Update eine davon, gibt es diesen Abspann nicht (Ready).
/// </summary>
internal sealed class Ending
{
    private const int Credits = 0x1A, ListAt = 32, Outside = 9;
    private const string Key = "Abspann";                      // in der Spieldatei: welche Szene gerade laeuft, plus 1
    private const int TextRow = 124;                           // die Ueberschrift im Bild des GBA (240 x 160)
    private const int ListTop = 256 + 32;                      // das GBA zeigt 32 Reihen weniger ueber dem Bild als das SNES

    // ---------------------------------------------------------------- was vom Spiel gebraucht wird

    private static readonly Assembly s_game = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Triforge.Game");
    private static bool s_missing;
    private static Type In(string type) => s_game?.GetType("Triforge.ZeldaGame." + type);

    private static T Take<T>(string type, string name) where T : Delegate
    {
        var from = typeof(T).GetMethod("Invoke").GetParameters().Select(p => p.ParameterType).ToArray();
        var found = In(type)?.GetMethod(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, from);
        if (found != null && Delegate.CreateDelegate(typeof(T), found, false) is T made) return made;
        s_missing = true;
        return null;
    }

    private static T Field<T>(string type, string name) where T : class
    {
        var found = In(type)?.GetField(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null) as T;
        s_missing |= found == null;
        return found;
    }

    private static readonly Action[] s_steps = Field<Action[]>("Ending", "kEndSequence_Funcs");
    private static readonly ushort[] s_from = Field<ushort[]>("Ending", "kEnding_Tab1");
    private static readonly byte[] s_sheets = Field<byte[]>("Ending", "kEnding_SpritePack"), s_colors = Field<byte[]>("Ending", "kEnding_SpritePal");
    private static readonly sbyte[] s_layers = Field<sbyte[]>("Dungeon", "kSpiralTab1");
    private static readonly Action s_owGraphics = Take<Action>("Ending", "Credits_LoadScene_Overworld_PrepGFX"), s_owOverlay = Take<Action>("Ending", "Credits_LoadScene_Overworld_Overlay"),
        s_owMap = Take<Action>("Ending", "Credits_LoadScene_Overworld_LoadMap"), s_room = Take<Action>("Ending", "Credits_LoadScene_Dungeon"), s_kinds = Take<Action>("Dungeon", "Dungeon_LoadCustomTileAttr"), s_walls = Take<Action>("Dungeon", "Dungeon_LoadAttributeTable"),
        s_scroll = Take<Action>("Ending", "Credits_OperateScrollingAndTileMap"), s_triangles = Take<Action>("Ending", "Credits_AnimateTheTriangles"),
        s_background = Take<Action>("Ending", "Credits_FadeOutFixedCol"), s_garnishUp = Take<Action>("Sprite", "Garnish_ExecuteUpperSlots"),
        s_garnishLow = Take<Action>("Sprite", "Garnish_ExecuteLowerSlots"), s_layer = Take<Action>("Dungeon", "Dungeon_HandleLayerEffect"), s_companion = Take<Action>("LoadGfx", "LoadFollowerGraphics"), s_later = Take<Action>("LoadGfx", "Graphics_LoadChrHalfSlot"),
        s_agahnim = Take<Action>("LoadGfx", "Palette_LoadAgahnim");
    private static readonly Action<int> s_clear = Take<Action<int>>("Sprite", "SpritePrep_ResetProperties"), s_values = Take<Action<int>>("Sprite", "SpritePrep_LoadProperties"),
        s_prepare = Take<Action<int>>("SpritePrep", "DispatchPrep"), s_place = Take<Action<int>>("Sprite", "Sprite_Get16BitCoords"), s_active = Take<Action<int>>("Sprite", "SpriteActive_Main"),
        s_dying = Take<Action<int>>("Sprite", "SpriteModule_Die"), s_drowning = Take<Action<int>>("Sprite", "SpriteModule_Drown"), s_exploding = Take<Action<int>>("Sprite", "SpriteModule_Explode"),
        s_kill = Take<Action<int>>("Sprite", "Sprite_MiniMoldorm_Recoil"), s_floor = Take<Action<int>>("Overlord", "Overlord07_MovingFloor");
    private static readonly Action<int, byte> s_burst = Take<Action<int, byte>>("Misc", "SpriteSfx_QueueSfx3WithPan");
    private static readonly Func<byte, byte> s_pictures = Take<Func<byte, byte>>("Sprite", "Oam_AllocateFromRegionA");
    private static readonly Func<int, bool> s_monkey = Take<Func<int, bool>>("SpriteMain", "Kiki_Draw");
    private static readonly Action<ushort, ushort> s_blind = Take<Action<ushort, ushort>>("Tagalong", "Blind_SpawnFromMaiden");
    private static readonly Action<int, byte> s_port = Take<Action<int, byte>>("ZeldaRtl", "PpuWrite");
    private static readonly Action<ushort, ushort, byte> s_sweat = Take<Action<ushort, ushort, byte>>("Sprite", "Sprite_DrawDistress_custom");
    private static readonly Action<int, int, int> s_target = Take<Action<int, int, int>>("SpriteTrails", "SetTarget");

    // ----------------------------------------------------------------

    private readonly GbaContentsMod _mod;
    private readonly ModContext _ctx;
    private readonly Counters _counters;
    private readonly Dictionary<int, int> _doors = new();      // Raum -> Eingang, ueber den ihn das Spiel laedt
    private List<GbaRom.EndScene> _scenes;
    private ModImage _titles, _list, _digits;
    private int[] _rows;
    private int _high;
    private Action[] _kept;                                    // die Schritte des Spiels, solange der Abspann laeuft
    private int _scene, _time, _light, _scrolled, _seenX, _seenY, _only = -1, _storm;
    private bool _listing;

    public Ending(GbaContentsMod mod, ModContext ctx, Counters counters)
    {
        (_mod, _ctx, _counters) = (mod, ctx, counters);
        Game.Events.Game.Reset.Subscribe(e => Stop());
        Game.Events.Game.StateLoaded.Subscribe(e =>
        {
            // ein Zwischenstand aus dem Abspann: seine Szene beginnt neu, ihren Ablauf kennt nur die Mod
            int scene = Game.Memory.main_module_index == Credits ? _ctx.FileData.Get(Key, 0) - 1 : -1;
            Stop();
            if (scene >= 0) Start(scene);
        });
    }

    public bool Runs => _kept != null;
    private bool Ready => !s_missing && _scenes != null;

    public void Set(GbaPack rom, string language)
    {
        _scenes = rom.EndScenes();
        (_titles, _digits) = (rom.EndTitles(language), rom.EndDigits(language));
        (_list, _rows, _high) = rom.EndList(language);
        if (s_missing) _ctx.LogWarning("Der Abspann der Schattenwelt passt nicht zu dieser Fassung von Triforge.");
    }

    /// <summary>Beginnen. scene: erst ab dieser Szene (18: die Liste), only: nur diese, dann von vorn (zum Pruefen). Falsch: geht hier nicht.</summary>
    public bool Start(int scene = 0, bool only = false)
    {
        if (!Ready || Runs) return false;
        foreach (var s in _scenes.Where(s => !s.Outdoors && !_doors.ContainsKey(s.Room)))
            _doors[s.Room] = (int)Game.World.Entrances.AddLike((EntranceId)s.Like, (RoomId)s.Room, DungeonId.None);
        _kept = s_steps.ToArray();
        (s_steps[0], s_steps[1]) = (() => Safely(Load), () => Safely(Play));
        (s_steps[ListAt], s_steps[ListAt + 1], s_steps[ListAt + 2]) = (() => Safely(Begin), () => Safely(Brighten), () => Safely(Roll));
        _scene = Math.Min(scene, _scenes.Count);
        _only = only ? _scene : -1;
        _listing = _scene == _scenes.Count;
        Note(_scene + 1);
        var m = Game.Memory;
        m.INIDISP_copy = 0x80;
        m.savegame_is_darkworld = 0x40;
        m.link_is_on_lower_level = 0;
        m.link_x_vel = m.link_y_vel = 0;
        m.submodule_index = (byte)(_listing ? ListAt : 0);
        m.subsubmodule_index = 0;
        m.main_module_index = Credits;
        Game.Graphics.Grade.Fade = 1;
        _ctx.Log($"ABSPANN beginnt bei {_scene}");
        return true;
    }

    private void Note(int scene) => _ctx.FileData.Set(Key, scene);

    private void Stop()
    {
        if (_kept == null) return;
        Note(0);
        Array.Copy(_kept, s_steps, _kept.Length);
        _kept = null;
        _listing = false;
        _ctx.Log("ABSPANN vorbei");
    }

    // Ein Fehler hier darf das Spiel nicht anhalten: dann weiter mit der naechsten Szene
    private void Safely(Action step)
    {
        try { step(); }
        catch (Exception e)
        {
            _ctx.LogError($"Abspann, Szene {_scene}", e);
            if (_listing) Game.Memory.submodule_index = ListAt + 3; else Next();
        }
    }

    // ---------------------------------------------------------------- eine Szene laden

    /// <summary>Ein Raum der neuen Szenen: Auf dem GBA haben die Figuren dort die Farben der Schattenwelt.</summary>
    public static bool DarkRoom { get; private set; }

    private void Load()
    {
        var m = Game.Memory;
        var s = _scenes[_scene];
        DarkRoom = !s.Outdoors;
        _mod.Colors.Frame();                                    // die Farbtafeln stehen, bevor der Raum sie laedt
        if (!s.Outdoors)
        {
            // der Lichtschacht bei Blind: das Loch im Raum darueber ist gesprengt
            ushort hole = m.Get_save_dung_info(0x65), beaten = m.Get_save_dung_info(s.Room);
            m.Set_save_dung_info(0x65, (ushort)(hole | 0x100));
            // Der Panzer von Trinexx und das Eis um Kholdstare gehoeren zum Raum, und das Spiel laesst sie weg, sobald der Boss im Spielstand besiegt ist. Wer hier ankommt, hat alle besiegt
            m.Set_save_dung_info(s.Room, (ushort)(beaten & ~0x800));
            try { Room(s); }
            finally { m.Set_save_dung_info(0x65, hole); m.Set_save_dung_info(s.Room, beaten); }
        }
        else
        {
            // draussen ist alles geschafft, wie bei jedem, der so weit kommt: Eingaenge offen, kein Regen
            byte done = m.Get_save_ow_event_info(s.Area);
            m.Set_save_ow_event_info(s.Area, (byte)(s.Area == 0x7B ? done & 0xDF : done | 0x20));      // beim Sumpfpalast hiesse der Merker: Wasser abgelassen. Die ROM loescht ihn dort immer wieder (746F0)
            try
            {
                switch (m.subsubmodule_index)
                {
                    case 0: Land(s); return;
                    case 1: s_owOverlay(); return;
                    default: s_owMap(); break;
                }
            }
            finally { m.Set_save_ow_event_info(s.Area, done); }
        }
        for (int k = 0; k < 16; k++)
        {
            s_clear(k);
            (m.sprite_type[k], m.sprite_state[k], m.sprite_flags5[k], m.sprite_defl_bits[k]) = (0, 0, 0, 0);
        }
        for (int k = 0; k < 30; k++) m.garnish_type[k] = 0;
        for (int k = 0; k < 10; k++) m.ancilla_type[k] = 0;
        for (int k = 0; k < 8; k++) m.overlord_type[k] = 0;
        ushort kept = m.dung_savegame_state_bits;
        m.dung_savegame_state_bits = 0;                        // sonst gelten die Bosse als schon besiegt
        Figures(s);
        m.dung_savegame_state_bits = kept;
        m.TM_copy &= 0xFB;          // ohne die Schriftebene: ihre leere Kachel ist in der deutschen Schrift ein I und schien durch den Boden des Skelettwalds
        (_seenX, _seenY) = (s.ScrollX, s.ScrollY);
        _time = _light = _storm = 0;
        m.INIDISP_copy = 0;
        (m.submodule_index, m.subsubmodule_index) = (1, 0);
        if (_scene == 0 && _only < 0 || _only == _scene) _mod.Play(Tones.Ending);
        if (Game.Launch.Has("GBA_ABSPANN")) _ctx.Log($"ABSPANN Szene {_scene}: {(s.Outdoors ? "Gebiet" : "Raum")} {(s.Outdoors ? s.Area : s.Room):X}, {s.Figures.Length} Figuren");
    }

    // Draussen: das Spiel stellt sich vor den Ausgang eines Raums. Fuer die Dauer des Ladens fuehrt der des ersten Bilds der Lichtwelt an den Ort der Szene
    private static void Land(GbaRom.EndScene s)
    {
        var exit = Game.World.Exits.Find((RoomId)0x1000);
        var (from, sheets, colors) = (s_from[0], s_sheets[0], s_colors[0]);
        (s_from[0], s_sheets[0], s_colors[0]) = (0x1000, (byte)s.Sheets, (byte)s.Colors);
        var (x, y) = s.View(s.ScrollX, s.ScrollY);
        exit.Set(new[] { s.Area, s.Map, y, x, s.LinkY, s.LinkX, s.CameraY, s.CameraX, (sbyte)s.Turn1, (sbyte)s.Turn3, 0, 0 });
        try { s_owGraphics(); }
        finally
        {
            exit.Reset();
            (s_from[0], s_sheets[0], s_colors[0]) = (from, sheets, colors);
        }
    }

    private void Room(GbaRom.EndScene s)
    {
        var m = Game.Memory;
        var (from, sheets, colors) = (s_from[0], s_sheets[0], s_colors[0]);
        (s_from[0], s_sheets[0], s_colors[0]) = ((ushort)_doors[s.Room], (byte)s.Sheets, (byte)s.Colors);
        try { s_room(); s_kinds(); s_walls(); }      // samt den Bodenarten (93444) und Waenden, an denen Figuren abbiegen: sonst rollt sich Trinexx' Wurm im Abspann ein
        finally { (s_from[0], s_sheets[0], s_colors[0]) = (from, sheets, colors); }
        m.BG2HOFS_copy2 = m.BG1HOFS_copy2 = m.BG2HOFS_copy = m.BG1HOFS_copy = (ushort)s.View(s.ScrollX, s.ScrollY).X;
        m.BG2VOFS_copy2 = m.BG1VOFS_copy2 = m.BG2VOFS_copy = m.BG1VOFS_copy = (ushort)s.View(s.ScrollX, s.ScrollY).Y;
        (m.link_x_coord, m.link_y_coord) = ((ushort)s.LinkX, (ushort)s.LinkY);
        (m.dung_floor_x_offs, m.dung_floor_y_offs) = (0, 0);
        (m.byte_7E0FB0, m.byte_7E0FB1) = ((byte)((s.Room & 15) * 2), (byte)(s.Room >> 3 & 0xFE));     // wo neue Figuren entstehen: Mothulas Stachelbloecke kamen sonst im zuletzt besuchten Raum heraus
        // die Ebenen wie beim Betreten des Raums (Module_PreDungeon)
        int mix = m.dung_hdr_bg2_properties, layer = s_layers[mix & 7];
        m.CGWSEL_copy = 2;
        m.CGADSUB_copy = (byte)(mix == 7 ? 0x32 : mix == 4 ? 0x62 : 0x20);
        m.TM_copy = (byte)(layer < 0 ? 0x17 : 0x16);
        m.TS_copy = (byte)(mix == 2 ? 3 : layer < 0 ? 0 : layer);
        (m.COLDATA_copy0, m.COLDATA_copy1, m.COLDATA_copy2) = (0x20, 0x40, 0x80);
        if (s.Room != 0x0D) return;
        s_agahnim();                                            // Agahnim ist gruen (B91BE), seine Abbilder sind durchsichtig: im Spiel stellt das der Gang durch die Tuer ein
        (m.CGADSUB_copy, m.TS_copy) = (0x70, 2);
        // Agahnims Spur hat Links Farben und deckt. Hier waere deren Reihe durchsichtig: die erste ist frei und deckt, Act zeichnet damit
        for (int i = 0; i < 16; i++) (m.main_palette_buffer[0x80 + i], m.aux_palette_buffer[0x80 + i]) = (m.main_palette_buffer[0xF0 + i], m.aux_palette_buffer[0xF0 + i]);
    }

    // Wer auftritt (BC424 bis BE8D4). Die Plaetze stehen in der ROM, die Vorbereitung ist die jeder Figur des Spiels
    private void Figures(GbaRom.EndScene s)
    {
        var m = Game.Memory;
        void Type(int k, int type) { m.sprite_type[k] = (byte)type; s_values(k); }
        void Calm(int k) => m.sprite_defl_bits[k] |= 0x80;
        void Places() { for (int k = 0; k < s.Figures.Length; k++) Put(k, s.Figures[k].X, s.Figures[k].Y); }
        void Ready() { for (int k = 0; k < 16; k++) if (m.sprite_type[k] != 0) m.sprite_state[k] = 9; }
        // die Bilder eines Begleiters. Entpackt werden sie dort, wo die fertige Karte noch auf das Bild wartet: sie kommt danach zurueck
        void Sheet(int who)
        {
            var map = Enumerable.Range(0x14000, 0xC00).Select(i => m.Byte(i)).ToArray();
            byte old = m.follower_indicator;
            m.follower_indicator = (byte)who;
            s_companion();
            m.follower_indicator = old;
            (m.dma_var6, m.dma_var7) = (0, (ushort)(who == 0xD ? 0xC0 : 0));     // die grosse Bombe besteht nur aus dem unteren Teil
            for (int i = 0; i < map.Length; i++) m.SetByte(0x14000 + i, map[i]);
        }
        switch (_scene)
        {
            case 0:         // Palast der Dunkelheit: die Kikis
                for (int k = 9; k >= 0; k--) { Type(k, 0x22); m.sprite_delay_main[k] = (byte)(k * 4); m.sprite_subtype2[k] = (byte)k; }
                Type(10, 0xB6);
                Sheet(0xA);
                m.sprite_subtype2[10] = 4;
                Places();
                break;
            case 1:         // Sumpfpalast
                for (int k = 9; k >= 0; k--) { Type(k, k > 7 ? 0x12 : 0xA8); if (k <= 7) s_prepare(k); Calm(k); }
                Places();
                break;
            case 2:         // Skelettwald
                for (int k = 4; k >= 0; k--) { Type(k, k == 4 ? 0x12 : 0xAA); Calm(k); }
                Places();
                m.sprite_head_dir[4] = 3;
                break;
            case 3:         // Drachenstatue
                for (int k = 3; k >= 0; k--) { Type(k, k > 1 ? 0x19 : 0xC4); Calm(k); if (k < 2) m.sprite_delay_main[k] = 0x60; }
                Places();
                s_prepare(2); s_prepare(3);
                break;
            case 4:         // Eispalast
                for (int k = 7; k >= 0; k--) { Type(k, k > 4 ? 0x55 : 0x08); Calm(k); }
                Places();
                for (int k = 7; k >= 0; k--) { s_prepare(k); if (k < 5) (m.sprite_D[k], m.sprite_delay_main[k]) = ((byte)(k & 1 | 2), 0x3F); }
                Ready();
                break;
            case 5:         // Wuestensee
                for (int k = 4; k >= 0; k--) Type(k, 0xCF);
                Places();
                for (int k = 4; k >= 0; k--) { s_prepare(k); m.sprite_delay_main[k] = (byte)(0xFA - 0x32 * (4 - k)); }
                break;
            case 6:         // Schildkroetenfelsen
                for (int k = 5; k >= 0; k--) { Type(k, k == 0 ? 0x41 : 0xD0); Calm(k); }
                Places();
                s_prepare(1);
                break;
            case 7:         // Ganons Turm
                Type(1, 0xB9); Type(0, 0xB9);
                Places();
                (m.sprite_subtype2[1], m.sprite_head_dir[1]) = (2, 0);
                break;
            case 8:         // Pyramide
                for (int k = 4; k >= 0; k--)
                {
                    Type(k, 0x11); Calm(k);
                    if (k is 1 or 2 or 4) (m.sprite_ai_state[k], m.sprite_delay_main[k]) = (1, 0x40);
                    m.sprite_D[k] = (byte)s.Ways[k];
                }
                Places();
                Sheet(0xD);
                break;
            case 9:         // Helmasaur-Koenig
                Type(0, 0x92); Places(); s_prepare(0);
                m.sprite_delay_aux2[0] = 0x7F;
                break;
            case 10:        // Arrghus
                Type(0, 0x8C);
                for (int k = 13; k > 0; k--) Type(k, 0x8D);
                Places();
                s_prepare(0);
                for (int k = 13; k > 0; k--) s_prepare(k);
                Ready();
                m.overlord_x_lo[3] = 3;
                break;
            case 11:        // Mothula
                Type(0, 0x88); Places(); s_prepare(0);
                break;
            case 12:        // Blind
                s_blind((ushort)0x1978, (ushort)0x1568);
                m.sprite_delay_aux2[0] = 0x50;
                Sheet(6);
                break;
            case 13:        // Kholdstare
                Type(0, 0xA3); Type(1, 0xA4); Type(2, 0xA2); Places();
                s_prepare(0); s_prepare(2);
                break;
            case 14:        // Vitreous
                Type(0, 0xBD); Places(); s_prepare(0);
                (m.sprite_state[0], m.sprite_A[0]) = (9, 0x30);
                break;
            case 15:        // Trinexx
                Type(2, 0xCD); Type(1, 0xCC); Type(0, 0xCB); Places(); Ready();
                for (int k = 0; k < 3; k++) s_prepare(k);
                m.sprite_delay_main[1] = m.sprite_delay_main[2] = 2;
                break;
            case 16:        // Agahnim
                Type(0, 0x7A); Places();
                InDarkWorld(() => s_prepare(0));
                (m.sprite_ai_state[0], m.sprite_delay_main[0]) = (6, 0x20);
                break;
            case 17:        // Ganon
                Type(0, 0xD6); Places();
                byte music = m.music_control;
                s_prepare(0);
                m.music_control = music;
                m.byte_7E04C5 = 1;
                (m.sprite_delay_main[0], m.sprite_ai_state[0]) = (0xFF, 7);
                break;
        }
    }

    private static void InDarkWorld(Action what)
    {
        byte old = Game.Memory.is_in_dark_world;
        Game.Memory.is_in_dark_world = 1;
        what();
        Game.Memory.is_in_dark_world = old;
    }

    // ---------------------------------------------------------------- eine Szene spielen (B92A4 draussen, B946C drinnen)

    private void Play()
    {
        var m = Game.Memory;
        var s = _scenes[_scene];
        for (int k = 0; k < 16; k++) if (m.sprite_delay_main[k] != 0) m.sprite_delay_main[k]--;
        bool moves = _time > 0x3F && (_time & 1) == 0;
        if (moves && _seenX != s.ToX) _seenX += s.StepX;       // der Weg in der ROM
        if (moves && _seenY != s.ToY) _seenY += s.StepY;
        var view = s.View(_seenX, _seenY);
        int right = view.X - m.BG2HOFS_copy2, down = view.Y - m.BG2VOFS_copy2;
        if (s.Outdoors)
        {
            (m.link_x_vel, m.link_y_vel) = ((byte)right, (byte)down);
            s_scroll();
            (m.link_x_vel, m.link_y_vel) = (0, 0);
        }
        else
        {
            (m.BG2HOFS_copy2, m.BG2VOFS_copy2) = ((ushort)(m.BG2HOFS_copy2 + right), (ushort)(m.BG2VOFS_copy2 + down));
            if (s.Room is 0xA4 or 0x29) { s_layer(); (m.BG1HOFS_copy2, m.BG1VOFS_copy2) = ((ushort)(m.BG2HOFS_copy2 + m.dung_floor_x_offs), (ushort)(m.BG2VOFS_copy2 + m.dung_floor_y_offs)); }     // Mothulas Boden zieht, Trinexx' Panzer rueckt mit und verschwindet, wenn er geplatzt ist (B9500)
        }
        s_later();                                              // die Bilder der grossen Explosionen (130CB8)
        ushort x = m.link_x_coord, y = m.link_y_coord;
        Act(s);
        (m.link_x_coord, m.link_y_coord) = (x, y);
        m.link_give_damage = 0;
        if (_scene == 3) m.link_auxiliary_state = 0;            // die Diebe prallen immer wieder ab (BCBD8), sonst gaelte Link nach dem ersten Stoss als getroffen
        if (s.Room == 0x1804 && (m.frame_counter & 7) == 0) (m.BG1HOFS_copy2, m.BG1VOFS_copy2) = ((ushort)(m.BG1HOFS_copy2 - 1), (ushort)(m.BG1VOFS_copy2 + 1));     // der Nebel zieht
        // die ersten 32 Bilder wird es hell, am Ende in vier mal acht Bildern dunkel
        if (_time >= s.Time) { if ((_time & 3) == 0 && --_light <= 0) { Shine(0); Next(); return; } }
        else if (_time < 0x20 && (_time & 3) == 0) _light++;
        Shine(_light);
        if (_time % 100 == 60) SelfTest.Shot($"szene{_scene:00}_{_time}");      // nur mit --GBA_BILDER
        if (_time % 200 == 100 && Game.Launch.Has("GBA_ABSPANN"))
            _ctx.Log($"ABSPANN {_scene}.{_time} Bild {m.BG2HOFS_copy2:X},{m.BG2VOFS_copy2:X} Figuren " + string.Join(" ", Enumerable.Range(0, 16).Where(k => m.sprite_type[k] != 0).Select(k => $"{k}:{m.sprite_type[k]:X2}/{m.sprite_state[k]:X}@{X(k):X},{Y(k):X},{m.sprite_ai_state[k]}"))
                + " Bilder " + string.Join(" ", Enumerable.Range(0, 128).Select(i => 0x800 + i * 4).Where(a => m.Byte(a + 1) != 0xF0).Take(12).Select(a => $"{m.Byte(a):X2},{m.Byte(a + 1):X2}:{m.Byte(a + 2):X2}/{m.Byte(a + 3):X2}")) + $" TM {m.TM_copy:X} Blatt {m.sprite_graphics_index:X}");
        if (Game.Launch.Has("GBA_DICHT") && _time % 6 == 0)
            _ctx.Log($"DICHT {_scene}.{_time} " + string.Join(" ", Enumerable.Range(0, 4).Where(k => m.sprite_type[k] != 0).Select(k => $"{k}:{m.sprite_type[k]:X2}@{X(k):X},{Y(k):X} a{m.sprite_ai_state[k]:X} D{m.sprite_D[k]} F{m.sprite_F[k]:X} v{(sbyte)m.sprite_x_vel[k]},{(sbyte)m.sprite_y_vel[k]} r{(sbyte)m.sprite_x_recoil[k]},{(sbyte)m.sprite_y_recoil[k]} w{m.sprite_wallcoll[k]:X} d{m.sprite_delay_main[k]:X}")) + $" Zimmer {m.dungeon_room_index:X},{m.dungeon_room_index2:X} Ecke {m.byte_7E0FB0:X},{m.byte_7E0FB1:X} Kopf {m.sprite_head_dir[0]:X} Bloecke {string.Join("/", Enumerable.Range(0, 16).Where(k => m.sprite_type[k] == 0x8A).Select(k => $"{X(k):X},{Y(k):X}"))}" + $" Netz {m.overworld_offset_base_x:X},{m.overworld_offset_base_y:X}/{m.overworld_offset_mask_x:X},{m.overworld_offset_mask_y:X}");
        _time++;
        Shift();
    }

    // Die Blitze des Boesen Blicks: statt weiss zu flackern wird der Raum 15 Stufen dunkler und wieder hell (CB1B8, 48 Bilder)
    private void Storm()
    {
        var m = Game.Memory;
        if (m.intro_times_pal_flash != 0) (_storm, m.intro_times_pal_flash) = (48, 0);
        if (_storm == 0) return;
        _storm--;
        int less = _storm == 0 ? 0 : _storm < 12 ? _storm * 16 / 12 : _storm <= 36 ? 15 : (48 - _storm) * 16 / 12;
        for (int i = 0x20; i < 0x80; i++)
        {
            int c = m.aux_palette_buffer[i];
            m.main_palette_buffer[i] = (ushort)(Math.Max((c & 31) - less, 0) | Math.Max((c >> 5 & 31) - less, 0) << 5 | Math.Max((c >> 10 & 31) - less, 0) << 10);
        }
        m.main_palette_buffer[0] = m.aux_palette_buffer[0] == 0 ? (ushort)0 : m.main_palette_buffer[0x40];
        m.flag_update_cgram_in_nmi++;
    }

    private static void Shine(int step) => Game.Memory.INIDISP_copy = (byte)(step * 15 / 8);

    private static void Shift()
    {
        var m = Game.Memory;
        (m.BG2HOFS_copy, m.BG2VOFS_copy, m.BG1HOFS_copy, m.BG1VOFS_copy) = (m.BG2HOFS_copy2, m.BG2VOFS_copy2, m.BG1HOFS_copy2, m.BG1VOFS_copy2);
    }

    private void Next()
    {
        if (_only < 0) _scene++; else _ctx.Log("TEST ABSPANN FERTIG");
        _listing = _scene >= _scenes.Count;
        if (_listing) DarkRoom = false;
        Note(_scene + 1);
        Game.Memory.submodule_index = (byte)(_listing ? ListAt : 0);
        Game.Memory.subsubmodule_index = 0;
    }

    // was die Figuren in jedem Bild tun (BC4B8 bis BDFCC)
    private void Act(GbaRom.EndScene s)
    {
        var m = Game.Memory;
        void Link(int x, int y) => (m.link_x_coord, m.link_y_coord) = ((ushort)x, (ushort)y);
        void At(int k) => Link(X(k), Y(k));
        int swing = (int)(Math.Sin(m.frame_counter * Math.PI / 256) * 256) >> 2;
        bool garnish = _scene is 4 or 6 or >= 10;
        if (_scene == 14) Storm();
        if (garnish) Quietly(s_garnishUp);
        switch (_scene) { case 4: Link(0xCBC, 0xE20); break; case 10: Link(0xC80, 0x180); break; case 11: Link(0x1370, 0x5A0); Quietly(() => s_floor(0)); break; case 13: Link(0x1D50 + swing, 0x1AA0); break;
            case 14: Link(0x50 + swing, 0x1390); break; case 16: Link(0x1A50 + swing, 0x180); break; case 17: Link(0x178, 0x80); break; }
        // Argus liegt vor den Spritzern (auf dem GBA zaehlt zuerst die Ebene): ist er allein, wird er zuerst gezeichnet
        bool first = _scene == 10 && m.sprite_type[0] == 0x8C && !Enumerable.Range(1, 15).Any(k => m.sprite_type[k] == 0x8D);
        foreach (int k in first ? Enumerable.Range(1, 15).Select(k => 16 - k).Prepend(0) : Enumerable.Range(0, 16).Select(k => 15 - k))
        {
            if (m.sprite_type[k] == 0 && !(_scene == 15 && m.sprite_state[k] == 4)) continue;
            if (_scene is 1 or 6 or 9 or 10 or 11 or 12 or 17 && m.sprite_delay_aux1[k] != 0) m.sprite_delay_aux1[k]--;
            if (_scene is 6 or 9 or 12 or 17 && m.sprite_delay_aux2[k] != 0) m.sprite_delay_aux2[k]--;
            if (_scene is 9 && m.sprite_delay_aux3[k] != 0) m.sprite_delay_aux3[k]--;
            if (_scene is 3 or 12 or 14 or 15 or 17 && m.sprite_delay_aux4[k] != 0) m.sprite_delay_aux4[k]--;
            int type = m.sprite_type[k];
            switch (_scene)
            {
                case 1: if (type == 0xA8 && m.sprite_A[k] == 0) Circle(k, 0x778, 0xEFA); Link(0x778, 0xEFA); break;
                case 2: if (type == 0x12) Link(0x78, 0xC8); else At(4); break;
                case 3: if (type == 0xC4) Link((X(0) + X(1)) / 2, (Y(0) + Y(1) - 0x10) / 2); else Link(0x1F4, 0x79C); break;
                case 6: if (type == 0xD0) At(1); else Link(0xF08, 0xF8); break;
                case 9: m.sprite_obj_prio[k] |= 0x30; break;
            }
            Turn(k);
            if (_scene == 10 && m.sprite_type[k] == 0x8C && m.sprite_ai_state[k] != 5) (m.sprite_x_vel[k], m.sprite_y_vel[k]) = (0, 0);
        }
        for (int k = 0; k < 16; k++) if (m.sprite_state[k] == 0) m.sprite_type[k] = 0;      // wer in diesem Bild verschwand, kommt nicht wieder
        // die Wendungen mancher Kaempfe
        if (_scene == 9 && _time == 0x1F4) m.sprite_health[0] = 1;
        if (_scene == 10 && _time == 0x190) Kill(k => m.sprite_type[k] == 0x8D);
        if (_scene == 12 && _time == 0x1F4) (m.sprite_F[0], m.sprite_z_subpos[0]) = (0xB, 3);
        if (_scene == 13 && _time == 0x12C) (m.sprite_flags3[0], m.sprite_ai_state[0]) = (0xC0, 1);
        if (_scene == 14 && _time == 0x12C) { Kill(k => k > 4 && m.sprite_type[k] == 0xBE); m.sprite_A[0] = 0x10; }
        if (_scene == 15 && _time == 0x64)
            for (int k = 0; k < 16; k++) if (m.sprite_type[k] is 0xCC or 0xCD && m.sprite_ai_state[k] != 2) (m.sprite_ai_state[k], m.sprite_delay_main[k]) = (3, 0x7F);
        if (_scene == 15 && _time == 0x12C)     // die beiden Koepfe platzen vom Hals an (108170)
            for (int k = 0; k < 16; k++) if (m.sprite_state[k] == 9 && m.sprite_type[k] is 0xCC or 0xCD) { (m.sprite_ai_state[k], m.sprite_delay_main[k]) = (0x80, 0x60); s_burst(k, 0x22); }
        if (garnish) Quietly(s_garnishLow);
        if (_scene == 16) for (int i = 0x802; i < 0xA00; i += 4) if ((m.Byte(i + 1) & 0xE) == 0xE) m.SetByte(i + 1, (byte)(m.Byte(i + 1) & 0xF1));
    }

    // ohne Leben den gewoehnlichen Schaden nehmen (C2F3C): dann verpuffen sie in Woelkchen, statt nur weg zu sein
    private static void Kill(Func<int, bool> which)
    {
        for (int k = 15; k >= 0; k--) if (Game.Memory.sprite_state[k] == 9 && which(k)) { (Game.Memory.sprite_health[k], Game.Memory.cur_object_index) = (0, (byte)k); Quietly(() => s_kill(k)); }
    }

    private static int X(int k) => Game.Memory.sprite_x_lo[k] | Game.Memory.sprite_x_hi[k] << 8;
    private static int Y(int k) => Game.Memory.sprite_y_lo[k] | Game.Memory.sprite_y_hi[k] << 8;
    private static void Put(int k, int x, int y)
    {
        var m = Game.Memory;
        (m.sprite_x_lo[k], m.sprite_x_hi[k], m.sprite_y_lo[k], m.sprite_y_hi[k]) = ((byte)x, (byte)(x >> 8), (byte)y, (byte)(y >> 8));
    }

    // die Feen kreisen um den Ort, an dem Link stuende
    private static void Circle(int k, int x, int y)
    {
        var m = Game.Memory;
        double turn = ((k << 5) + m.frame_counter) * 2 * Math.PI / 256;
        Put(k, x + (int)(Math.Sin(turn) * 56), y + (int)(Math.Cos(turn) * 56));
        (m.sprite_x_vel[k], m.sprite_y_vel[k]) = (0, 0);
    }

    // Figuren tun nur etwas, wenn das Spiel in keinem Unterschritt steckt
    private static void Quietly(Action what)
    {
        var m = Game.Memory;
        byte step = m.submodule_index;
        m.submodule_index = 0;
        what();
        m.submodule_index = step;
    }

    private void Turn(int k)
    {
        var m = Game.Memory;
        m.cur_object_index = (byte)k;
        s_pictures((byte)(((m.sprite_flags2[k] & 0x1F) + 1) * 4));
        s_place(k);
        if ((m.sprite_obj_prio[k] & 0x30) == 0) m.sprite_obj_prio[k] |= 0x20;        // vor dem Boden, wie das Spiel es sonst selbst setzt; auf dem GBA heisst 0 schon "vorn"
        bool deaths = _scene is 4 or 10 or 14 or 15;             // hier duerfen Figuren auch sterben, sonst leben alle
        if (!deaths) m.sprite_state[k] = 9;
        Quietly(() =>
        {
            switch (m.sprite_state[k])
            {
                case 9: if (_scene == 16) InDarkWorld(() => Perform(k)); else Perform(k); break;
                case 6 when _scene != 15: s_dying(k); break;
                case 3 when _scene == 10: if (m.sprite_A[k] == 6) m.sprite_A[k] = 7; s_drowning(k); break;      // 6 zeichnete diesen Spritzer vor Argus
                case 4 when _scene == 15: m.sprite_obj_prio[k] |= 0x30; s_exploding(k); break;
                default: (m.sprite_state[k], m.sprite_type[k]) = (0, 0); break;
            }
        });
        if (!deaths && m.sprite_state[k] == 0) m.sprite_type[k] = 0;
    }

    // ---------------------------------------------------------------- was Figuren nur im Abspann tun: in der ROM fragen zwoelf von ihnen nach dem Modul 1A

    private static readonly byte[] s_lynel = [3, 0, 6, 9, 4, 1, 7, 10];      // 17BC30

    private void Perform(int k)
    {
        var m = Game.Memory;
        int ai = m.sprite_ai_state[k];
        ushort music = m.music_control;
        switch (m.sprite_type[k])
        {
            case 0x22:      // Ropa huepft auf der Stelle (F6F6C)
                s_active(k);
                if (ai == 0 && m.sprite_ai_state[k] == 1) (m.sprite_x_vel[k], m.sprite_y_vel[k], m.sprite_z_vel[k]) = (0, 0, 0x1B);
                break;
            case 0xB6: Juggle(k); break;
            case 0x12:      // Moblin schwitzt (EC298)
                s_active(k);
                s_sweat((ushort)(X(k) - m.BG2HOFS_copy2), (ushort)(Y(k) - m.sprite_z[k] - m.BG2VOFS_copy2 - 0x10), m.frame_counter);
                break;
            case 0x11: Hinox(k); break;
            case 0x4A: s_active(k); if (m.sprite_oam_flags[k] == 8) Repaint(k); break;
            case 0x08:      // Oktorok dreht nach dem Schuss um (E7B20)
                byte way = m.sprite_D[k];
                s_active(k);
                if ((ai & 1) != 0 && m.sprite_ai_state[k] != ai) (m.sprite_delay_main[k], m.sprite_D[k]) = (0x4F, (byte)(way ^ 1));
                break;
            case 0x55:      // Zora taucht um denselben Wurf nach rechts und nach unten versetzt auf (E9564), das Spiel wuerfelt zweimal
                s_active(k);
                if (m.sprite_E[k] != 0 || ai != 0 || m.sprite_ai_state[k] != 1) break;
                int hereX = m.sprite_A[k] | m.sprite_B[k] << 8, hereY = m.sprite_C[k] | m.sprite_head_dir[k] << 8;
                int off = _time < 200 && k is >= 5 and <= 7 ? (k - 5) * 16 - 8 : X(k) - hereX;      // beim ersten Mal sauber in einer Reihe, sonst liegen manchmal zwei aufeinander
                Put(k, hereX + off, hereY + off);
                break;
            case 0xAA:      // Pikit springt immer auf sein Opfer zu, die Beute gibt es nur zum Schein (F97F4, F99A2)
                if (ai == 0 && m.sprite_delay_main[k] == 0) m.sprite_C[k] = 3;
                Pretend(k);
                break;
            case 0xC4:      // Dieb: was er verstreut, fliegt nur zur Seite (E75D6)
                var there = Enumerable.Range(0, 16).Select(i => m.sprite_state[i]).ToArray();
                Pretend(k);
                for (int i = 0; i < 16; i++) if (there[i] == 0 && m.sprite_state[i] != 0) m.sprite_y_vel[i] = 0;
                break;
            case 0xB9: m.sprite_delay_aux4[k] = 1; s_active(k); break;                          // redet nicht (E00C8)
            case 0xCF:      // Wuestenwurm taucht hin und zurueck (FA678)
                s_active(k);
                if (ai != 0 || m.sprite_ai_state[k] != 1) break;
                int home = m.sprite_A[k] | m.sprite_B[k] << 8, side = m.sprite_x_hi[k];
                if (m.sprite_B[k] == 0) { if (side == 0) home += 0xC0; } else if (side != 0) home -= 0xC0;
                s_target(k, home & 0xFFFF, m.sprite_C[k] | m.sprite_head_dir[k] << 8);
                break;
            case 0xD0: Lynel(k); break;
            case 0xD6: if (ai == 0) m.sprite_delay_main[k] = 0; s_active(k); break;             // Ganon redet nicht (10B61C)
            default: s_active(k); break;
        }
        // Agahnim und Blind auch nicht (DB998, 1016B0): was ein Textfenster aufmacht, wird hier gleich wieder geschlossen
        m.main_module_index = Credits;
        m.music_control = (byte)music;
    }

    // Kiki jongliert mit gruenen Rubinen (FBD68): alle 16 Bilder einer in die Luft, wer den Boden beruehrt, ist weg
    private static void Juggle(int k)
    {
        var m = Game.Memory;
        (m.sprite_D[k], m.sprite_graphics[k]) = (1, (byte)(m.frame_counter >> 3 & 1));
        m.sprite_obj_prio[k] |= 0x30;                           // vor dem Dach
        s_monkey(k);
        if (m.sprite_delay_main[k] == 0 && Enumerable.Range(0, 16).Where(i => m.sprite_state[i] == 0).DefaultIfEmpty(-1).Last() is >= 0 and var j)
        {
            s_clear(j);
            m.sprite_type[j] = 0xD9;
            s_values(j);
            m.sprite_state[j] = 9;
            Put(j, X(k) + 0x10, Y(k) - 8);
            (m.sprite_x_vel[j], m.sprite_z_vel[j], m.sprite_delay_aux3[j]) = (0xF8, 0x28, 0xFF);
            m.sprite_flags3[j] &= 0xEF;
            m.sprite_obj_prio[j] = 0x30;
            m.sprite_delay_main[k] = 0x10;
            Game.Sound.PlayEffect((SoundEffect)0x213);
        }
        for (int i = 0; i < 16; i++)
            if (m.sprite_type[i] == 0xD9 && (m.sprite_z_vel[i] & 0x80) != 0 && m.sprite_z[i] <= 1)
            {
                (m.sprite_type[i], m.sprite_state[i]) = (0, 0);
                Game.Sound.PlayEffect((SoundEffect)0x20A);
            }
    }

    // Lynel steht in Reih und Glied und speit alle 128 Bilder Feuer nach unten (FB188)
    private static void Lynel(int k)
    {
        var m = Game.Memory;
        if ((m.frame_counter & 1) != 0) m.sprite_subtype2[k]++;
        m.sprite_D[k] = 2;
        ushort x = m.link_x_coord, y = m.link_y_coord;
        (m.link_x_coord, m.link_y_coord) = ((ushort)X(k), (ushort)(Y(k) + 0x60));
        if ((k * 8 + m.frame_counter & 0x7F) == 0) (m.sprite_ai_state[k], m.sprite_delay_main[k]) = (2, 0x10); else m.sprite_ai_state[k] = 3;
        s_active(k);
        (m.link_x_coord, m.link_y_coord) = (x, y);
        (m.sprite_ai_state[k], m.sprite_D[k], m.sprite_graphics[k]) = (0, 2, s_lynel[m.sprite_subtype2[k] & 4 | 2]);
    }

    // Hinoxe werfen sich Bomben zu, der einzelne oben wirft die grosse Bombe in die Hoehe (EC984)
    private static void Hinox(int k)
    {
        var m = Game.Memory;
        bool alone = k == 4;
        if (m.sprite_ai_state[k] == 0)
        {
            m.sprite_ai_state[k] = 3;                           // das Spiel zeichnet dann nur
            s_active(k);
            m.sprite_ai_state[k] = 0;
            m.sprite_graphics[k] = (byte)((m.sprite_subtype2[k] & 1) + (m.sprite_D[k] switch { 0 => 6, 1 => 4, 2 => 0, _ => 2 }));
            for (int j = 15; j >= 0; j--)
                if (j != k && m.sprite_state[j] != 0 && m.sprite_type[j] == 0x4A && (ushort)(X(k) - X(j) + 0xC) <= 0x1F && (ushort)(Y(k) - (Y(j) - m.sprite_z[j]) + 0xC) <= 0x1F)
                {
                    (m.sprite_state[j], m.sprite_ai_state[k], m.sprite_delay_main[k]) = (0, 1, 0x40);       // gefangen
                    Game.Sound.PlayEffect((SoundEffect)0x121);
                    break;
                }
            return;
        }
        byte wait = m.sprite_delay_main[k];
        var there = Enumerable.Range(0, 16).Select(i => m.sprite_state[i]).ToArray();
        m.sprite_ai_state[k] = 2;
        s_active(k);
        if (alone) Repaint(k);
        if (wait > 0x20 && alone) m.sprite_graphics[k] = 8;     // Bild C: wie 8, nur mit der grossen Bombe
        if (wait != 0x20) return;
        for (int j = 0; j < 16; j++)
        {
            if (there[j] != 0 || m.sprite_state[j] == 0 || m.sprite_type[j] != 0x4A) continue;
            m.sprite_delay_aux1[j] = 0xFF;
            m.sprite_defl_bits[j] |= 0x80;
            m.sprite_oam_flags[j] = 4;
            if (!alone) continue;
            m.sprite_oam_flags[j] = 8;                          // an ihrer Farbreihe erkennt Perform sie wieder
            (m.sprite_x_vel[j], m.sprite_y_vel[j], m.sprite_z_vel[j]) = (0, 0, 0x40);
        }
    }

    // die grosse Bombe steckt in den Bildern der Begleiter: was Figur k gerade an gewoehnlichen Bomben gezeichnet hat (6E), bekommt ihre Kacheln
    private static void Repaint(int k)
    {
        var m = Game.Memory;
        int x = X(k) - m.BG2HOFS_copy2, y = Y(k) - m.sprite_z[k] - m.BG2VOFS_copy2;
        for (int i = 0x800; i < 0xA00; i += 4)
            if (m.Byte(i + 2) == 0x6E && Math.Abs((int)(sbyte)(m.Byte(i) - x)) < 32 && Math.Abs((int)(sbyte)(m.Byte(i + 1) - y)) < 32)
            {
                m.SetByte(i + 2, 0x22);
                m.SetByte(i + 3, (byte)(m.Byte(i + 3) & 0x30 | 8));
            }
    }

    // Diebe greifen auch bei leeren Taschen zu, und am Spielstand aendert sich nichts
    private static void Pretend(int k)
    {
        var m = Game.Memory;
        var (bombs, arrows, rupees, shield) = (m.link_item_bombs, m.link_num_arrows, m.link_rupees_goal, m.link_shield_type);
        (m.link_item_bombs, m.link_num_arrows, m.link_rupees_goal, m.link_shield_type) = (50, 50, 500, 1);
        s_active(k);
        (m.link_item_bombs, m.link_num_arrows, m.link_rupees_goal, m.link_shield_type) = (bombs, arrows, rupees, shield);
    }

    // ---------------------------------------------------------------- die Liste (B96CC, BEC08, B9A68); danach macht das Spiel weiter: verblassen, "Ende"

    private void Begin()
    {
        var m = Game.Memory;
        _listing = true;
        _kept[ListAt]();
        m.TM_copy = 0x12;                                       // ohne die Ebene mit den Namen der Lichtwelt
        m.INIDISP_copy = 0;
        m.submodule_index = ListAt + 1;
        _light = _scrolled = 0;
        _mod.PlayList();
        if (Game.Launch.Has("GBA_ABSPANN")) _ctx.Log($"ABSPANN Liste: {_high} Zeilen, Zahlen {string.Join(" ", Enumerable.Range(0, _rows.Length).Select(_counters.Of))}");
    }

    private void Brighten()
    {
        var m = Game.Memory;
        if ((m.frame_counter & 15) == 0 && ++_light == 8) m.submodule_index++;
        Shine(_light);
        s_triangles();
    }

    private void Roll()
    {
        var m = Game.Memory;
        s_background();
        m.nmi_disable_core_updates = 1;
        s_triangles();
        if ((m.frame_counter & 3) == 0)
        {
            if (++m.BG2HOFS_copy2 == 0xC00) s_port(8, 0x13);
            // die Landschaft dahinter zieht in Schichten
            int half = m.BG2HOFS_copy2 >> 1, more = half + m.BG2HOFS_copy2;
            int at = 0x600;                                     // room_bounds_y: im Abspann die Schichten
            foreach (int layer in new[] { more, more >> 1, half, half >> 1 }) { m.SetWord(at, (ushort)layer); at += 2; }
            if (_scrolled == _high * 8 + 0xC0) { m.R16 = 0x80; m.submodule_index++; }
            else _scrolled++;
        }
        Shift();
    }

    // ---------------------------------------------------------------- zeichnen

    // Im GBA steht die Ueberschrift fest im Bild. Unser Bild ist hoeher: draussen beginnt es 32 Zeilen weiter oben, in den Raeumen so weit, wie View es legt
    private static int TitleAt(GbaRom.EndScene s) => TextRow + (s.Outdoors ? 32 : s.ScrollY - s.View(s.ScrollX, s.ScrollY).Y);

    /// <summary>Jedes Bild.</summary>
    public void Frame()
    {
        if (!Runs) return;
        var m = Game.Memory;
        if (m.main_module_index != Credits) { Stop(); return; }
        int step = m.submodule_index;
        if (!_listing) { if (step == 1 && _light > 0) Show(_titles, _scene, 0, TitleAt(_scenes[_scene]), _light / 8f); return; }
        if (step < ListAt + 2) return;
        // danach verblasst die letzte Zeile zusammen mit dem Dreieck
        float seen = step <= ListAt + 3 ? 1 : step == ListAt + 4 ? Math.Clamp(m.palette_filter_countdown / 31f, 0, 1) : 0;
        if (seen <= 0) return;
        for (int part = 0; part * 256 < _high * 8; part++)
            if (ListTop + part * 256 - _scrolled is > -256 and < 240 and var y) Show(_list, part, 0, y, seen);
        for (int i = 0; i < _rows.Length; i++)
        {
            int y = ListTop + (_rows[i] - 1) * 8 - _scrolled;   // die Tabelle nennt die untere Haelfte der Zeile, die Zahl beginnt eine Kachel darueber (BC300)
            if (y is < -16 or > 240) continue;
            string text = i == Counters.Time ? _counters.TimeText : _counters.Of(i).ToString("D4");
            for (int n = 0; n < text.Length; n++) Show(_digits, text[n] == ':' ? 10 : text[n] - '0', ((i == Counters.Time ? 0x15 : 0x1A) + n) * 8, y, seen);
        }
    }

    private static void Show(ModImage picture, int frame, int x, int y, float light)
    {
        uint one = (uint)(light * 255);
        Game.Graphics.DrawScreen(picture, frame, x, y, new PictureStyle { InFront = true, Priority = 3, Tint = 0xFF000000 | one << 16 | one << 8 | one });
    }
}
