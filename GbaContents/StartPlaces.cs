using System.Reflection;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Weiterspielen wie auf dem GBA: Nach der Spielstand-Auswahl fragt es "Speicherort, Haus, Kathedrale" (Text 395), in der Schattenwelt "Speicherort, Pyramide" (396); Europa 6B044, 6C530.
/// Der Speicherort ist die Stelle, an der Link das Gebiet betreten hat (BEC68, aufgerufen bei jedem Gebiets- und Raumwechsel), drinnen der Eingang des Hauses oder Dungeons (1672).
/// Triforge bietet Haus, Kathedrale, Berghoehle und in der Schattenwelt ohne Frage die Pyramide (Misc.Module05_LoadFile, Messaging.Module1B_SpawnSelect).
/// Zum Eingang gehoeren auch die Werte fuer den Rueckweg: Haeuser und Hoehlen ab Raum 100 haben keine eigene Liste, das Spiel nimmt beim Hinausgehen, was es beim Betreten gemerkt hat
/// (Dungeon.Dungeon_LoadEntrance, Overworld.LoadOverworldFromDungeon). In Ganons Raum (0) ist der Speicherort die Pyramide (BEE54). Ob es die Schattenwelt ist, sagt der Ort selbst: Vor Agahnims
/// Fall loescht das Spiel die Kennung beim Beenden (Messaging.Death_Func15), und die Frage der Schattenwelt kommt erst danach (6B11A).
/// Draussen kommt Link an, als verliesse er dort ein Haus: Das Spiel laedt das Gebiet aus den Werten, die es sonst beim Betreten eines Hauses merkt (Overworld.LoadCachedEntranceProperties).
/// Dazu die Herzen: Das SNES setzt sie nach Speichern und Ende nach einer Tabelle zurueck (hoechstens 10), das GBA beginnt mit denen, die Link beim Speichern hatte (BEFFC vor B25DC).
/// </summary>
internal sealed class StartPlaces(ModContext ctx, Func<bool> byHud)
{
    private const string Key = "StartPlace", Left = "StartHearts";
    private const int LightText = 388, LightTextMirror = 389, Cave = 0x127, Pyramid = 0x20, Ganon = 0, Known = 0x85;      // Cave: irgendein Raum, aus dem das Spiel mit den gemerkten Werten nach draussen geht. Known: so viele Eingaenge hat das Spiel; die Nummern anderer Mods koennen sich aendern

    public bool On { get => ctx.Settings.Get("StartPlaces", byHud()); set => ctx.Settings.Set("StartPlaces", value); }
    public bool Hearts { get => ctx.Settings.Get("StartHearts", byHud()); set => ctx.Settings.Set("StartHearts", value); }

    // was das Spiel beim Betreten eines Hauses fuer den Rueckweg merkt (Dungeon.Dungeon_LoadEntrance): alles liegt noch einmal unter demselben Namen mit _exit
    private static readonly string[] s_names =
    {
        "overworld_area_index", "BG2VOFS_copy2", "BG2HOFS_copy2", "link_y_coord", "link_x_coord", "camera_y_coord_scroll_low", "camera_x_coord_scroll_low", "overworld_screen_index", "map16_load_src_off",
        "up_down_scroll_target", "up_down_scroll_target_end", "left_right_scroll_target", "left_right_scroll_target_end", "overworld_unk1", "overworld_unk1_neg", "overworld_unk3", "overworld_unk3_neg",
        "main_tile_theme_index", "aux_tile_theme_index", "sprite_graphics_index"
    };
    private static readonly PropertyInfo[] s_now = s_names.Select(n => typeof(GameMemory).GetProperty(n)).ToArray(), s_kept = s_names.Select(n => typeof(GameMemory).GetProperty(n + "_exit")).ToArray();
    private const int Bounds = 1536, BoundsKept = 49492, Scroll = 8;       // die Grenzen des Bildes, 8 Bytes (Ram.OW0_exit_...)

    private GbaPack _rom;
    private readonly Dictionary<int, int> _points = new();
    private readonly List<(Message Text, string Was)> _texts = new();
    private string _place = "";
    private int _module = -1, _area = -1, _entrance = -1, _hearts;
    private bool _fresh, _dark;
    private int[] _way;                                                                 // noch zurueckzuschreiben, sobald Link drinnen steht

    public void Set(GbaPack rom) => _rom = rom;
    public void Forget() { (_module, _area, _entrance, _place, _way) = (-1, -1, -1, "", null); Done(); }

