using Triforge.Api;

namespace GbaContents;

/// <summary>Testschalter des Bereichs Klang: --GBA_D=wunsch,portal,baum,loch,... stellt die Lage her, und alles steht im Log. Ohne den Schalter passiert hier nichts.</summary>
internal sealed class KlangTest(ModContext ctx)
{
    private static readonly string[] s_all = Game.Launch.Has("GBA_D") ? Game.Launch.Get("GBA_D").Split(',') : null;
    public static bool On => s_all != null;
    public static bool Is(string name) => s_all?.Any(s => s == name || s.StartsWith(name + "=")) == true;
    public static string Of(string name) => s_all.First(s => s.StartsWith(name + "="))[(name.Length + 1)..];

    private int _frames, _music = -1, _turns;

    // weiter, tempo, orte und loch laufen in dieser Reihenfolge nacheinander
    private readonly Queue<string> _parts = new(new[] { "weiter", "tempo", "orte", "loch" }.Where(Is));
    private bool Turn(string name) => _parts.TryPeek(out string now) && now == name;
    private void Finish()
    {
        _parts.TryDequeue(out _);
        if (_parts.Count == 0) ctx.Log("TEST D FERTIG"); else ctx.Log($"== jetzt {_parts.Peek()}");
    }

    public void Frame()
    {
        if (!On) return;
        var m = Game.Memory;
        if (Game.Launch.Has("GBA_EILE")) Hurry(int.Parse(Game.Launch.Get("GBA_EILE")));
        if (_turns++ == 0)
        {
            if (Is("wunsch")) Game.Events.Input.Read.Subscribe(e => { if (Game.Memory.main_module_index == 14 && _turns % 24 < 3) e.Held |= Buttons.A; });
            if (Is("auswahl")) _keys = Of("auswahl");
            if (Is("weiter")) Drive();
            else if (_keys != null) { Game.Events.Input.Read.Subscribe(e => e.Held |= _press); }
        }
        if (_plan != null) Step(m);
        else if (_keys != null) Keys(m);
        if (_music != (int)Game.Sound.LastMusic) ctx.Log($"LIED {_music = (int)Game.Sound.LastMusic:X2} Gebiet {m.overworld_screen_index:X2} Raum {m.dungeon_room_index:X3} innen {Game.World.IsIndoors} M{m.main_module_index:X}");
        if (Turn("orte") && m.main_module_index >= 5) m.sram_progress_indicator = 2;
        if (!Game.World.IsPlaying) return;
        _frames++;
        if (Turn("orte")) Places(m);
        if (_frames == 1 && Is("listen")) Lists();
        if (_frames == 1) ctx.Log($"LAGE Merkmale {BitConverter.ToUInt32(m.g_ram, 1612):X}, Stufe {m.sram_progress_indicator}, Gebiet {m.overworld_screen_index:X2}, Raum {m.dungeon_room_index:X3}");
        if (Is("wunsch")) Wish(m);
        if (Is("portal") && _frames == 90) Portal(m);
        if (Turn("loch")) Hole(m);
        if (Turn("tempo")) Speeds(m);
        if (_since > 60 && (_since - 60) % 140 < 60 && _since % 8 == 1) ctx.Log("LOCH " + string.Join(" ", Enumerable.Range(0, 10).Where(i => m.Get_ancilla_type(i) is 7 or 0x2C).Select(i => $"{m.Get_ancilla_type(i):X2}: Kachel {m.Get_ancilla_tile_attr(i):X2}, Hoehe {m.Get_ancilla_z(i):X2}, Ebene {m.Get_ancilla_floor(i)}, bei Link {m.Get_ancilla_item_to_link(i):X2}")));
        if (Is("baum") && _frames == 40) Tree(m);
    }