    public void Start() => Game.Events.Game.Saving.Subscribe(e =>
    {
        var m = Game.Memory;
        if (Abroad.Now) ctx.FileData.Set(Key, "");
        else if (_place != "") ctx.FileData.Set(Key, _place);
        // Die Herzen vor dem Speichern: Das Ereignis kommt, wenn der Spielstand schon geschrieben ist (Messaging.SaveGameFile, OnFileSaved), mit den Herzen nach der Tabelle, auch ueber Triforges Pausenmenue
        // (GameSave.AsWritten). Er bleibt, wie das Spiel ihn schreibt; die echten Herzen stehen daneben. Nicht nach dem Tod (Modul 12)
        ctx.FileData.Set(Left, m.main_module_index != 0x12 && _hearts > m.link_health_current && !Abroad.Now ? _hearts << 8 | m.link_health_current : 0);       // und was er selbst sagt: Steht dort spaeter etwas anderes, ist ohne die Mod gespeichert worden
        if (KlangTest.On) ctx.Log($"SPEICHERORT {ctx.FileData.Get(Key, "")}, Herzen {_hearts} und {m.link_health_current}, Modul {m.main_module_index:X2}");
    });

    public void Frame()
    {
        var m = Game.Memory;
        int module = m.main_module_index;
        if (Game.World.IsPlaying && !Abroad.Now)
        {
            if (_way != null) { if (m.player_is_indoors != 0) Keep(m, _way); _way = null; }
            Note(m);
        }
        if (module != 0x17) _hearts = m.link_health_current;
        if (module == 5 && _module is >= 1 and <= 4) Prepare(m);
        else if (_fresh && _module == 5 && module == 8 && m.dungeon_room_index == Pyramid) Ask(m);
        else if (_fresh && _module == 0x1B && module != 0x1B) Arrive(m);
        else if (_fresh && module is not (5 or 0x1B)) Done();
        _module = m.main_module_index;
    }

    // die Stelle, an der Link hereinkam
    private void Note(GameMemory m)
    {
        if (m.player_is_indoors != 0)
        {
            int entrance = (Entrance?.Invoke(null, null) as int?) ?? m.which_entrance;
            if (entrance == _entrance) return;
            (_entrance, _area) = (entrance, -1);
            _place = m.dungeon_room_index == Ganon ? "pyramide" : entrance >= Known ? "-"
                : $"drin {entrance} {m.savegame_is_darkworld} {m.TM_copy_exit} {m.byte_7EC164} " + string.Join(" ", s_kept.Select(p => Convert.ToInt32(p.GetValue(m)))) + " " + string.Join(" ", m.g_ram.Skip(BoundsKept).Take(Scroll));
        }
        else
        {
            int area = m.overworld_screen_index;
            if (area == _area || area >= 0x80 || m.main_module_index != 9) return;
            (_area, _entrance) = (area, -1);
            _place = $"draussen {m.TM_copy | m.TS_copy << 8} {m.g_ram[0xAA0]} " + string.Join(" ", s_now.Select(p => Convert.ToInt32(p.GetValue(m)))) + " " + string.Join(" ", m.g_ram.Skip(Bounds).Take(Scroll));
        }
        if (KlangTest.On) ctx.Log($"ORT {_place}");
    }
    private static readonly MethodInfo Entrance = Inner.Method("RoomStore", "get_Entrance", 0);

    private void Prepare(GameMemory m)
    {
        Done();
        (_area, _entrance, _place) = (-1, -1, ctx.FileData.Get(Key, ""));
        int left = ctx.FileData.Get(Left, 0);
        if (KlangTest.On) ctx.Log($"HERZEN gemerkt {left >> 8} zu {left & 255}, im Spielstand {m.link_health_current}");
        if (Hearts && left >> 8 > m.link_health_current && (left & 255) == m.link_health_current && !Abroad.Now)
        {
            if (KlangTest.On) ctx.Log($"HERZEN {m.link_health_current} -> {left >> 8}");
            m.link_health_current = (byte)Math.Min(left >> 8, (int)m.link_health_capacity);
        }
        if (!On || _rom == null || _place is "" or "-" || Values(_place) == null || Abroad.Now || _rom.Asked(395, GbaContentsMod.Language) is not { } text) return;
        _fresh = true;
        _dark = false;
        if (m.sram_progress_indicator < 3) m.savegame_is_darkworld = 0;
        int first = 0;
        if (_place.StartsWith("drin ") && int.Parse(_place.Split(' ')[1]) is var entrance && entrance < Game.World.Entrances.Count && !_points.TryGetValue(entrance, out first))
            _points[entrance] = first = Game.Story.AddStartingPoint((EntranceId)entrance);
        Game.Story.SpawnMenu = new[] { first, 0, 1 };
        foreach (int n in new[] { LightText, LightTextMirror }) Say(n, text);
        if (KlangTest.On) ctx.Log($"START Speicherort '{_place}', Startpunkt {first}, dunkel {m.savegame_is_darkworld:X2}, Herzen {m.link_health_current}");
    }