    // haelt den Zeitraffer an: SelfTest stellt ihn nur einmal ein, und das Spiel liest seine Einstellungen danach noch einmal
    private static System.Reflection.FieldInfo s_speed, s_kept;
    private static object s_config;
    private static void Hurry(int times)
    {
        const System.Reflection.BindingFlags all = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        var type = Any("Config");
        s_speed ??= type.GetField("TurboSpeed", all);
        s_kept ??= Any("InputBindings").GetField("<TurboKept>k__BackingField", all);
        s_config = type.GetField("Instance", all).GetValue(null);
        s_speed.SetValue(s_config, Convert.ChangeType(times, s_speed.FieldType));
        s_kept.SetValue(null, true);
    }

    // --GBA_D=auswahl=ddra : vom Titel in die Spielstand-Auswahl, dann alle 40 Bilder eine Taste (u d l r a b, s START, e SELECT, L, R, Punkt = warten)
    private string _keys;
    private int _wait;
    private void Keys(GameMemory m)
    {
        _press = 0;
        if (Game.Ui.Title.IsWaiting && ++_said == 30) ctx.Log($"TITEL {Game.Ui.Title.ToFileSelect()}");
        if (!Game.Ui.FileSelect.IsAnyShown) { if (_wait > 0 && m.main_module_index is not (>= 1 and <= 4)) { ctx.Log($"AUSWAHL verlassen, Modul {m.main_module_index:X2}"); _wait = 0; _keys = null; } return; }
        int at = _wait++ - 100, n = at / 40;
        if (at > 0 && at % 40 == 37 && n < _keys.Length) SelfTest.Shot($"k{_number}_{n:00}_{(char.IsUpper(_keys[n]) ? "gross" : "")}{(_keys[n] == '.' ? "warten" : _keys[n].ToString())}");
        if (at == 40 * _keys.Length + 80) Finish();
        if (at < 0 || n > _keys.Length) return;
        if (at % 40 == 0)
            ctx.Log($"AUSWAHL Bild {_turns} nach \"{_keys[..n]}\": Modul {m.main_module_index}.{m.submodule_index} Cursor {m.g_ram[200]}, Dateien {string.Join(" | ", Enumerable.Range(1, 3).Select(i => Game.Ui.FileSelect.FileExists(i) ? Game.Ui.FileSelect.FileName(i) + " " + Game.Ui.FileSelect.FileHearts(i) : "-"))}");
        if (n < _keys.Length && at % 40 == 0 && _keys[n] is '0' or '1') ctx.Settings.Set("FileSelect", _keys[n] == '1');       // 0 und 1 schalten das Bild des GBA aus und an
        if (n < _keys.Length && at % 40 == 0 && _keys[n] is >= 'A' and <= 'E') m.g_ram[200] = (byte)(_keys[n] - 'A');      // stellt den Zeiger hin: 0 bis 4
        if (n < _keys.Length && at % 40 == 0 && _keys[n] == 'F') Any("ModHooks").GetMethod("FileMadeNew", (System.Reflection.BindingFlags)60).Invoke(null, new object[] { 1 });      // der Zustand ohne die Behebung in NameEntry: zeigt, dass die Probe anschlaegt
        if (n < _keys.Length && at % 40 < 2)
            _press = _keys[n] switch { 'u' => Buttons.Up, 'd' => Buttons.Down, 'l' => Buttons.Left, 'r' => Buttons.Right, 'a' => Buttons.A, 'b' => Buttons.B, 's' => Buttons.Start, 'e' => Buttons.Select, 'L' => Buttons.L, 'R' => Buttons.R, _ => 0 };
    }