    private static readonly MethodInfo s_show = Inner.Method("Misc", "Main_ShowTextMessage", 0), s_colors = Inner.Method("Dungeon", "LoadPalettes", 0), s_bunny = Inner.Method("Overworld", "ForceBunnyStatus", 0);

    private void Say(int number, string text)
    {
        if (Game.Texts.Find((MessageId)number) is not { } message) return;
        _texts.Add((message, message.IsChanged ? message.Text : null));
        message.Text = text;
    }

    // In der Schattenwelt fragt das SNES nicht: Hier oeffnet dieselbe Auswahl, wie Module05_LoadFile sie fuer die Lichtwelt oeffnet
    private void Ask(GameMemory m)
    {
        if (_rom.Asked(396, GbaContentsMod.Language) is not { } text || s_show == null || s_colors == null) { Done(); return; }
        _dark = true;
        Restore();
        var points = Game.Story.SpawnMenu;
        Game.Story.SpawnMenu = new[] { points[0], 0, 0 };
        Say(LightText, text);
        m.dialogue_message_index = LightText;
        s_show.Invoke(null, null);
        s_colors.Invoke(null, null);
        m.g_ram[1194] = 1;                         // death_var4: nur dann nimmt Dungeon_LoadEntrance den Startpunkt; fuer die Schattenwelt hat Module05_LoadFile es geleert
        (m.INIDISP_copy, m.TM_copy, m.TS_copy, m.main_module_index, m.subsubmodule_index) = (15, 4, 0, 0x1B, 0);        // submodule_index bleibt 2 (Main_ShowTextMessage): bei 0 gilt die Frage als beantwortet
    }

    private void Arrive(GameMemory m)
    {
        int choice = m.choice_in_multiselect_box;
        if (KlangTest.On) ctx.Log($"START gewaehlt {choice}{(_dark ? " dunkel" : "")}, Modul {m.main_module_index:X2}, Raum {m.dungeon_room_index:X3}, Bild {m.INIDISP_copy:X2}");
        if (_dark && choice == 1) Outdoors(m, Pyramid);
        else if (choice == 0)
        {
            var all = Values(_place);
            bool inside = _place.StartsWith("drin ");
            m.savegame_is_darkworld = (byte)(_place == "pyramide" ? 0x40 : inside ? int.Parse(_place.Split(' ')[2]) : all[2 + Array.IndexOf(s_names, "overworld_screen_index")] & 0x40);
            if (_place == "pyramide") Outdoors(m, Pyramid);
            else if (inside) _way = all;
            else { Keep(m, all); Outdoors(m, Cave); }
        }
        Done();
    }

    // wie der Weg aus einem Haus: Modul 8 laedt das Gebiet, der Raum sagt ihm woher
    private static void Outdoors(GameMemory m, int room)
    {
        m.dungeon_room_index = (ushort)room;
        (m.main_module_index, m.submodule_index, m.subsubmodule_index) = (8, 0, 0);
        m.death_var5 = 0;
        m.g_ram[1194] = m.g_ram[1195] = 0;       // death_var4
    }

    /// <summary>Die Werte fuer den Rueckweg hinter dem Namen des Orts; null, wenn sie nicht vollstaendig sind.</summary>
    private static int[] Values(string place)
    {
        if (place == "pyramide") return Array.Empty<int>();
        var all = place.Split(' ').Skip(place.StartsWith("drin ") ? 3 : 1).Select(s => int.TryParse(s, out int n) ? n : -1).ToArray();
        return all.Length == 2 + s_names.Length + Scroll && !all.Contains(-1) ? all : null;
    }

    private static void Keep(GameMemory m, int[] all)
    {
        m.TM_copy_exit = (ushort)all[0];
        m.byte_7EC164 = (byte)all[1];
        for (int i = 0; i < s_names.Length; i++) s_kept[i].SetValue(m, Convert.ChangeType(all[2 + i], s_kept[i].PropertyType));
        for (int i = 0; i < Scroll; i++) m.g_ram[BoundsKept + i] = (byte)all[2 + s_names.Length + i];
        m.ow_entrance_value = 0;
        if (m.player_is_indoors != 0 && m.savegame_is_darkworld != 0 && m.link_item_moon_pearl == 0) s_bunny?.Invoke(null, null);      // in der Schattenwelt ist Link auch drinnen der Hase
    }

    private void Done()
    {
        if (_fresh) Game.Story.SpawnMenu = null;
        _fresh = false;
        Restore();
    }

    private void Restore()
    {
        foreach (var (text, was) in _texts) if (was == null) text.Reset(); else text.Text = was;
        _texts.Clear();
    }
}