    // --GBA_D=weiter=A2;a29;!1-0-1/0|X1;a70;1/0|... : mehrere Faelle nacheinander. A an, X aus, dahinter das Texttempo; dann wohin (a = Gebiet, e = Eingang, hexadezimal, - = bleiben); dann je Textfenster
    // der Punkt (1 = zweite Zeile), hinter dem Strich der Startort (h dahinter: danach zu Fuss hinaus) oder K und die Tasten in der Auswahl wie bei auswahl=. "!": vorher auf 13 Herzen. Wohin auch r = Raum hinter einem
    // Eingang, b = Gebiet vor Agahnims Fall und ohne Mondperle
    private Queue<string> _cases;
    private Queue<int> _plan;
    private int _place, _box = -1, _age, _said, _idle, _round = 1, _stage, _shots, _number, _wanted = -1;
    private Buttons _press;
    private bool _hurt, _out;
    private int _dark;
    private string _figures;
    private int _read = -1, _began, _last;
    private void Drive()
    {
        _cases = new Queue<string>(Of("weiter").Split('|', StringSplitOptions.RemoveEmptyEntries));
        _plan = new Queue<int>();
        Game.Events.Input.Read.Subscribe(e => { if (_press != 0 && _press != Buttons.Down) ctx.Log($"TASTE {_press}"); e.Held |= _press; });
        Game.Events.Text.Showing.Subscribe(e => { if (!e.Skip) ctx.Log($"FENSTER {(int)e.Message.Id:X}: {e.Message.Text?.Replace("\n", " / ")}"); }, HandlerOrder.Last);
        Game.Events.Text.Showing.Subscribe(e => { if (!e.Skip) _windows++; }, HandlerOrder.Last);
    }
    private int _windows;
    private void Picture(string what) => SelfTest.Shot($"f{_number}_{++_shots:00}_{what}");
    private void Step(GameMemory m)
    {
        _press = 0;
        int module = m.main_module_index;
        if (module is >= 1 and <= 4 && _place < 0) { Keys(m); return; }
        // Standby: 200 Bilder lang muss alles stillstehen, dann SELECT, L und R
        if (SaveMenu.Dark)
        {
            if (++_dark == 20) { _figures = Figures(m); ctx.Log($"STILL Modul {module:X2}, Figuren {_figures}"); }
            if (_dark == 219) { ctx.Log($"STILL nach 199 Bildern gleich: {Figures(m) == _figures}, Herzen {m.link_health_current}"); Picture("dunkel"); }
            if (_dark is >= 220 and < 223) _press = Buttons.Select | Buttons.L | Buttons.R;
            return;
        }
        _dark = 0;
        bool asks = module is 14 or 0x1B;
        // wie lange ein Text braucht, bis er ganz dasteht
        if (module == 14 && m.dialogue_msg_read_pos != _read) { if (_read < 0) _began = _turns; (_read, _last) = (m.dialogue_msg_read_pos, _turns); }
        if (module != 14 && _read >= 0) { ctx.Log($"TEXTDAUER {_last - _began} Bilder, {_read} Zeichen"); _read = -1; }
        int box = asks ? module << 16 | _windows : -1;                                 // die Nummer des Textes wechselt mit dem Zeiger
        if (box != _box) (_box, _age) = (box, 0);
        _age++;
        if (asks)
        {
            if (_age == 165) Picture($"text_{m.dialogue_message_index:X}");
            int downs = module == 0x1B ? _place : _plan.Count > 0 ? _plan.Peek() : 0, at = _age - 170;
            if (at >= 0 && at % 12 < 2 && at / 12 < downs) _press = Buttons.Down;
            if (at / 12 == downs + 1 && at % 12 < 2 && at > 0) _press = Buttons.A;
            if (at == downs * 12 + 13 && module == 14 && _plan.Count > 0) _plan.Dequeue();
            _idle = 0;
            return;
        }
        if (Game.World.IsPlaying) { _idle++; Play(m); return; }
        if (Game.Ui.Title.IsWaiting && ++_said == 30) { _round = 1; ctx.Log($"TITEL {Game.Ui.Title.ToFileSelect()}"); }
        if (!Game.Ui.Title.IsWaiting) _said = 0;
        _idle = module == 1 ? _idle + 1 : 0;
        if (_idle is >= 90 and < 92) { _press = Buttons.A; if (_idle == 90) ctx.Log($"AUSWAHL Datei 1 da: {Game.Ui.FileSelect.FileExists(1)}, {Game.Ui.FileSelect.FileName(1)}"); }
    }
    private void Play(GameMemory m)
    {
        if (_idle == 60) ctx.Log($"DA {(_stage == 2 && _round == 1 ? "wieder" : "zuerst")}: Gebiet {m.overworld_screen_index:X2}, Raum {m.dungeon_room_index:X3}, innen {m.player_is_indoors}, Link {m.link_x_coord},{m.link_y_coord}, Herzen {m.link_health_current / 8.0:0.0} von {m.link_health_capacity / 8}, Schluessel {m.link_num_keys}, Stufe {m.sram_progress_indicator}, dunkel {m.savegame_is_darkworld:X2}, Hase {m.link_is_bunny_mirror}, Probe {ctx.FileData.Get("Probe", -1)} neu {ctx.FileData.IsNewFile}, Optionen {Options(false)}, Lied {(int)Game.Sound.LastMusic:X2}");
        if (_idle == 70 && _round == 1)
        {
            if (_number > 0) Picture("da");
            if (_out) { _out = false; (_stage, _idle) = (3, 0); return; }
            if (!_cases.TryDequeue(out string now)) { _plan = null; _press = 0; Finish(); return; }
            ctx.Log($"== Fall {++_number}: {now}");
            var parts = now.Split(';', '/');
            bool on = parts[0][0] == 'A';
            foreach (string name in new[] { "SaveMenu", "StartPlaces", "StartHearts", "TextSpeed" }) ctx.Settings.Set(name, on || name == "SaveMenu" && parts[0][0] == 'M' || name == "StartHearts" && parts[0][0] == 'H');
            (_pause, _reset) = (parts[2].Contains('P'), parts[2].EndsWith('R') || parts[2].Contains('P'));
            parts[2] = parts[2].Replace("P", "").Replace("R", "");
            ctx.Settings.Set("TextPace", parts[0][1] - '0');
            _wanted = parts[1] == "-" ? -1 : parts[1][0] == 'r' ? 0x1000 | Enumerable.Range(0, 0x85).First(i => (int)Game.World.Entrances[(EntranceId)i].Room == Convert.ToInt32(parts[1][1..], 16)) : Convert.ToInt32(parts[1][1..], 16) | (parts[1][0] == 'e' ? 0x1000 : 0);
            _hurt = parts[2].StartsWith('!');
            _plan = new Queue<int>(parts[2].TrimStart('!').Split('-', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse));
            _out = parts[3].EndsWith('h');
            _place = parts[3][0] == 'K' ? -1 : int.Parse(parts[3].TrimEnd('h'));
            if (_place < 0) (_keys, _wait) = (parts[3][1..], 0);
            m.sram_progress_indicator = (byte)(parts[1][0] == 'b' ? 2 : 3);
            m.link_item_moon_pearl = (byte)(parts[1][0] == 'b' ? 0 : 1);
            if (_number == 1) { ctx.FileData.Set("Probe", 4711); ctx.Log($"PROBE gesetzt, Optionen {Options(true)}"); }
            (_stage, _idle, _round) = (1, 0, 0);
        }
        // hin: aus einem Haus geht Link nach unten hinaus
        if (_stage == 1)
        {
            if (_wanted < 0) (_stage, _idle) = (2, 0);
            else if (m.player_is_indoors != 0) { if (_idle > 20) _press = Buttons.Down; }
            else if (_idle == 40)
            {
                int to = _wanted & 0xFFF;
                ctx.Log($"HIN nach {to:X2} von Gebiet {m.overworld_screen_index:X2}, Link {m.link_x_coord},{m.link_y_coord}");
                if ((_wanted & 0x1000) != 0) Game.World.EnterEntrance((EntranceId)to);
                else { Game.World.IsDarkWorld = (to & 0x40) != 0; Game.World.ModWorlds.Warp(null, to, to == 0x70 ? 32 : 16, to == 0x70 ? 31 : 24); }
                (_stage, _idle) = (2, 0);
            }
            return;
        }
        if (_stage == 3)
        {
            if (m.player_is_indoors != 0) { _press = Buttons.Down; _idle = 0; }
            else if (_idle == 50) { ctx.Log($"DRAUSSEN Gebiet {m.overworld_screen_index:X2}, Link {m.link_x_coord},{m.link_y_coord}, dunkel {m.savegame_is_darkworld:X2}"); Picture("draussen"); (_stage, _idle) = (0, 65); }
            return;
        }
        if (_stage == 2)
        {
            if (_hurt && _idle == 62) m.link_health_current = 13 * 8;
            if (_idle == 88) Picture("vor");
            // P: speichern wie Triforges Pausenmenue (GameSave.Save), R: danach ohne weiteres Speichern zum Titel (dort GameRunner.Reset)
            if (_pause && _idle == 90) { ctx.Log($"PAUSENMENUE speichert, ungespeichert vorher {Unsaved()}"); Any("GameSave").GetMethod("Save", (System.Reflection.BindingFlags)60).Invoke(null, null); _pause = false; _saved = true; }
            else if (_reset && !_pause && _plan.Count == 0 && _idle == 120)
            {
                ctx.Log($"UNGESPEICHERT nach dem Speichern: {Unsaved()}, Herzen {m.link_health_current}, dunkel {m.savegame_is_darkworld:X2}");
                _reset = _saved = false;
                Any("ZeldaRtl").GetMethods((System.Reflection.BindingFlags)60).First(x => x.Name == "Reset" && x.GetParameters().Length == 1).Invoke(null, new object[] { true });
            }
            else if (_saved) { }
            else if (_idle == 90 && !ctx.Settings.Get("SaveMenu", false)) { ctx.Log("MENUE des SNES"); Game.Ui.ShowSelectMenu(); }
            else if (_idle is >= 90 and < 93 && _plan.Count > 0) { if (_idle == 90 && _reset) ctx.Log($"UNGESPEICHERT vorher: {Unsaved()}"); } 
            if (!_pause && !_saved && _idle is >= 90 and < 93 && _plan.Count > 0) _press = Buttons.Select | Buttons.L | Buttons.R;      // alle drei: weckt auch aus dem Standby
            if (_idle == 85 && Game.Sound.MusicOff) Picture("dunkel");
        }
    }

    private bool _pause, _reset, _saved;
    private static object Unsaved() => Any("GameSave").GetMethod("HasUnsavedProgress", (System.Reflection.BindingFlags)60).Invoke(null, null);

    private static string Figures(GameMemory m) => Convert.ToHexString(m.g_ram.Skip(0xD00).Take(0x40).ToArray()) + " " + Convert.ToHexString(m.g_ram.Skip(0xDD0).Take(0x10).ToArray()) + $" Link {m.link_x_coord},{m.link_y_coord}";

    // Triforges Optionen von Spielstand 1 als Kennzahl; change legt vorher eine um, damit man einen Wechsel auf die Vorgaben saehe
    private static string Options(bool change)
    {
        const System.Reflection.BindingFlags all = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        object of = Any("SettingsStore").GetMethods(all).First(x => x.Name == "FileOptions" && x.GetParameters().Length == 1).Invoke(null, new object[] { 1 });
        var flags = of.GetType().GetProperties(all).Where(p => p.PropertyType == typeof(bool) && p.CanWrite && p.CanRead && p.GetIndexParameters().Length == 0 && p.Name != "NotPlayed").ToArray();
        if (change) flags[0].SetValue(of, !(bool)flags[0].GetValue(of));
        return string.Concat(flags.Select(p => (bool)p.GetValue(of) ? '1' : '0'));
    }
    private static readonly Dictionary<string, Type> s_types = new();
    private static Type Any(string name) => s_types.TryGetValue(name, out var known) ? known : s_types[name] = AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name.StartsWith("Triforge")).SelectMany(a => a.GetTypes()).First(t => t.Name == name);

    // --GBA_D=tempo : derselbe Text mit jeder Geschwindigkeit, zweimal mit einem Druck auf A nach 20 Bildern
    private Message _line;
    private int _which = -1, _shown, _till;
    private void Speeds(GameMemory m)
    {
        if (_line == null)
        {
            // ein Text des Spiels ohne eigenen Befehl fuer die Geschwindigkeit
            _line = Enumerable.Range(0x20, 300).Select(i => Game.Texts.Find((MessageId)i)).First(t => t?.Text is { Length: > 60 and < 110 } x && x.Contains("[3]") && !System.Text.RegularExpressions.Regex.IsMatch(x, "Speed|Wait|Choose|Scroll|Name|Sound|Selchg|Window|Number"));
            ctx.Log($"TEMPO Text {(int)_line.Id:X}: {_line.Text}; mit Speed beginnen {Enumerable.Range(0, 390).Count(i => Game.Texts.Find((MessageId)i)?.Text?.Contains("[Speed") == true)} von 390");
            Game.Events.Input.Read.Subscribe(e => { if (_shown > 0) e.Held = s_speeds[_which].Early && _shown is 20 or 21 || _shown > 0 && _till > 0 && _shown > _till + 30 && _shown % 8 < 2 ? Buttons.A : Buttons.None; });
            Game.Events.Frame.Ended.Subscribe(e =>
            {
                var m = Game.Memory;
                if (m.main_module_index != 14 || _which < 0) { _shown = 0; return; }
                _shown++;
                if (m.dialogue_msg_read_pos != _read) (_read, _last) = (m.dialogue_msg_read_pos, _shown);
                if (_till == 0 && _shown - _last > 24) { _till = _last; ctx.Log($"TEMPO {s_speeds[_which].Name}: {_last} Bilder, {_read} Zeichen, Wert {m.vwf_line_speed}"); }
            });
        }
        if (_frames % 30 != 0) return;
        if (++_which == s_speeds.Length) { Finish(); return; }
        if (_which > s_speeds.Length) return;
        (_read, _last, _till) = (-1, 0, 0);
        ctx.Settings.Set("TextSpeed", s_speeds[_which].Pace >= 0);
        if (s_speeds[_which].Pace >= 0) ctx.Settings.Set("TextPace", s_speeds[_which].Pace);
        Game.Texts.Show(_line.Id);
    }
    private static readonly (string Name, int Pace, bool Early)[] s_speeds = { ("aus", -1, false), ("aus, A nach 20", -1, true), ("langsam", 0, false), ("langsam, A nach 20", 0, true), ("langsam danach", 0, false), ("normal", 1, false), ("normal, A nach 20", 1, true), ("schnell", 2, false), ("aus danach", -1, false) };

    // wo Steine ueber Portalen liegen und wo etwas in den Baeumen steckt
    private void Lists()
    {
        for (int a = 0; a < 128; a++)
            foreach (var s in Game.World.Secrets.Get((AreaId)a).Where(s => s.What == SecretKind.Warp)) ctx.Log($"LISTE Portal {a:X2}: {s.X},{s.Y}");
        byte[] offs = Game.Data.Assets.Get("kOverworldSpriteOffs"), data = Game.Data.Assets.Get("kOverworldSprites");
        for (int i = 0; i < offs.Length / 2; i++)
        {
            string found = "";
            for (int at = offs[i * 2] | offs[i * 2 + 1] << 8; at + 2 < data.Length && data[at] != 0xFF; at += 3) if (data[at + 2] >= 0xD8 && data[at + 2] < 0xE7) found += $" {data[at + 2]:X2}@{data[at + 1]},{data[at]}";
            if (found != "") ctx.Log($"LISTE Baum {i:X3}:{found}");
        }
    }

    private int Pond(GameMemory m) => Enumerable.Range(0, 16).FirstOrDefault(k => m.Get_sprite_type(k) == 0x72 && m.Get_sprite_state(k) != 0 && m.Get_sprite_A(k) == 0 && m.Get_sprite_B(k) == 0, -1);

    // zweimal wuenschen, ohne das Gespraech: die Fee steht gleich in dem Zustand, in dem sie ihr Lied anfordert
    private void Wish(GameMemory m)
    {
        // ohne Triforges "Bug fixes" (4096), denn mit ihnen macht das Spiel es schon selbst richtig; zweimal mit unserem Schalter, dann einmal ohne
        if (_frames is 50 or 190 or 330 && AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Triforge.Game")?.GetType("Triforge.ZeldaGame.ZeldaRtl")?
            .GetField("g_wanted_zelda_features", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic) is { } wanted)
            wanted.SetValue(null, Convert.ChangeType(Convert.ToInt64(wanted.GetValue(null)) & ~4096L, wanted.FieldType));
        int k = Pond(m);
        if (_frames is 90 or 230 or 370) ctx.Log($"WUNSCH 30 Bilder danach: zuletzt verlangt {(int)Game.Sound.LastMusic:X2}, laeuft {m.music_unk1:X2}");
        if (_frames == 420) ctx.Log("TEST D FERTIG");
        if (k < 0 || _frames is not (60 or 200 or 340)) return;
        ctx.Settings.Set("WishMusic", _frames < 300);
        m.Set_sprite_ai_state(k, (byte)(Game.World.Room == (RoomId)0x115 ? 5 : 3));
        m.Set_sprite_delay_main(k, 10);
        ctx.Log($"WUNSCH {_frames / 140 + 1}, Schalter {(_frames < 300 ? "an" : "aus")}: Lied zuletzt {m.last_music_control:X2}, laeuft {m.music_unk1:X2}");
    }

    private void Portal(GameMemory m)
    {
        int area = m.overworld_screen_index;
        m.Set_save_ow_event_info(area, (byte)(m.Get_save_ow_event_info(area) | 2));
        var s = Game.World.Secrets.Get((AreaId)area).First(x => x.What == SecretKind.Warp);
        var lift = Inner.Method("Overworld", "Overworld_LiftingSmallObj", 4);
        var point = lift.GetParameters()[3].ParameterType;
        ctx.Log($"PORTAL hebt den Stein bei {s.X},{s.Y} in {area:X2}");
        object[] args = [0, s.Y * 64 + s.X << 1, 0xDC7, null];
        for (int i = 0; i < 3; i++) args[i] = Convert.ChangeType(args[i], lift.GetParameters()[i].ParameterType);
        args[3] = Activator.CreateInstance(point);
        lift.Invoke(null, args);
    }

    private int _since;
    private void Hole(GameMemory m)
    {
        if (++_since is var _ && _since is not (60 or 200 or 340 or 480 or 620)) return;
        if (_since == 620) { Finish(); return; }
        ctx.Settings.Set("HoleSound", _since < 300);
        ctx.Log($"== HoleSound {_since < 300}");
        // ein Loch im Bild, sechs Kacheln ueber Link: Ausserhalb des Bilds liest das Spiel keine Kacheln
        int at = (((m.link_y_coord & 511) >> 3) - 6 << 6) + ((m.link_x_coord & 511) >> 3) - 1;
        for (int i = 0; i < 16; i++) { m.Set_dung_bg2_attr_table(at + (i & 3) + (i >> 2) * 64, 0x20); m.Set_dung_bg1_attr_table(at + (i & 3) + (i >> 2) * 64, 0x20); }
        Game.Effects.PlaceBomb();
        int x = (m.link_x_coord & ~511) + (at & 63) * 8 + 16, y = (m.link_y_coord & ~511) + (at >> 6) * 8 + 16;
        for (int i = 0; i < 10; i++) if (m.Get_ancilla_type(i) == 7) { m.Set_ancilla_x_lo(i, (byte)x); m.Set_ancilla_x_hi(i, (byte)(x >> 8)); m.Set_ancilla_y_lo(i, (byte)y); m.Set_ancilla_y_hi(i, (byte)(y >> 8)); }
        ctx.Log($"LOCH Kachel {at:X3}, Punkt {x},{y}, stellt hin: " + string.Join(" ", Enumerable.Range(0, 10).Select(i => $"{m.Get_ancilla_type(i):X2}")));
        if (_since is 200 or 480) for (int i = 0; i < 10; i++) if (m.Get_ancilla_type(i) == 7) m.Set_ancilla_type(i, 0x2C);
    }

    // --GBA_D=orte=18-29-28-22 : vor Agahnims Fall der Reihe nach in diese Gebiete (hexadezimal), und was dort laeuft
    private int _stop, _calm;
    private bool _second;
    private void Places(GameMemory m)
    {
        // erster Ort: hinstellen; danach zu Fuss ueber den Rand (d, r, u, l und das Gebiet), denn nur dort liest das Spiel seine Liste. Link geht durch Waende (7E037F)
        var all = Of("orte").Split('-');
        if (_go == 0 && _stop == 0)
        {
            Game.Events.Input.Read.Subscribe(e => { if (_go != 0) e.Held = _go; });
            Inner.Method("Overworld", "Overworld_SetSongList", 0)?.Invoke(null, null);      // der Testspielstand hat die Liste fuer einen spaeteren Abschnitt
            foreach (string name in new[] { "MusicLibrary", "MusicSouth", "MusicSmithy" }) ctx.Settings.Set(name, !_second);
        }
        m.g_ram[0x37F] = 1;
        int there = _stop == 0 ? -1 : Convert.ToInt32(all[_stop - 1][^2..], 16);
        if (_stop > 0 && m.overworld_screen_index == there) _go = Buttons.None;
        if (_stop > 0 && (m.overworld_screen_index != there || m.main_module_index != 9 || m.submodule_index != 0)) { _calm = 0; return; }
        if (_stop > 0 && ++_calm != 90) return;
        if (_stop > 0) ctx.Log($"ORTSLIED Gebiet {m.overworld_screen_index:X2}: {(int)Game.Sound.LastMusic:X2}, Liste {m.Get_overworld_music(there):X2}, Schalter {(_second ? "aus" : "an")}, Stufe {m.sram_progress_indicator}");
        if (_stop == all.Length)
        {
            (_stop, _go, m.g_ram[0x37F]) = (0, Buttons.None, 0);
            if (_second) { Finish(); return; }
            _second = true;
            return;
        }
        string next = all[_stop++];
        _calm = 0;
        if (next.Length == 2) Game.World.ModWorlds.Warp(null, Convert.ToInt32(next, 16), 16, 24);
        else _go = next[0] switch { 'd' => Buttons.Down, 'u' => Buttons.Up, 'l' => Buttons.Left, _ => Buttons.Right };
    }
    private Buttons _go;

    // ein Herz im Baum vor Link: Merker E heisst "steckt noch drin"
    private void Tree(GameMemory m)
    {
        ctx.Log($"BAUM Link {m.link_x_coord},{m.link_y_coord}, Figuren mit E: " + string.Join(" ", Enumerable.Range(0, 16).Where(i => m.Get_sprite_state(i) != 0).Select(i => $"{m.Get_sprite_type(i):X2}/{m.Get_sprite_E(i)}@{m.sprite_x_lo[i] | m.sprite_x_hi[i] << 8},{m.sprite_y_lo[i] | m.sprite_y_hi[i] << 8}")));
    }
}
