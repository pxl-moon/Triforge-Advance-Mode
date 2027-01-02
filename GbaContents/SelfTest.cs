using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Nur fuer Testlaeufe. --GBA_TEST=Teil[,x,y]: Link dorthin (16-Pixel-Kachel). --GBA_TOUR=88,78,79b,...: Link laeuft selbst
/// mit gedrueckten Tasten von Teil zu Teil. --GBA_ROMS=Ordner: Pruefzahlen der Palast-Raeume jeder Fassung.
/// </summary>
internal sealed class SelfTest
{
    private readonly GbaContentsMod _mod;
    private readonly ModContext _ctx;
    private string[] _tour = Array.Empty<string>();
    private int _step, _since, _playing, _good, _bad, _stuck, _map, _slope;
    private int _struck;
    private Buttons _hold;
    private List<(int X, int Y)> _path = new();
    private string _last = "", _values;

    public SelfTest(GbaContentsMod mod, ModContext ctx) => (_mod, _ctx, s_ctx) = (mod, ctx, ctx);

    // der Teststand hat keinen Namen: "Link" in alle drei Plaetze (03D9), wie das Spiel ihn liest
    private static void NameLink()
    {
        var env = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Triforge.ZeldaGame.ZeldaRtl")).First(t => t != null).GetField("Env").GetValue(null);
        var sram = (byte[])env.GetType().GetField("sram").GetValue(env);
        for (int file = 0; file < 3; file++) for (int i = 0; i < 6; i++) sram[0x3D9 + file * 0x500 + 2 * i] = new byte[] { 0x0B, 0x42, 0x47, 0x44, 0xA9, 0xA9 }[i];
    }

    public void Start()
    {
        if (Game.Launch.Has("GBA_ROMS"))
            foreach (var path in Directory.GetFiles(Game.Launch.Get("GBA_ROMS"), "*.gba"))
            {
                var rom = GbaRom.Open(File.ReadAllBytes(path), out var why);
                _ctx.Log($"TEST {System.IO.Path.GetFileName(path)}: {rom?.Region ?? why()}");
                if (rom == null) continue;
                foreach (string l in new[] { "en", "fr", "de", "es", "it" })
                    foreach (int n in new[] { 0x1A7, 254, 256, 422 })
                        if (rom.Exact(n, l) is { } said)
                            _ctx.Log($"TEXT {l} {n}: breiteste Zeile {System.Text.RegularExpressions.Regex.Split(said, @"\[(?:2|3|Scroll|Waitkey|Choose)\]").Max(z => Game.Texts.Picture(z.Replace("[Name]", "MMMMMM"), 0xFFFFFFFF).Width)} {said}");
                _ctx.Log("TEST " + string.Join(" ", Palace.Parts.Select(p => p.Room).Distinct().Order().Select(n =>
                {
                    var x = rom.Read(n, maps => Palace.Change(n, maps, rom.Map), n == 0xDD, n == 0xBD);
                    uint h = 17;                                    // eigene Pruefzahl: in jedem Lauf dieselbe
                    foreach (uint c in x.Ground.Concat(x.Above).Concat(x.Low ?? Array.Empty<uint>()).Concat(x.Kinds.Select(k => (uint)k)).Concat(x.Moving.SelectMany(m => m.Frames))) h = h * 31 + c;
                    return $"{n:X2}={h:X8}{(rom.PitsHurt(n) ? "g" : "")}";
                })));
            }
        // --GBA_EILE=8: Zeitraffer wie mit Triforges Turbotaste, dieselben Spielbilder in kuerzerer Zeit
        if (Game.Launch.Has("GBA_EILE")) try
        {
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            Type Find(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(b => b.GetTypes().FirstOrDefault(x => x.Name == name)).First(x => x != null);
            var config = Find("Config").GetFields(any).First(f => f.Name == "Instance").GetValue(null);
            var speed = config.GetType().GetField("TurboSpeed", any); speed.SetValue(config, Convert.ChangeType(int.Parse(Game.Launch.Get("GBA_EILE")), speed.FieldType));
            Find("InputBindings").GetField("<TurboKept>k__BackingField", any).SetValue(null, true);
        }
        catch (Exception e) { _ctx.Log("EILE geht nicht: " + e.Message); }
        // --GBA_TITELNACH=300: so viele Bilder nach dem Beginn der Liste zurueck zum Titel, als haette der Spieler das Ende weggedrueckt; s300: aus dem laufenden Spiel
        if (Game.Launch.Has("GBA_TITELNACH"))
        {
            bool play = Game.Launch.Get("GBA_TITELNACH")[0] == 's';
            int left = int.Parse(Game.Launch.Get("GBA_TITELNACH").TrimStart('s'));
            Game.Events.Frame.Ended.Subscribe(e =>
            {
                if (left < 0 || !(play ? Game.World.IsPlaying : Game.Memory.main_module_index == 0x1A && Game.Memory.submodule_index >= 32) || left-- > 0) return;
                _ctx.Log($"TITELNACH: zum Titel, zuletzt Stueck {(int)Game.Sound.LastMusic:X2}");
                Game.Ui.Title.Show();
            });
        }
        if (Game.Launch.Has("GBA_PAKET")) Packs(Game.Launch.Get("GBA_PAKET"));
        if (Game.Launch.Has("GBA_AREA"))          // Kacheln der Pyramide
            for (int y = 0; y < 64; y++) _ctx.Log($"KACHEL {y:00} " + string.Join(" ", Enumerable.Range(0, 64).Select(x => Game.World.Areas[(AreaId)0x5B].Tile(x, y).ToString("X3"))));
        // --GBA_TUERLOG=1: die letzten Bilder vor und die ersten nach jedem Raumwechsel, mit allem, wonach das Spiel entscheidet, ob Link den Raum verlaesst
        if (Game.Launch.Has("GBA_TUERLOG"))
        {
            var last = new Queue<string>(); int after = 0;
            Game.Events.Frame.Ended.Subscribe(e =>
            {
                var m = Game.Memory;
                string now = $"{e.Frame} Raum {(Game.World.Room is { } at ? (int)at : 0):X} M{m.main_module_index:X}/{m.submodule_index:X} Link {m.link_x_coord:X4},{m.link_y_coord:X4} vorher {m.link_x_coord_safe_return_hi:X2},{m.link_y_coord_safe_return_hi:X2} Rahmen {m.is_standing_in_doorway} Richtung {m.link_direction_last} rennt {m.link_is_running} Zustand {m.link_player_handler_state:X} Hilfe {m.link_auxiliary_state} Tempo {(sbyte)m.link_x_vel},{(sbyte)m.link_y_vel} geht {_mod.Arrival.Walking} Kamera {m.BG2HOFS_copy2:X4},{m.BG2VOFS_copy2:X4}";
                if (after > 0) { after--; _ctx.Log("TUER + " + now); }
                last.Enqueue(now); if (last.Count > 3) last.Dequeue();
            });
            Game.Events.World.RoomEntered.Subscribe(e => { foreach (var l in last) _ctx.Log("TUER - " + l); last.Clear(); after = 24; });
        }
        if (Game.Launch.Has("GBA_TOUR")) _tour = Game.Launch.Get("GBA_TOUR").Split(',');
        // wie ein echter Spieler: die Tasten kommen vor allem anderen an und bleiben auch auf dem Weg durch eine Tuer gedrueckt
        Game.Events.Input.Read.Subscribe(e => { if ((_tour.Length > 0 || Game.Launch.Has("GBA_HOLD") || Game.Launch.Has("GBA_LAUF") || Game.Launch.Has("GBA_TASTEN") || Game.Launch.Has("GBA_RAETSEL") || Game.Launch.Has("GBA_SCHLEIM") || Game.Launch.Has("GBA_SCHWERT")) && _playing > 60 && Game.Memory.main_module_index > 5) e.Held = _mod.Plate.Waits && !Game.Launch.Has("GBA_LAUF") ? Buttons.A : Game.Memory.main_module_index == 14 && (Game.Launch.Has("GBA_RAETSEL") || Game.Launch.Has("GBA_GANON") || Game.Launch.Has("GBA_TASTE")) ? (Game.Launch.Get("GBA_TASTE") == "2" ? Game.Memory.frame_counter % 64 < 4 ? Buttons.A : Game.Memory.frame_counter % 16 is > 7 and < 12 ? Buttons.Down : 0 : Game.Memory.frame_counter % 16 < 4 ? Buttons.A : 0) : _hold; }, HandlerOrder.First);
        // --GBA_DREH=1: jedes Bild, in dem Link schlaegt oder zurueckspringt, mit seiner Blickrichtung (Fund des Nutzers beim Helmasaurus)
        if (Game.Launch.Has("GBA_DREH")) Game.Events.Frame.Ended.Subscribe(e =>
        {
            var m = Game.Memory;
            if (m.button_b_frames != 0 || m.link_incapacitated_timer != 0 || m.link_auxiliary_state != 0)
                _ctx.Log($"DREH {e.Frame} schaut {m.link_direction_facing} zuletzt {m.link_direction_last} fest {m.link_cant_change_direction} Zustand {m.link_player_handler_state}/{m.link_auxiliary_state} Stoss {m.link_incapacitated_timer} Hieb {m.button_b_frames}/{m.button_mask_b_y:X} rennt {m.link_is_running} Steuerkreuz {m.joypad1H_last & 15}");
        });
        Game.Events.Frame.Ended.Subscribe(e => Frame(e.Frame));
    }

    // --GBA_PAKET=Ordner: jede ROM darin wie ein Spieler auswaehlen, dann ihr Paket von der Festplatte gegen die ROM selbst vergleichen
    private void Packs(string folder)
    {
        string first = _mod.Pack?.Sha1, spare = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "gba-paket-test");
        foreach (var path in Directory.GetFiles(folder, "*.gba"))
        {
            var file = File.ReadAllBytes(path);
            if (!_mod.Choose(file)) { _ctx.Log($"TEST PAKET {System.IO.Path.GetFileName(path)[..30]}: {_mod.Status.Replace("\n", " / ")}"); continue; }
            var laps = System.Diagnostics.Stopwatch.StartNew();
            var disk = GbaPack.Open(_mod.Roms, _mod.Pack.Sha1);
            var rom = GbaPack.Add(spare, file, out _);
            int good = 0, bad = 0;
            void Same(string what, System.Collections.IEnumerable a, System.Collections.IEnumerable b)
            {
                if (a == null && b == null || a != null && b != null && a.Cast<object>().SequenceEqual(b.Cast<object>())) good++;
                else { bad++; _ctx.LogWarning($"PAKET anders: {what}"); }
            }
            foreach (int n in Palace.Parts.Select(p => p.Room).Distinct())
            {
                var (a, b) = (disk.Room(n, false), rom.Room(n, false));
                foreach (var (x, y, state) in new[] { (a.Read, b.Read, "a"), (a.Other, b.Other, "b") })
                {
                    Same($"{n:X2}{state} Boden", x.Ground, y.Ground); Same($"{n:X2}{state} oben", x.Above, y.Above); Same($"{n:X2}{state} Arten", x.Kinds, y.Kinds);
                    Same($"{n:X2}{state} unten", x.Low, y.Low); Same($"{n:X2}{state} Arten unten", x.LowKinds, y.LowKinds);
                    Same($"{n:X2}{state} Bewegtes", x.Moving.SelectMany(m => m.Frames.Append((uint)(m.X << 16 | m.Y << 8 | m.Width << 1 | (m.Above ? 1 : 0)))), y.Moving.SelectMany(m => m.Frames.Append((uint)(m.X << 16 | m.Y << 8 | m.Width << 1 | (m.Above ? 1 : 0)))));
                    Same($"{n:X2}{state} Flammen", x.Flames, y.Flames); Same($"{n:X2}{state} Warps", x.Warps, y.Warps);
                }
                Same($"{n:X2} Kruege", a.Pots, b.Pots); Same($"{n:X2} Figuren", disk.Figures(n), rom.Figures(n)); Same($"{n:X2} Satz", disk.FigureSet(n).Sheets, rom.FigureSet(n).Sheets);
            }
            foreach (var (what, picture) in new (string, Func<GbaPack, ModImage>)[] { ("Schleim", p => p.LikeLike(false)), ("Sockel", p => p.PedestalSwords()), ("gehalten", p => p.HeldSwords()), ("fliegend", p => p.FlyingSwords()), ("Onkel", p => p.Uncle()), ("Holzfaeller", p => p.Lumberjack()), ("Korb", p => p.Basket()), ("Statuen", p => p.Statues()), ("Korbfeld", p => p.MenuBasket()), ("Korbrahmen", p => p.MenuBasketFrame()) })
                Same(what, picture(disk).GetPixels(), picture(rom).GetPixels());
            for (int i = 0; i < 80; i++) Same($"Link {i}", disk.EvilLink(i % 5, FourLinks.AllPoses, i / 20 + 1, i / 5 % 4).GetPixels(), rom.EvilLink(i % 5, FourLinks.AllPoses, i / 20 + 1, i / 5 % 4).GetPixels());
            Same("Link-Statue", disk.StatueLink(), rom.StatueLink()); Same("Schwert", disk.OwnSword(), rom.OwnSword());
            foreach (int n in new[] { 0x1A7, 254, 256, 416, 422 }.Concat(Enumerable.Range(421, 34))) { Same($"Text {n}", disk.Exact(n, "de"), rom.Exact(n, "de")); Same($"Titel {n}", disk.Title(n, "de"), rom.Title(n, "de")); }
            Same("Graben", disk.DigPictures(), rom.DigPictures()); Same("Grabfelder", disk.SoftFields(), rom.SoftFields()); Same("Ladenraum", disk.ShopRoom(), rom.ShopRoom());
            foreach (int a in new[] { 0x58, 0x5A }) { Same($"Karte {a:X2}", disk.AreaMap(a), rom.AreaMap(a)); Same($"Draussen {a:X2}", disk.AreaFigures(a), rom.AreaFigures(a)); }
            Same("Ziffern", disk.Digits().SelectMany(d => d), rom.Digits().SelectMany(d => d)); Same("Farben", disk.FigureColors().Dark, rom.FigureColors().Dark);
            _ctx.Log($"TEST PAKET {_mod.Pack.Region}: {good} Teile gleich, {bad} anders, Toene {string.Join(" ", Tones.Files.Select(f => new FileInfo(disk.Sound(f)).Length))}");
        }
        if (first != null) _mod.Switch(first);
        _ctx.Log("TEST PAKET FERTIG, wieder " + _mod.Status);
    }

    private ToneTest _tones;
    private void Frame(long frame)
    {
        if (Game.Launch.Has("GBA_TOENE")) { if (Game.World.IsPlaying && ++_playing > 120) (_tones ??= new ToneTest(_mod, _ctx, Game.Launch.Get("GBA_TOENE"))).Frame(); return; }
        // ein neuer Spielstand steht im Prolog: es regnet, und das HD-Licht ist ueberall truebe. Also immer nach dem Prolog testen (--GBA_PROLOG=1: davor)
        if (!Game.Launch.Has("GBA_PROLOG") && Game.Memory.main_module_index is >= 5 and < 20 && Game.Memory.sram_progress_indicator < 3) { Game.Memory.sram_progress_indicator = 3; _ctx.Log("TEST Spielstand nach dem Prolog"); }
        var here = _mod.Here;
        string name = here?.Part.Name ?? (Game.World.IsPlaying && !Game.World.IsIndoors ? $"draussen" : "?");
        if (name != _last) { _ctx.Log($"TEST {frame} jetzt in {name} {Spot()}"); _last = name; }
        if (Game.Launch.Has("GBA_BLICK") && frame % 1 == 0 && (Game.Memory.main_module_index != 7 || Game.Memory.submodule_index != 0 || _look > 0)) { if (Game.Memory.submodule_index != 0) _look = 12; else _look--; _ctx.Log($"BLICK {frame} M{Game.Memory.main_module_index:X}/{Game.Memory.submodule_index:X} schaut {Game.Memory.link_direction_facing} Ort {Game.Link.X & 511},{Game.Link.Y & 511} Taste {Game.Memory.joypad1H_last:X2} halte {_hold} Raum {Game.Memory.dungeon_room_index:X}"); }
        // ein Spieler haelt das Steuerkreuz durch die Tuer hindurch fest, auch waehrend sich das Bild schliesst und oeffnet
        var kept = _hold & (Buttons.Up | Buttons.Down | Buttons.Left | Buttons.Right);
        _hold = 0;
        if (Game.Launch.Has("GBA_TASTEN") && (Game.Memory.main_module_index is 7 or 9 or 14) && Keys()) return;
        if (Game.Launch.Get("GBA_KARTE") == "Laden" && Game.Memory.main_module_index == 14) { if (++_map % 40 == 39) Slot(1); return; }       // aus einem Menue mit dem gesicherten Augenblick weiter
        if (Game.Launch.Has("GBA_KARTE") && Game.Memory.main_module_index == 14) { _hold = Game.Launch.Get("GBA_KARTE") is { } key && key != "1" ? (++_map % 70 > 65 ? Enum.Parse<Buttons>(key) : 0) : ++_map % 200 > 194 ? Buttons.X : 0; return; }       // Testschalter: die Karte nach einer Weile wieder zu, oder mit der genannten Taste
        if (!Game.World.IsPlaying && !(_story && Game.Memory.main_module_index == 14)) { if (Game.Memory.main_module_index is 6 or 7) _hold = kept; return; }        // 14: Textfeld
        if (_tour.Length > 0 && _mod.Arrival.Walking) { _hold = kept; return; }
        if (Game.Launch.Has("GBA_STORY") && frame < 540) return;          // immer gleicher Zeitpunkt, damit die Bilder treffen
        if (++_playing == 60 && (!Game.Launch.Has("GBA_LAUF") && !Game.Launch.Has("GBA_TUERLOG") || Game.Launch.Has("GBA_TEST") || Game.Launch.Has("GBA_TOUR"))) Begin(frame);
        // --GBA_RASTER=1: die Kachelarten des Raums (beide Haelften des Bodens), 64 x 64
        if (_playing == 150 && Game.Launch.Has("GBA_RASTER")) for (int y = 0; y < 64; y++) _ctx.Log($"RASTER {y:00} " + string.Join(" ", Enumerable.Range(0, 64).Select(x => Game.Memory.Get_dung_bg2_attr_table(y * 64 + x).ToString("X2"))));
        // --GBA_SETZ=60:F34C=3;200:F360=99: so viele Bilder nach Spielbeginn diese Stellen im Speicher setzen. --GBA_ZEIGE=F34C,202: diese Stellen ins Protokoll, sooft sich eine aendert
        foreach (var put in (Game.Launch.Get("GBA_SETZ") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Split(':', '=')).Where(s => int.Parse(s[0]) == _playing)) Game.Memory.SetByte(Convert.ToInt32(put[1], 16), Convert.ToByte(put[2], 16));
        // --GBA_KACHELN=7: alle Kacheln der Figuren in dieser Farbreihe oben links im Bild (erst 000, rechts daneben 100); --GBA_TEILE=300: was das Spiel in diesem Bild zeichnet
        if (Game.Launch.Has("GBA_KACHELN") && _playing > 0)
            for (int t = 0; t < 512; t++) Game.Graphics.DrawScreen(Game.Graphics.SpriteChars(t, 8, int.Parse(Game.Launch.Get("GBA_KACHELN")), false), 0, (t >> 8) * 130 + t % 16 * 8, 30 + (t & 255) / 16 * 8, 3);
        if (Game.Launch.Has("GBA_TEILE") && Game.Launch.Get("GBA_TEILE").Split(',').Contains(_playing.ToString()))
            _ctx.Log("TEILE " + string.Join(" ", Game.Graphics.GamePieces.ToArray().Select(p => $"{p.Tile & 0x1FF:X3}/{p.Size}p{p.Palette}@{p.X},{p.Y}")));
        // --GBA_RAEUME=erster-letzter (hex): die Bauplaene dieser Raeume ins Protokoll
        if (Game.Launch.Has("GBA_RAEUME") && _playing == 1)
        {
            var ends = Game.Launch.Get("GBA_RAEUME").Split('-').Select(v => Convert.ToInt32(v, 16)).ToArray();
            for (int r = ends[0]; r <= ends[^1]; r++)
            {
                var d = Game.World.Rooms[(RoomId)r].Definition;
                _ctx.Log($"RAUM {r:X} Wand {d.Layout} Boden {d.Floor1},{d.Floor2} Kacheln {d.TileSet} Farben {d.Palette} Figuren {d.SpriteGraphics} Bg {d.Background} | " + string.Join(" / ", d.Objects.Select((l, i) => string.Join(" ", l.Select(o => $"{o.B0:X2}{o.B1:X2}{o.B2:X2}:{(o.StretchableId?.ToString() ?? o.SingleId?.ToString() ?? o.SpecialId?.ToString())}@{o.X},{o.Y}+{o.SizeX},{o.SizeY}")) + " Tueren " + string.Join(" ", d.Doors[i].Select(t => $"{t.Side}{t.Position}{t.DoorType}")))));
            }
        }
        // --GBA_MARKE=Name:1;...: Merkzeichen des Spielstands setzen, sobald es losgeht
        if (Game.Launch.Has("GBA_MARKE") && _playing == 1)
            foreach (var mark in Game.Launch.Get("GBA_MARKE").Split(';')) _ctx.FileData.Set(mark.Split(':')[0], int.Parse(mark.Split(':')[1]));
        if (Game.Launch.Has("GBA_ZEIGE"))
        {
            string values = string.Join(" ", Game.Launch.Get("GBA_ZEIGE").Split(',').Select(a => $"{a}={Game.Memory.Byte(Convert.ToInt32(a, 16)):X2}")) + $" Mod-Gegenstand {Game.Items.Mods.Equipped?.Id ?? "-"}, hat {string.Join("+", Game.Items.Mods.Owned.Select(i => i.Id))}";
            if (values != _values) _ctx.Log($"ZEIGE {_playing} ({frame}) {_values = values}");
        }
        if (_playing == 1 && Game.Launch.Has("GBA_BESIEGT")) foreach (var boss in Palace.BossRooms) _mod.Bosses.Beat(boss);       // alle Bosse schon besiegt
        // --GBA_FERTIG=1: ein Spielstand, in dem alle Bosse des Spiels besiegt sind (Merker wie im Spielstand des Nutzers)
        if (_playing == 1 && Game.Launch.Has("GBA_FERTIG")) foreach (int r in new[] { 0xC8, 0x33, 7, 0x5A, 6, 0x29, 0xAC, 0xDE, 0x90, 0xA4, 0xD, 0x20 }) Game.Memory.Set_save_dung_info(r, (ushort)(Game.Memory.Get_save_dung_info(r) | 0x080F));
        if (_playing < 90) return;
        // --GBA_LICHTWECHSEL=300:Display.Brightness=60,400:Effects.Lights=false   Einstellungen im laufenden Spiel aendern, wie im Menue
        foreach (var turn in (Game.Launch.Get("GBA_LICHTWECHSEL") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
            if (int.Parse(turn.Split(':')[0]) == _playing) { var way = turn.Split(':')[1].Split('.', '='); _ctx.Log($"LICHTWECHSEL {turn} Bild {frame}: {PictureSettings.Set(way[0], way[1], way[2])}"); }
        if (Game.Launch.Has("GBA_STIMMEN")) Voices(frame);
        if (_playing % 15 == 0) _ctx.Log($"ORT {frame} {name} {Spot()}");
        if (Game.Launch.Has("GBA_LICHTWECHSEL") && _playing % 10 == 0)
        {
            var g = Game.Memory;
            _ctx.Log($"LICHT {frame} {name} TM {g.TM_copy:X} TS {g.TS_copy:X} WSEL {g.CGWSEL_copy:X} ADSUB {g.CGADSUB_copy:X} FARBE {g.COLDATA_copy0:X} {g.COLDATA_copy1:X} {g.COLDATA_copy2:X} PLUS {g.overworld_fixed_color_plusminus:X} AUS {g.dung_want_lights_out} DUNKEL {g.hdr_dungeon_dark_with_lantern} TMW {g.TMW_copy:X}");
        }
        if (_tour.Length > 0 && !_story && Game.Launch.Has("GBA_STORY") && name == "draussen") _story = true;
        if (_story) { Story(frame, name); return; }
        if (_tour.Length > 0) Walk(frame, here, name);
        // --GBA_RUHE=1: draussen verschwinden alle Figuren. --GBA_GESTOHLEN=2|3: als haette der Raubschleim diesen Schild gestohlen
        if (Game.Launch.Has("GBA_RUHE") && !Game.World.IsIndoors) foreach (var s in Game.Actors.OfType<Sprite>().Where(s => s.Exists && (int)s.GameType is < 0xD8 or > 0xE2).ToArray()) s.Remove();
        if (Game.Launch.Has("GBA_GESTOHLEN") && _playing > 61) { Game.Memory.link_shield_type = 0; _mod.LoseShield(int.Parse(Game.Launch.Get("GBA_GESTOHLEN"))); }
        // --GBA_KOENIG=60: der Helmasaurus-Koenig mit diesem Leben (hex), immer genau ueber Link
        if (Game.Launch.Has("GBA_KOENIG") && Game.Actors.OfType<Sprite>().FirstOrDefault(s => s.Exists && (int)s.GameType == 0x92) is { } helma)
        {
            if (_playing == 100) helma.Health = Convert.ToInt32(Game.Launch.Get("GBA_KOENIG").TrimEnd('+'), 16);
            helma.X = Game.Link.X; if (helma.Timer3 == 0x38 && Game.Launch.Get("GBA_KOENIG").EndsWith('+')) helma.HitFlash = Game.Memory.damage_type_determiner = 0x20;       // +: aufblitzen, sobald er etwas ausspuckt
            if (_playing % 10 == 0 || helma.Timer3 == 0x38 || helma.HitFlash > 0) _ctx.Log($"KOENIG {frame} Leben {helma.Health:X} Zustand {helma.AiState} Maul {helma.Timer3:X} Blitz {helma.HitFlash:X}");
        }
        if (Game.Launch.Has("GBA_SCHLEIM")) Slime(frame);
        if (Game.Launch.Has("GBA_RAETSEL")) Riddle(frame, here);
        if (Game.Launch.Has("GBA_TODBILD")) Snap();
        if (Game.Launch.Has("GBA_SCHWERT")) Pull(frame, here);
        if (Game.Launch.Has("GBA_FIGUREN") && _playing % 60 == 0)
            _ctx.Log($"FIGUREN {frame} {name}: " + string.Join(" ", Game.Actors.OfType<Sprite>().Where(s => s.Exists).Select(s => $"{s.Name}@{s.X & 511},{s.Y & 511}/{s.Floor} L{s.Health}")));
        // --GBA_NEU=Bild: der Kampf beginnt neu wie nach einem geladenen Spielstand. --GBA_RAUS=Bild: mitten darin nach Hause
        if (Game.Launch.Has("GBA_NEU") && _playing == int.Parse(Game.Launch.Get("GBA_NEU"))) _mod.Restart();
        if (Game.Launch.Has("GBA_RAUS") && _playing >= int.Parse(Game.Launch.Get("GBA_RAUS")))
        {
            int gone = _playing - int.Parse(Game.Launch.Get("GBA_RAUS"));
            if (gone == 0) { _ctx.Log($"RAUS festgehalten {Game.Memory.flag_is_link_immobilized}"); Game.World.Rooms.Enter((RoomId)0x104, 24, 27); }
            if (gone is > 120 and < 160) _hold = Buttons.Left;
            if (gone is 120 or 170) _ctx.Log($"RAUS {gone}: festgehalten {Game.Memory.flag_is_link_immobilized}, Menue zu {Game.Memory.flag_block_link_menu} {Spot()}");
            if (gone == 170) _ctx.Log($"TEST {frame} FERTIG");
        }
        // --GBA_BEUTE=1: alle Gegner mit normalem Leben erledigen und zeigen, was liegen bleibt
        if (Game.Launch.Has("GBA_BEUTE") && _playing is >= 120 and < 400 && _playing % 40 == 0)
        {
            foreach (var s in Game.Actors.OfType<Sprite>().Where(s => s.Exists && s.IsAlive && s.Health is > 0 and < 60).ToArray()) s.HurtBy(60, Game.Link, 0x10);
            _ctx.Log($"BEUTE {_playing} " + string.Join(" ", Game.Actors.OfType<Sprite>().Where(s => s.Exists && (int)s.SpriteType.Id is >= 0xD8 and <= 0xE6).Select(s => $"{s.Name}@{s.X & 511},{s.Y & 511}")));
        }
        if (Game.Launch.Has("GBA_FIGUREN") && !Game.Launch.Has("GBA_LAUF") && _playing == 420) _ctx.Log($"TEST {frame} FERTIG {Spot()}");
        // --GBA_STEIN=1: jeden Stein der Octoroks je Bild: Zustand, Zeit, Rang, und wie seine Stuecke in der Bilderliste stehen
        if (Game.Launch.Has("GBA_STEIN"))
            for (int k = 0; k < 16; k++)
                if (Game.Memory.Get_sprite_state(k) == 6 && Game.Memory.Get_sprite_type(k) == 0x0C)
                    _ctx.Log($"STEIN {frame} #{k} Zeit {Game.Memory.Get_sprite_delay_main(k)} F3 {Game.Memory.Get_sprite_flags3(k):X} Treffer {Game.Memory.Get_sprite_hit_timer(k)} Rang {Game.Memory.Get_sprite_obj_prio(k):X} Stock {Game.Memory.Get_sprite_floor(k)} Uhr {Game.Memory.frame_counter} | {Textbox.Pieces(0xBC)}");
        // --GBA_FENSTER=Ordner|700;760: das fertige Bild des Fensters, mit HD-Licht
        if (Game.Launch.Get("GBA_FENSTER")?.Split('|') is { Length: 2 } window && window[1].Split(';').Contains(frame.ToString()))
            Game.Graphics.ReadWindow(copy => { using var to = System.IO.File.Create(System.IO.Path.Combine(window[0], $"fenster_{frame}.png")); copy.SavePng(to); });
        // --GBA_LICHT=1: Triforges Lichtwerte im dunklen Raum
        if (Game.Launch.Has("GBA_LICHT") && frame % 30 == 0)
            _ctx.Log($"LICHT {frame} {name} aus {Game.Memory.dung_want_lights_out}/{Game.Memory.dung_want_lights_out_copy} Kegel {Game.Memory.hdr_dungeon_dark_with_lantern} Lampe {Game.Memory.link_item_torch} {PictureSettings.Scene}");
        // --GBA_GENAU=1: jedes Bild, was Link tut (Springen, Schwimmen, Rennen)
        if (Game.Launch.Has("GBA_GENAU"))
        {
            var m = Game.Memory;
            _ctx.Log($"GENAU {frame} {name} {Game.Link.X & 511},{Game.Link.Y & 511} Zug {m.dung_floor_y_vel}/{m.byte_7E0322} hoch {(sbyte)m.link_z_coord} tut {m.link_player_handler_state:X} neben {m.link_auxiliary_state} tief {m.link_is_in_deep_water} Vy {(sbyte)m.link_actual_vel_y} Vz {(sbyte)m.link_actual_vel_z} Rueck {m.link_incapacitated_timer} rennt {m.link_is_running}/{m.link_countdown_for_dash} Unter {m.submodule_index:X}/{m.subsubmodule_index:X} Gang {m.link_speed_setting} Fackeln {string.Join(",", Enumerable.Range(0, 16).Select(i => m.Get_dung_torch_timers(i)).Where(i => i != 0))} Licht {_mod.Torches.Light} Sort {m.sort_sprites_setting}/{m.sort_sprites_offset_into_oam_buffer:X} Figuren {string.Join(",", Game.Actors.OfType<Sprite>().Where(o => o.Exists).Select(o => $"{(int)o.GameType:X}#{o.Slot}@{o.X & 511}.{o.Y & 511} E{o.Floor} P{m.Get_sprite_obj_prio(o.Slot):X}"))}");
            byte Oam(int at) => m.Get_bytewise_extended_oam(at - 0x220);       // 800: die Zeichenliste
            if (Game.Launch.Has("GBA_LISTE")) _ctx.Log($"LISTE {frame} " + string.Join(" ", Enumerable.Range(0, 128).Where(i => Oam(i * 4 + 1) != 0xF0).Select(i => $"{i}:{Oam(i * 4):X2}.{Oam(i * 4 + 1):X2}.{Oam(i * 4 + 2):X2}.{Oam(i * 4 + 3):X2}")));
        }
        // --GBA_LAUF=Left:60,Right+Y:120,200.300:2,Halt:30: Tasten nacheinander halten, auch ausserhalb des Palasts; x.y: dorthin stellen (Raumpixel)
        if (Game.Launch.Has("GBA_LAUF"))
        {
            int t = _playing - (Game.Launch.Has("GBA_TEST") ? 240 : 110);
            if (name == "DD" && Game.Launch.Has("GBA_FACKEL")) Game.Memory.Set_dung_torch_timers(0, 0xE0);       // --GBA_FACKEL=1: die Fackel geht nicht aus
            foreach (var step in Game.Launch.Get("GBA_LAUF").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Split(':')))
            {
                if (t >= 0 && t < int.Parse(step[1]))
                {
                    if (step[0].Contains('.') && step[0][0] is not ('!' or '@' or '=' or '%' or '^' or '~')) (Game.Link.X, Game.Link.Y) = ((Game.Link.X & ~511) + int.Parse(step[0].Split('.')[0]), (Game.Link.Y & ~511) + int.Parse(step[0].Split('.')[1]));
                    else if (step[0].StartsWith('#')) (Game.Memory.link_magic_power, Game.Memory.hud_cur_item, Game.Memory.current_item_y) = (step[0].Split('/') is { Length: 3 } own ? byte.Parse(own[2]) : (byte)128, byte.Parse(step[0][1..].Split('/')[0]), byte.Parse(step[0].Split('/')[1]));        // #11/9: die Lampe in die Hand, #11/9/5: mit so viel Magie
                    else if (step[0].StartsWith('%'))        // %38.39: den Krug auf dieser Kachel zerbrechen
                    {
                        var at = step[0][1..].Split('.').Select(int.Parse).ToArray();
                        if (t == 0) _ctx.Log($"KRUG {at[0]},{at[1]}: {Game.World.Break((Game.Link.X & ~511) + at[0] * 8 + 8, (Game.Link.Y & ~511) + at[1] * 8 + 8)?.ToString() ?? "nichts da"}");
                    }
                    else if (step[0].StartsWith('!'))        // !D9/400.300/24: dieses Sprite dorthin setzen, mit diesem Schwung nach oben, /1: in diesem Zustand
                    {
                        var at = step[0][1..].Split('/', '.');
                        Game.Sprites[(SpriteId)Convert.ToInt32(at[0], 16)].Spawn((Game.Link.X & ~511) + int.Parse(at[1]), (Game.Link.Y & ~511) + int.Parse(at[2]), s => { s.VelocityZ = int.Parse(at[3]); s.Z = 1; if (at.Length > 4) s.AiState = int.Parse(at[4]); });
                    }
                    else if (step[0] == "$") foreach (var s in Game.Actors.OfType<Sprite>().Where(s => s.Exists && (int)s.State == 9 && s.Health is > 0 and < 255 && s.HitFlash == 0).ToArray()) { s.Health = 1; s.HurtBy(8, Game.Link, 0x10); }        // $: alle Gegner sterben
                    else if (step[0].StartsWith('-')) foreach (var s in Game.Actors.OfType<Sprite>().Where(s => s.Exists && (int)s.GameType == Convert.ToInt32(step[0][1..], 16)).ToArray()) s.Remove();        // -8D: alle dieser Art weg
                    else if (step[0].StartsWith('='))        // =8C/376.330: die erste dieser Art dorthin stellen
                    {
                        var at = step[0][1..].Split('/', '.');
                        if (Game.Actors.OfType<Sprite>().FirstOrDefault(s => s.Exists && (int)s.GameType == Convert.ToInt32(at[0], 16)) is { } s) (s.X, s.Y) = ((s.X & ~511) + int.Parse(at[1]), (s.Y & ~511) + int.Parse(at[2]));
                    }
                    else if (step[0].StartsWith('@'))        // @8C/0.70: Link so weit neben die erste Figur dieser Art stellen, Quallen nur, wenn sie lose sind
                    {
                        var at = step[0][1..].Split('/', '.');
                        int kind = Convert.ToInt32(at[0], 16);
                        if (Game.Actors.OfType<Sprite>().FirstOrDefault(s => s.Exists && (int)s.GameType == kind && (kind != 0x8D || s.AiState != 0)) is { } s) (Game.Link.X, Game.Link.Y) = name != "CDb" ? (s.X + int.Parse(at[1]), s.Y - s.Z + int.Parse(at[2])) : ((s.X & ~511) + Math.Clamp((s.X & 511) + int.Parse(at[1]), 288, 464), (s.Y & ~511) + Math.Clamp((s.Y & 511) - s.Z + int.Parse(at[2]), 304, 432));        // im Becken von CDb bleiben
                    }
                    else if (step[0][0] == '^')             // ^Name: ein Bild des Fensters nach --GBA_BILDER=Ordner, unabhaengig davon, wie lange das Laden gedauert hat
                    {
                        if (t == 0) Shot(step[0][1..]);
                    }
                    else if (step[0][0] == '[')             // [0/10: eine schraege Wand (Lage 0..3, Kachelart hex) mitten in den Raum stellen, Link davor; % allein: nur zurueck auf den Startpunkt
                    {
                        if (step[0].Length > 1)
                        {
                            var at = step[0][1..].Split('/'); _slope = int.Parse(at[0]); byte kind = Convert.ToByte(at[1], 16);
                            for (int v = 0; v < 24; v++) for (int u = 0; u < 24; u++)
                            {
                                int side = _slope switch { 0 => v - u, 1 => u - v, 2 => 23 - u - v, _ => u + v - 23 };
                                Game.Memory.Set_dung_bg2_attr_table((28 + v) * 64 + 20 + u, side == 0 ? kind : side > 0 ? (byte)1 : (byte)0);
                            }
                        }
                        var (su, sv) = _slope switch { 0 => (16, 6), 1 => (6, 16), 2 => (17, 17), _ => (5, 5) };
                        (Game.Link.X, Game.Link.Y) = ((Game.Link.X & ~511) + (20 + su) * 8 - 8, (Game.Link.Y & ~511) + (28 + sv) * 8 - 12);
                    }
                    else if (step[0][0] == ']') _ctx.Log($"SCHRAEGE {step[0][1..]} {Spot()}");
                    else if (step[0][0] == '~')             // ~x/y: ein Rueckstoss mit diesem Tempo, wie Sprite_ApplyRecoilToLink ihn setzt
                    {
                        var at = step[0][1..].Split('/').Select(int.Parse).ToArray(); var m = Game.Memory;
                        (m.link_actual_vel_x, m.link_actual_vel_y, m.link_actual_vel_z, m.link_incapacitated_timer) = ((byte)at[0], (byte)at[1], 24, 16); m.link_z_coord = 0;
                        _ctx.Log($"STOSS {frame} {Game.Link.X & 511},{Game.Link.Y & 511}");
                    }
                    else if (step[0][0] == '&')             // &0: den Augenblick sichern, &1: ihn laden, wie F5 und F9 im Spiel (Triforge.ZeldaGame.ZeldaRtl.SaveLoadSlot), &2: nur zaehlen
                    {
                        if (step[0] != "&2") Slot(step[0][1] - '0');
                        var own = Game.Actors.OfType<Sprite>().Where(s => s.Exists && !s.IsInGameSlot).ToArray();
                        _ctx.Log($"STAND {step[0]} {frame}: {own.Length} eigene Figuren: {string.Join(" ", own.Select(s => $"{s.ModType?.Id ?? "Person"}@{s.X & 511},{s.Y & 511}/{s.State}"))}");
                    }
                    else if (step[0] != "Halt") _hold = Enum.Parse<Buttons>(step[0].Replace('+', ','));
                }
                t -= int.Parse(step[1]);
            }

            if (name == "CDb" && frame % 3 == 0)
                foreach (var s in Game.Actors.OfType<Sprite>().Where(s => s.Exists && (int)s.GameType == 0x8D && s.AiState != 0))
                    _ctx.Log($"QUALLE {frame} #{s.Slot} {s.X & 511},{s.Y & 511} Z{s.Z} tut {s.AiState} Leben {s.Health} Strom {_mod.Bosses.Rules.HasCurrent(s)} Link {Game.Link.X & 511},{Game.Link.Y & 511} Herzen {Game.Link.Health} neben {Game.Memory.link_auxiliary_state}");

            // --GBA_GANON=1: den Boden seines Raums wegbrechen lassen wie im Kampf (die vier Bodenfaller, die er ruft)
            if (Game.Launch.Has("GBA_GANON") && _playing is 160 or 300 or 440 or 580)
            {
                var m = Game.Memory; int k = (_playing - 160) / 140;
                m.Set_overlord_type(7, (byte)(12 + k)); m.Set_overlord_x_lo(7, new byte[] { 0x18, 0xD8, 0xD8, 0x18 }[k]); m.Set_overlord_y_lo(7, new byte[] { 0x28, 0x28, 0xD8, 0xD8 }[k]);
                m.Set_overlord_x_hi(7, (byte)(Game.Link.X >> 8)); m.Set_overlord_y_hi(7, (byte)(Game.Link.Y >> 8)); m.Set_overlord_gen1(7, 0); m.Set_overlord_gen2(7, 0);
            }
            if (t == 30) _ctx.Log($"TEST {frame} FERTIG {Spot()}");
        }
        if (Game.Launch.Has("GBA_HOLD"))        // nur eine Richtung halten, dann fertig melden
        {
            if (_playing is > 150 and < 260) _hold = Enum.Parse<Buttons>(Game.Launch.Get("GBA_HOLD"));
            if (_playing == 450) _ctx.Log($"TEST {frame} FERTIG {Spot()}");
        }
    }

    // --GBA_RAETSEL=1: das Raetsel des Teils loesen, in dem Link steht, und jeden Schritt ins Log schreiben
    private int _riddle = -1;

    private string _things = "", _broken = "";
    private static string Kindly(Palace.Pot p) => (p.Low ? Game.Memory.Get_dung_bg1_attr_table(p.Y * 64 + p.X) : Game.Memory.Get_dung_bg2_attr_table(p.Y * 64 + p.X)).ToString("X2");
    private void Riddle(long frame, GbaContentsMod.Place here)
    {
        if (here == null) return;
        int t = ++_riddle;
        string name = here.Part.Name;
        void To(int x, int y) { Game.Link.X = (Game.Link.X & ~511) + x; Game.Link.Y = (Game.Link.Y & ~511) + y; }
        void Say(string what) => _ctx.Log($"TEST {frame} RAETSEL {name} {what} {Spot()} Pfloecke {Game.Memory.orange_blue_barrier_state}");
        void Smash(int x, int y) { var was = Game.World.Break((Game.Link.X & ~511) + x, (Game.Link.Y & ~511) + y); Say($"Krug bei {x},{y}: {was?.ToString() ?? "nichts da"}"); }
        void Slay() { foreach (var s in Game.Actors.OfType<Sprite>().Where(s => s.Exists && s.IsAlive && s.Kind is ActorKind.Enemy or ActorKind.Boss).ToArray()) s.HurtBy(8, Game.Link, 0x10); }
        void Swing() { if (t % 40 < 4) _hold |= Buttons.B; }
        if (Game.Launch.Has("GBA_KRUG"))
        {
            // zwei Kruege uebereinander (Raum BDb): erst ein Pfeil, dann das Schwert
            foreach (var s in Game.Actors.OfType<Sprite>().Where(s => s.Exists && s.Kind == ActorKind.Enemy).ToArray()) s.Remove();
            if (t is 70 or 71) To(384, 424);
            if (t is > 72 and < 78) _hold = Buttons.Up;
            if (t is > 90 and < 94) _hold = Buttons.Y;
            if (t is 170 or 171) To(368, 472);
            if (t is > 172 and < 178) _hold = Buttons.Up;
            if (t is > 190 and < 194) _hold = Buttons.B;
            if (t is 240 or 241) To(384, 392);                                      // Wirbelattacke unter dem naechsten Krug
            if (t is > 250 and < 340) _hold = Buttons.B;
            if (t is 400 or 401) To(384, 344);                                      // mit gezogenem Schwert dagegenlaufen
            if (t is > 402 and < 408) _hold = Buttons.Up;
            if (t is > 420 and < 500) _hold = Buttons.B | (t > 440 ? Buttons.Up : 0);
            if (t is 540 or 541) To(400, 446);                                      // Anlauf
            if (t is > 542 and < 546) _hold = Buttons.Right;
            if (t is > 560 and < 640) _hold = Buttons.A;
            if (t % 20 == 0) Say($"KRUG Pfeile {string.Join(" ", Game.Actors.OfType<Ancilla>().Where(a => a.Exists && (int)a.Id is 9 or 10).Select(a => $"{(int)a.Id}@{a.X & 511},{a.Y & 511}"))}");
            return;
        }
        if (Game.Launch.Has("GBA_KRUEGE"))
        {
            // jeden Krug des Teils zerbrechen und aufschreiben, was erscheint
            foreach (var s in Game.Actors.OfType<Sprite>().Where(s => s.Exists && (s.Kind == ActorKind.Enemy || (int)s.GameType is 0x5B or 0x5C)).ToArray()) s.Remove();
            string Things() => string.Join(" ", Game.Actors.OfType<Sprite>().Where(s => s.Exists).Select(s => $"{(int)s.GameType:X2}@{s.X & 511},{s.Y & 511}"));
            int n = (t - 60) / 16, step = (t - 60) % 16;
            if (t < 60) return;
            if (n >= here.Pots.Count) { if (step == 0 && n == here.Pots.Count) _ctx.Log($"TEST {frame} FERTIG {name}: {n} Kruege"); return; }
            var pot = here.Pots[n];
            if (step == 0) { _things = Things(); var was = Game.World.Break((Game.Link.X & ~511) + pot.X * 8 + 8, (Game.Link.Y & ~511) + pot.Y * 8 + 8, pot.Low ? 1 : 0); _broken = was?.ToString() ?? "nichts"; }
            if (step == 12) _ctx.Log($"KRUG {name} {pot.X},{pot.Y}{(pot.Low ? " unten" : "")}: {_broken}, neu: {string.Join(" ", Things().Split(' ').Except(_things.Split(' ')))}, Kachel {Kindly(pot)}");
            return;
        }
        if (Game.Launch.Has("GBA_GANG"))
        {
            // BDa: unten von rechts nach links unter der Bruecke, erst mit stehendem Block, nach dem Kristall noch einmal
            foreach (var s in Game.Actors.OfType<Sprite>().Where(s => s.Exists && (s.Kind == ActorKind.Enemy || (int)s.GameType == 0x5B)).ToArray()) s.Remove();
            int x = Game.Link.X & 511, y = Game.Link.Y & 511;
            if (t is 30 or 300) To(424, 200);
            if (t is > 32 and < 110 or > 302 and < 380) _hold = y > 142 ? Buttons.Up : 0;
            if (t is > 110 and < 170 or > 380 and < 480) _hold = Buttons.Left;
            if (t is 169 or 479) Say("nach links gelaufen");
            if (t == 180) { Game.Link.X += 24; }
            if (t is > 182 and < 250 && y < 200) _hold = Buttons.Down;
            if (t == 252) To(440, 76);
            if (t is > 254 and < 264) _hold = Buttons.Up;
            if (t is > 270 and < 274) _hold = Buttons.B;
            if (t == 299) Say("Kristall geschlagen");
            if (t == 482) _ctx.Log($"TEST {frame} FERTIG");
            return;
        }
        if (name == "88") _hold = Buttons.Down;            // nach dem Ende: kann Link wieder laufen?
        if (Game.Launch.Has("GBA_BUNT")) _mod.LooksOff = t / 300 % 2 == 1;      // Schalter fuer die Boss-Bilder im Kampf hin und her
        int end = Game.Launch.Has("GBA_BLIND") ? 12000 : Palace.BossRooms.Contains(name) ? 4200 : name == "79b" ? 900 : 700;
        switch (name)
        {
            case "BDb":
                if (t == 60) To(56 * 8, 47 * 8 - 8);
                if (t == 160) To(46 * 8, 47 * 8 - 8);
                if (t == 260) { To(38 * 8, 55 * 8 - 12); Smash(38 * 8 + 8, 57 * 8 + 8); Smash(38 * 8 + 8, 39 * 8 + 8); }
                if (t == 340) To(38 * 8, 57 * 8 - 8);
                if (t == 460) To(38 * 8, 55 * 8 - 12);
                break;
            case "FCb":
                if (t == 100) Smash(25 * 8 + 8, 48 * 8 + 8);
                if (t == 200) To(25 * 8, 48 * 8 - 8);
                if (t == 360) To(8 * 8, 48 * 8 - 8);
                break;
            case "79b": case "E9a": if (t > 120 && t % 30 == 0) Slay(); break;
            case "BDa":
                if (t == 60) To(440, 76);
                if (t is > 70 and < 90) _hold = Buttons.Up;
                if (t is > 90 and < 240) Swing();
                if (t == 300) Smash(56 * 8 + 8, 17 * 8 + 8);
                break;
            case "79a":
                // gegen die beiden blauen Pfloecke laufen, den Kristall schlagen, wieder gegen sie laufen
                var peg = here.Pegs.OrderByDescending(p => p.X).ThenBy(p => p.Y).ToArray();
                void Before() { int right = peg[0].X, bottom = peg.Where(p => p.X == right).Max(p => p.Y); Game.Link.X = (Game.Link.X & ~511) + (right - 1) * 8; Game.Link.Y = (Game.Link.Y & ~511) + (bottom + 1) * 8 + 8; Say($"vor dem Pflock {right},{bottom}"); }
                if (t is 60 or 300) Before();
                if (t is > 65 and < 110 or > 305 and < 350) _hold = Buttons.Up;
                if (t is 110 or 350) Say("gelaufen");
                if (t == 120) To(80, 84);
                if (t is > 130 and < 150) _hold = Buttons.Up;
                if (t is > 150 and < 280) Swing();
                break;
            default:
                if (t == 60) NameLink();
                if (t == 60 && Game.Launch.Has("GBA_SCHADEN")) _ctx.Log("SCHADEN " + string.Concat(Enumerable.Range(0, 4096).Select(i => (Game.Memory.Get_enemy_damage_data(i) & 15).ToString("X"))));
                if (t == 60) To(here.Part.X + here.Part.Width / 2 - 8, here.Part.Y + here.Part.Height - 72);
                if (Game.Launch.Has("GBA_FEUER"))
                {
                    // der Feuerstab gegen einen Stalfos
                    var bones = Game.Actors.OfType<Sprite>().FirstOrDefault(s => s.Exists && (int)s.GameType == 0xA7);
                    bool blow = Game.Launch.Get("GBA_FEUER") == "2";        // 2: zwei Schwerthiebe, der zweite toedlich
                    if (t is > 70 and < 76) _hold = Buttons.Right;
                    if (t is > 76 and < 130 && !blow || blow && bones?.HitFlash == 0 && t is > 76 and < 106 or > 130 and < 166) if (bones != null) (bones.X, bones.Y) = (Game.Link.X + (blow ? 22 : 48), Game.Link.Y + (blow ? 2 : 6));
                    if (blow && bones != null && t is 78 or 135) bones.Health = t == 78 ? 40 : 1;
                    if (t is > 90 and < 94 || blow && t is > 150 and < 154) _hold = blow ? Buttons.B : Buttons.Y;
                    if (t % 10 == 0) Say($"STALFOS {bones?.State} L{bones?.Health} F{bones?.HitFlash}");
                    break;
                }
                if (name == "CDb" && Game.Launch.Has("GBA_TOD"))
                {
                    // Arrghus ohne Puschel ins Wasser, dann stirbt erst ein Begleiter, dann er
                    var all = Game.Actors.OfType<Sprite>().Where(s => s.Exists).ToArray();
                    if (t == 62) foreach (var (s, n) in all.Where(s => (int)s.GameType == 0x8D).Select((s, n) => (s, n))) if (n > 0) s.Remove(); else { s.Health = 1; s.HurtBy(8, Game.Link, 0x10); }
                    var boss = all.FirstOrDefault(s => (int)s.GameType == 0x8C);
                    if (t > 70 && (boss is not { AiState: 5 } || t % 16 == 0)) To(300, 430);
                    if (t % 60 == 0) Say($"TOD boss {boss?.AiState} {boss?.X & 511},{boss?.Y & 511} Z{boss?.Z} L{boss?.Health} Puschel {all.Count(s => (int)s.GameType == 0x8D)}");
                    if (_dies == 0 && boss is { AiState: < 3 } && t > 70) { boss.AiState = 3; boss.Timer = 0; boss.VelocityZ = 0x78; }
                    if (_dies == 0 && boss is not { AiState: 5 }) break;
                    _dies++;
                    if (_dies == 1) Say("TOD schwimmt");
                    if (_dies is 100 or 170)
                        foreach (var s in _dies == 170 ? all.Where(s => (int)s.GameType == 0x8C) : all.Where(s => (int)s.GameType == 0x9A).Take(1)) { s.Health = 1; s.HurtBy(8, Game.Link, 0x10); Say($"TOD {(int)s.GameType:X} {s.X & 511},{s.Y & 511}"); }
                    if (_dies % 4 == 0) Say("TOD " + string.Join(" ", all.Where(s => (int)s.GameType is 0x8C or 0x9A or 0).Select(s => $"{(int)s.GameType:X}#{s.Slot} {s.State} F{s.HitFlash} T{s.Timer} A{s.AiState} {s.X & 511},{s.Y & 511} O{s.OamFlags:X}")));
                    Game.Memory.link_health_current = 160;
                    break;
                }
                if (name == "ECb" && _mod.BossRulesOn)
                {
                    if (t == 70) To(0x78, 0x158 + 34);
                    if (t is > 80 and < 100) _hold = Buttons.Up;
                    if (t is > 110 and < 330 && t % 20 < 4) _hold = Buttons.A;
                    if (t < 400) break;
                    if (Game.Launch.Get("GBA_BLIND") is { } where) { Blind(frame, t, where); break; }
                    var flying = Game.Actors.OfType<Sprite>().Where(s => s.Exists && (int)s.GameType == 0xCE && s.VarA == 2).ToArray();
                    if (t % 2 == 0) foreach (var h in flying) Say($"KOPF {h.Slot} {h.X & 511},{h.Y & 511} v{h.VelocityX},{h.VelocityY} d{h.HeadDirection}");
                    // haengt der erste Kopf still, schlaegt Link ihn von links; sonst fliegen sie frei und werden nur ab und zu geworfen
                    if (flying.FirstOrDefault(_mod.Bosses.Rules.Hangs) is { } still)
                    {
                        if (_struck++ == 0) To((still.X & 511) - 26, (still.Y & 511) - still.Z - 8);
                        if (_struck is > 1 and < 5) _hold = Buttons.Right;
                        if (_struck is > 8 and < 14) _hold = Buttons.B;
                        break;
                    }
                    if (t % 150 == 0) foreach (var h in flying)
                        if (Game.Actors.OfType<Sprite>().FirstOrDefault(s => s.Exists && (int)s.GameType == 0xCE && s.VarA == 0) is { } body) _mod.Bosses.Rules.Knock(h, body.X - h.X, body.Y - h.Y);
                    if (t % 40 == 0) foreach (var s in Game.Actors.OfType<Sprite>().Where(s => s.Exists && (int)s.GameType == 0xCE && s.VarA == 0).ToArray()) s.HurtBy(8, Game.Link, 0x10);
                    if (t % 120 == 0) Say(string.Join(" ", Game.Actors.OfType<Sprite>().Where(s => s.Exists && (int)s.GameType == 0xCE).Select(s => $"{s.X & 511},{s.Y & 511} A{s.VarA} C{s.VarC} L{s.Health}")));
                    break;
                }
                if (Game.Launch.Has("GBA_HIEBE") && name == "ADb")
                {
                    // Link schlaegt die echte Mothula selbst: Hieb von unten, mit dem Schwert aus dem Testkit
                    var moth = Game.Actors.OfType<Sprite>().FirstOrDefault(s => s.Exists && s.IsAlive && (int)s.GameType == 0x88 && s.DiesLikeBoss);
                    if (moth == null || t < 200) break;
                    int part = t % 60;
                    if (part == 0) { Game.Link.X = moth.X; Game.Link.Y = moth.Y - moth.Z + 24; _mothLife = moth.Health; }
                    if (part is 1 or 2) _hold = Buttons.Up;
                    if (part is > 2 and < 8) _hold = Buttons.B;
                    if (part == 40) Say($"HIEB Mothula Schwert {Game.Memory.link_sword_type}: Leben {_mothLife} > {moth.Health}");
                    break;
                }
                if (name == "CDb")
                {
                    var puffs = Game.Actors.OfType<Sprite>().Where(s => s.Exists && (int)s.GameType == 0x8D).ToArray();
                    if (t == 300) foreach (var s in puffs) { s.AiState = 1; s.X += 48; s.Invincible = false; }
                    if (t is 310 or 420 or 520) Say("Puschel " + string.Join(" ", puffs.Select(s => $"S{s.AiState} L{s.Health} F{s.OamFlags:X}")));
                    if (t == 560) foreach (var s in puffs) s.Remove();
                    if (t % 420 == 0) Slay();
                    if (t % (puffs.Any() ? 420 : 200) == 0) foreach (var s in Game.Actors.OfType<Sprite>().Where(s => s.Exists && (int)s.GameType == 0x8C).ToArray()) s.HurtBy(48, Game.Link, 0x10);
                }
                else if (name == "8A")
                {
                    // zu Fuss in die Mitte, dann stehen bleiben; alle 100 Bilder ein Treffer (GBA_HIEBE: selbst schlagen)
                    if (t is > 70 and < 400 && _mod.Links.IsWaiting) _hold = Buttons.Up;
                    if (_mod.Links.Stage == 2)
                    {
                        // --GBA_UMHANG=1: beim Blauen erst eine Drehung neben ihm, dann der Umhang
                        var blue = Game.Launch.Has("GBA_UMHANG") ? Game.Actors.OfType<Sprite>().FirstOrDefault(s => s.Exists && s.IsAlive && s.ModType is FourLinks && _mod.Links.IsBlue(s)) : null;
                        if (_umhang == 0 && Game.Launch.Get("GBA_UMHANG") == "2") _umhang = 600;
                        if (blue != null && _umhang < 900)
                        {
                            int u = _umhang++, part = u % 200;
                            blue.Health = 255;
                            if (u > 602) Game.Memory.link_magic_power = 128;
                            if (u < 600)
                            {
                                // aufladen, solange er weit weg ist, dann neben ihm loslassen: der Drehschlag
                                if (part is > 60 and < 150) { _hold |= Buttons.B; if (part % 8 == 0) { Game.Link.X = (Game.Link.X & ~511) + ((blue.X & 511) < 256 ? 340 : 160); Game.Link.Y = (Game.Link.Y & ~511) + 300; } }
                                if (part == 150) { Game.Link.X = blue.X - 34; Game.Link.Y = blue.Y; }
                            }
                            else
                            {
                                if (u == 602) { Game.Memory.link_item_cape = 0; var had = Game.Items.YItems.Where(i => i.Has).ToList(); Game.Memory.link_item_cape = 1; var cape = Game.Items.YItems.FirstOrDefault(i => i.Has && !had.Contains(i)); cape?.Equip(); Say($"UMHANG auf Y: {cape?.Name}"); }
                                if (u is > 620 and < 624 or > 800 and < 804) _hold |= Buttons.Y;
                            }
                            if (part is > 148 and < 170) Say($"DREHUNG {Game.Memory.link_player_handler_state}");
                            if (part % 50 == 0) Say($"UMHANG {u} an {Game.Link.IsCapeOn}");
                            Game.Memory.link_magic_power = 128;
                            break;
                        }
                        if (Game.Launch.Has("GBA_HIEBE"))
                        {
                            Game.Memory.link_sword_type = 4;
                            // alle 90 Bilder neben ihn treten und auf ihn schauen, dazwischen immer wieder schlagen; ein Drittel der Zeit laenger halten (Drehung)
                            var one = Game.Actors.OfType<Sprite>().FirstOrDefault(s => s.Exists && s.IsAlive && s.ModType is FourLinks);
                            if (one != null && t % 90 == 0) { bool left = one.X > (Game.Link.X & ~511) + 256; Game.Link.X = one.X + (left ? -22 : 22); Game.Link.Y = one.Y - 4; Game.Link.Facing = left ? Facing.Right : Facing.Left; }
                            if (t % 540 < 360 ? t % 24 < 3 : t % 90 is > 2 and < 70) _hold |= Buttons.B;
                        }
                        if (t % (Game.Launch.Has("GBA_HIEBE") ? 260 : 60) == 40) foreach (var s in Game.Actors.OfType<Sprite>().Where(s => s.Exists && s.IsAlive && s.ModType is FourLinks).Where(s => !Game.Launch.Has("GBA_UMHANG") || !_mod.Links.IsBlue(s, true) || _umhang >= 900).ToArray()) _mod.Links.Wound(s, Game.Launch.Has("GBA_SCHNELL") ? 200 : 32);
                    }
                    if (_mod.Links.Stage == 3 && t % 60 == 0) { Game.Link.X = (Game.Link.X & ~511) + 376; Game.Link.Y = (Game.Link.Y & ~511) + 376; }
                }
                else if (name == "69b" && Game.Actors.OfType<Sprite>().FirstOrDefault(s => s.Exists && (int)s.GameType == 0x92 && s.VarC < 0x80 && s.Health is >= 0x20 and < 0xB0) is { } king)
                {
                    if (t % 240 == 0) king.Health = 0x1F;       // ohne Schwert kommt man hier nicht weiter (Struck): gleich zur zweiten Maske
                }
                else if (t > 400 && t % 40 == 0) foreach (var s in Game.Actors.OfType<Sprite>().Where(s => s.Exists && s.IsAlive && (s.Kind == ActorKind.Boss && (name != "ADb" || s.DiesLikeBoss || !Game.Launch.Has("GBA_TODBILD")) || (int)s.GameType == 0x13 || (int)s.GameType == 0x79 && !Game.Launch.Has("GBA_BIENEN"))).ToArray()) s.HurtBy(name == "ADb" ? 32 : 8, Game.Link, 0x10);
                if (t % 60 == 0) Say(string.Join(" ", Game.Actors.OfType<Sprite>().Where(s => s.Exists && s.Kind == ActorKind.Boss && (int)s.GameType != 0x8D || (int)s.GameType == 0x9A || s.ModType is FourLinks).Select(s => $"{(int)s.GameType:X}@{s.X & 511},{s.Y & 511} Z{s.Z} S{s.AiState} L{s.Health}")));
                if (Game.Memory.link_health_current < 100) Game.Memory.link_health_current = 160;
                break;
        }
        if (t % 120 == 119) Say("Stand");
        if (Palace.BossRooms.Contains(name) && _mod.Bosses.IsBeaten(name)) end = Math.Min(end, _beaten = _beaten == 0 ? t + 150 : _beaten);
        if (t == end) _ctx.Log($"TEST {frame} FERTIG {Spot()}");
    }
    private int _beaten, _dies;

    // --GBA_TASTEN=Start,W60,^auf,Right,^rechts,X*,^haelt,X!,=656.20   der Reihe nach, auch in Menues: Taste kurz druecken, * halten, ! loslassen, W warten, ^ Bild, = Speicher (hex) setzen,
    // ? Speicher in den Log. Own ist die eigene Taste fuer den Gegenstand auf X (Triforge 1.13)
    private string[] _keys;
    private int _key, _keyTime;
    private Buttons _kept;
    private bool Keys()
    {
        if (_playing < 90) { _playing++; return true; }
        _keys ??= Game.Launch.Get("GBA_TASTEN").Split(',', StringSplitOptions.RemoveEmptyEntries);
        if (_key >= _keys.Length) { if (_keyTime++ == 30) _ctx.Log("TEST TASTEN FERTIG"); return true; }
        static Buttons Of(string s) => s.Split('+').Aggregate((Buttons)0, (all, one) => all | (one == "Own" ? (Buttons)4096 : Enum.Parse<Buttons>(one)));
        string k = _keys[_key];
        int t = _keyTime++, end = 14;
        switch (k[0])
        {
            case '^': if (t == 0) Shot(k[1..]); end = 12; break;
            case 'W': end = int.Parse(k[1..]); break;
            case '=': if (t == 0) { var p = k[1..].Split('.'); Game.Memory.SetByte(Convert.ToInt32(p[0], 16), (byte)Convert.ToInt32(p[1], 16)); } end = 1; break;
            case '>': if (t == 0) { _mod.Keeper.Free = true; var to = k[1..].Split('.'); _mod.Go(to[0], int.Parse(to[1]), int.Parse(to[2])); } end = 200; break;      // >88.15.26: in diesen Teil des Palasts
            case '!': if (t == 0) { bool on = !_ctx.Settings.Get(k[1..], true); _ctx.Settings.Set(k[1..], on); _ctx.Log($"SCHALTER {k[1..]} {on}"); } end = 1; break;      // !GbaInventory: diesen Schalter umlegen
            case '?': if (t == 0) _ctx.Log($"SPEICHER {k[1..]} = " + string.Join(" ", k[1..].Split('.').Select(a => Game.Memory.Byte(Convert.ToInt32(a, 16)).ToString("X2"))) + $" M{Game.Memory.main_module_index:X}/{Game.Memory.submodule_index:X}/{Game.Memory.overworld_map_state:X} {Spot()}"); end = 1; break;
            default:
                if (k[^1] == '*') { _kept |= Of(k[..^1]); end = 4; } else if (k[^1] == '!') { _kept &= ~Of(k[..^1]); end = 4; } else if (t < 3) _hold = Of(k);
                break;
        }
        _hold |= _kept;
        if (t + 1 >= end) { _key++; _keyTime = 0; }
        return true;
    }

    internal static void Shot(string name)
    {
        if (!Game.Launch.Has("GBA_BILDER")) return;
        string file = System.IO.Path.Combine(Game.Launch.Get("GBA_BILDER"), $"shot_{name}.png");
        Game.Graphics.ReadWindow(copy => { using var to = System.IO.File.Create(file); copy.SavePng(to); });
    }

    private static void Slot(int what) => Type.GetType("Triforge.ZeldaGame.ZeldaRtl, Triforge.Game")?.GetMethod("SaveLoadSlot", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)?.Invoke(null, new object[] { what, 10 });

    // --GBA_STIMMEN=1: wie viele Toene der Mods gleichzeitig klingen; alle 30 Bilder der hoechste Stand
    private static readonly System.Collections.IList s_voices = Type.GetType("Triforge.ZeldaGame.Audio, Triforge.Game")?.GetField("s_voices", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)?.GetValue(null) as System.Collections.IList;
    private int _most, _sum;
    private void Voices(long frame)
    {
        int now = s_voices?.Count ?? -1; _most = Math.Max(_most, now); _sum += now;
        if (_playing % 30 == 0) { _ctx.Log($"STIMMEN {frame} hoechstens {_most} im Schnitt {_sum / 30.0:0.0}"); _most = _sum = 0; }
    }

    // --GBA_BLIND=unten|oben|links|rechts|frei: Blind bekommt seine Treffer nur dort, wo er von allein hinfliegt; jeder Kopf mit Lage im Log, DRAUSSEN, wenn er den Raum verlaesst.
    // Die Koepfe schlaegt der Test auf ihn, sobald jeder 400 Bilder lang geflogen ist
    private int _bx0 = 999, _bx1, _by0 = 999, _by1, _blow, _air, _lost;
    private void Blind(long frame, int t, string where)
    {
        var all = Game.Actors.OfType<Sprite>().Where(s => s.Exists && (int)s.GameType == 0xCE).ToArray();
        var body = all.FirstOrDefault(s => s.VarA == 0);
        if (body == null) return;
        int rx = body.X & 255, ry = body.Y - ((Game.Link.Y & ~511) + 256);
        if (_mod.Bosses.Rules.Out == 0 && body.VarC > 1) (_bx0, _bx1, _by0, _by1) = (Math.Min(_bx0, rx), Math.Max(_bx1, rx), Math.Min(_by0, ry), Math.Max(_by1, ry));
        if (t % 100 == 0) _ctx.Log($"BLIND {frame} steht {rx},{ry} Bereich {_bx0}-{_bx1},{_by0}-{_by1} C{body.VarC} L{body.Health} Koepfe {_mod.Bosses.Rules.Out} geschlagen {_mod.Bosses.Rules.Smashed}");
        foreach (var h in all.Where(s => s.VarA == 2))
        {
            int x = h.X - (Game.Link.X & ~255), y = h.Y - ((Game.Link.Y & ~511) + 256);
            bool gone = x is < 0 or > 0xF0 || y is < 0 or > 0xE8;
            if (gone) _lost++;
            if (gone && _lost % 20 == 1 || _air % 25 == 0) _ctx.Log($"BLINDKOPF {frame} #{h.Slot} {x},{y} v{h.VelocityX},{h.VelocityY} Z{h.Z} L{h.Health}{(gone ? " DRAUSSEN" : "")}");
        }
        bool any = _mod.Bosses.Rules.Out > 0;
        _air = any ? _air + 1 : 0;
        if (any)
        {
            // erst das echte Schwert: Link tritt links neben einen Kopf und schlaegt; danach fliegen sie von allein auf Blind
            var heads = all.Where(s => s.VarA == 2).ToArray();
            if (_air is > 250 and <= 700)
            {
                var h = heads[(_air / 60) % heads.Length]; int part = _air % 60;
                if (part is 0 or 5) { Game.Link.X = h.X - 24 + h.VelocityX / 2; Game.Link.Y = h.Y - h.Z - 6 + h.VelocityY / 2; }
                if (part is > 0 and < 5) _hold = Buttons.Right;
                if (part is > 5 and < 11) _hold = Buttons.B;
            }
            foreach (var h in all.Where(s => s.VarA == 2)) if (_air > 700 && _air % 60 == 0) _mod.Bosses.Rules.Knock(h, body.X - h.X, body.Y - h.Y);
            return;
        }
        if (t < 900 || _blow > 0 && _blow-- > 0 || body.HitFlash != 0 || body.VarC is 0 or 1 or 6 or 7) return;
        bool there = where switch { "unten" => ry >= _by1 - 1, "oben" => ry <= _by0 + 1, "links" => rx <= _bx0 + 1, "rechts" => rx >= _bx1 - 1, _ => true };
        if (!there) return;
        _blow = 20;
        _ctx.Log($"BLIND {frame} Treffer bei {rx},{ry} C{body.VarC} Runde {_mod.Bosses.Rules.Rounds}");
        body.HurtBy(8, Game.Link, 0x10);
    }

    // --GBA_TODBILD=Ordner: Bilder vom Tod des Bosses, gezaehlt ab dem ersten Bild der Explosionen
    private int _snap = -1;
    private void Snap()
    {
        if (_snap < 0 && !Game.Actors.OfType<Sprite>().Any(s => s.Exists && (s.State == SpriteState.Exploding || s.State == SpriteState.Dying && s.DiesLikeBoss) && (s.Kind == ActorKind.Boss || !Palace.BossRooms.Contains(Game.Launch.Get("GBA_TEST") ?? "")))) return;
        int n = ++_snap;
        if (n == 530) _ctx.Log("TEST TODBILD FERTIG");
        if (n > 520 || n > 3 && n % 13 != 0) return;
        string file = System.IO.Path.Combine(Game.Launch.Get("GBA_TODBILD"), $"shot_{n}.png");
        Game.Graphics.ReadWindow(copy => { using var to = System.IO.File.Create(file); copy.SavePng(to); });
    }

    // --GBA_SCHWERT=1: im Sockelraum das Schwert ziehen; in der Halle die Sperre erst ohne, dann mit allen vier Schwertern schlagen
    private int _pull = -1;

    private int _umhang;
    private void Pull(long frame, GbaContentsMod.Place here)
    {
        if (here == null) return;
        int t = ++_pull, x0 = Game.Link.X & ~511, y0 = Game.Link.Y & ~511;
        void At(int x, int y) { Game.Link.X = x0 + x; Game.Link.Y = y0 + y; }
        if (here.Part.Name == Palace.Hall)
        {
            if (t is 40 or 300) At(248, 88);
            if (t == 299) for (int i = 0; i < 4; i++) _mod.Swords.Take(i);
            if (t is > 45 and < 60 or > 215 and < 285 or > 305 and < 320) _hold = Buttons.Up;
            if (t is > 90 and < 200 or > 340 and < 460 && t % 40 < 4) _hold |= Buttons.B;
            if (t is > 470 and < 1500) _hold = Buttons.Up;
            if (t % 20 == 0) _ctx.Log($"SPERRE {t} {Spot()} " + string.Join(" ", Game.Actors.OfType<Sprite>().Where(s => s.Exists && (int)s.SpriteType.Id == 0x40).Select(s => $"{s.X & 511},{s.Y & 511} Bild {s.Frame} L{s.Health} Zustand {s.State}")) + $" Strom {Game.Memory.link_electrocute_on_touch} starr {Game.Memory.link_incapacitated_timer}");
            if (t == 1500) _ctx.Log($"TEST {frame} FERTIG {Spot()}");
            return;
        }
        if (t == 0) foreach (var boss in Palace.BossRooms) _mod.Bosses.Beat(boss);
        int px = here.Part.X + 0x84, py = (here.Part.Y & 256) + 0x74;
        if (t == 60) At(px - 8, py - 44);
        if (t is > 70 and < 110) _hold = Buttons.Down;
        if (t is > 130 and < 134) _hold = Buttons.A;
        if (t == 420) _ctx.Log($"TEST {frame} FERTIG Schwerter {_mod.Swords.Count} {Spot()}");
    }

    // --GBA_SCHLEIM=1..3: diesen Schild tragen, sich fangen lassen, ihn besiegen, den Schild aufheben. 11..13: ihn entkommen lassen
    private int _slime, _slimeSince;
    private Sprite _one;

    private void Slime(long frame)
    {
        int shield = int.Parse(Game.Launch.Get("GBA_SCHLEIM"));
        bool kill = shield < 10;
        shield %= 10;
        void Next(string what) { _ctx.Log($"TEST {frame} SCHLEIM {_slime} {what}: Schild Link {Game.Memory.link_shield_type}, {Spot()}"); _slime++; _slimeSince = 0; }
        int t = ++_slimeSince;
        switch (_slime)
        {
            case 0:
                _one = Game.Actors.OfType<Sprite>().FirstOrDefault(s => s.Exists && s.ModType is LikeLike);
                if (_one == null) { if (t > 200) { _ctx.Log($"TEST {frame} FERTIG FEHLER kein Raubschleim"); _slime = 99; } break; }
                Game.Memory.link_shield_type = (byte)shield;
                Game.Link.X = _one.X - 4; Game.Link.Y = _one.Y - 8;
                Next("steht neben ihm");
                break;
            case 1: _hold = Buttons.Right; if (Game.Memory.flag_is_link_immobilized != 0) Next("gefangen"); break;
            case 2: _hold = t < 30 ? Buttons.Left : t < 50 ? Buttons.Down : t < 70 ? Buttons.Right : t < 90 ? Buttons.Up : 0; if (Game.Memory.link_shield_type == 0) Next($"nach {t} Bildern ohne Schild"); break;
            case 3: if (kill && t == 60) _one.HurtBy(4, Game.Link, 0x20);
                    if (kill && t is > 100 and < 200 && t % 40 == 20) _one.HurtBy(4, Game.Link, 0x20);
                    if (kill ? !_one.IsAlive : !_one.Exists) { Next(kill ? "besiegt" : $"nach {t} Bildern entkommen"); } break;
            case 4:
                if (!kill) { if (t == 60) { Next("Ende"); _ctx.Log($"TEST {frame} FERTIG"); } break; }
                var lost = Game.Actors.OfType<Sprite>().FirstOrDefault(s => s.Exists && s.SpriteType == Game.Sprites[SpriteId.FighterShield]);
                if (lost != null && t is 60 or 80) (Game.Link.X, Game.Link.Y) = (lost.X + 26, lost.Y - 6);       // daneben, damit das Licht darauf faellt
                if (lost != null && t is 70 or 100) Shot($"schild{shield}_{t}");
                if (lost != null && t > 120) { Game.Link.X = lost.X; Game.Link.Y = lost.Y - 8; Next($"liegt da seit {t}, Unterart {lost.Subtype}"); }
                break;
            case 5: if (Game.Memory.link_shield_type != 0) { Next("aufgehoben"); _ctx.Log($"TEST {frame} FERTIG"); } break;
        }
        if (t > 900 && _slime < 6) { _ctx.Log($"TEST {frame} FERTIG FEHLER haengt bei {_slime}"); _slime = 99; }
    }

    private static string Spot() => $"{Game.Link.X & 511},{Game.Link.Y & 511} Gebiet {Game.World.Area} unten {Game.Memory.link_is_on_lower_level}/{Game.Memory.link_is_on_lower_level_mirror} Zustand {Game.Link.State} Herzen {Game.Memory.link_health_current}";

    private void Begin(long frame)
    {
        var at = (Game.Launch.Has("GBA_TEST") ? Game.Launch.Get("GBA_TEST") : _tour[0]).Split(',');
        int x = 15, y = 26;
        if (at.Length == 3) (x, y) = (int.Parse(at[1]), int.Parse(at[2]));
        else if (at[0] != Palace.Entrance)
        {
            // an die erste Tuer des Teils
            var (dx, dy) = _mod.Inside(Doors(at[0]).First().From);
            (x, y) = ((dx + 8) / 16, (dy + 16) / 16);
        }
        _mod.Keeper.Free = !Game.Launch.Has("GBA_STORY");           // bei Rundgaengen ist der Weg frei
        _ctx.Log($"TEST {frame} Start in {at[0]} {x},{y}");
        _mod.Go(at[0], x, y);
    }

    // --GBA_STORY=1 nach --GBA_TOUR=88,draussen: vom Gelaender durch die Spalte zum Tuersteher, zu arm, ablehnen, zahlen, durch, hinaus, wieder hinein
    private bool _story;
    private int _act, _time, _hall;

    private int _mothLife, _look;

    private void Story(long frame, string name)
    {
        int t = _time++;
        void Next(string what) { _ctx.Log($"TEST {frame} SZENE {_act} {what} {name} {Spot()} Rubine {Game.Link.Rupees} Tuersteher {_mod.Keeper.IsThere}"); _act++; _time = 0; }
        void Tap(int from, Buttons b) { if (t % 40 >= from && t % 40 < from + 4) _hold |= b; }
        if (t > (Game.Launch.Has("GBA_ZU") ? 260 : 2400)) { _ctx.Log($"TEST {frame} SZENE {_act} FEHLER haengt {Spot()}"); _ctx.Log("TEST FERTIG"); _time = -100000; return; }
        if (_act is 0 or 1 or 4 or 9 or 6 or 7 && Game.Memory.main_module_index == 14) { _time = t; return; }     // Schriftzug abwarten
        switch (_act)
        {
            case 0:                                                      // von der Terrasse durch die Luecke im Gelaender, dann nach rechts, dann hinauf
                if (name == "88") { Game.Link.Rupees = 5; Next("durch die Spalte im Raum, zu arm"); if (Game.Launch.Get("GBA_STORY") == "2") { Game.Link.Rupees = 100; _act = 4; } if (Game.Launch.Get("GBA_STORY") == "3") _act = 6; break; }
                _mod.Keeper.Free = Game.Launch.Get("GBA_STORY") == "3";              // ohne ihn, gleich weiter in die Halle
                int ax = Game.Link.X - 1536, ay = Game.Link.Y - 1536;
                if (t == 40) { Game.Link.X = 1536 + 42 * 16 + 8; Game.Link.Y = 1536 + 22 * 16; }
                if (t < 70) break;
                if (t % 30 == 0) _ctx.Log($"PYRAMIDE {frame} {ax},{ay} {Game.Link.State}");
                if (ay < 28 * 16 + 8) _hold = Buttons.Down; else if (ax < 45 * 16 + 7) _hold = Buttons.Right; else _hold = Buttons.Up;
                if (ax >= 45 * 16 + 7) _hold = Buttons.Up;
                break;
            case 1: if (t is > 30 and < 100) _hold = Buttons.Up; else if (t > 100) Next("steht vor ihm"); break;
            case 2: Tap(20, Buttons.A); if (t > 300) Next("zu arm gefragt"); break;
            case 3: if (t == 0) Game.Link.Rupees = 100; if (t > 80) { if (Game.Memory.main_module_index == 14) Tap(5, Buttons.Down); Tap(20, Buttons.A); } if (t > 340) Next("abgelehnt"); break;
            case 4: if (t == 25 && Game.Launch.Has("GBA_OBEN")) Game.Texts.Show("Link steht unten im Bild, das Feld gehoert nach oben.");      // bleibt offen, nur fuer das Bild
                if (t is > 30 and < 130) _hold = Buttons.Up; if (t > 130) { Next("gegen ihn gelaufen"); if (Game.Launch.Get("GBA_STORY") == "1") { _ctx.Log("TEST FERTIG"); _time = -100000; } } break;
            case 5: Tap(20, Buttons.A); if (!_mod.Keeper.IsThere) Next("bezahlt, er ist weg"); break;
            case 6 when Game.Launch.Has("GBA_SPIEGEL"):                  // weiter in die Halle, dort den Spiegel benutzen: er muss an den Eingang zurueckbringen
                if (_hall == 0) { if (t > 60) _hold = Buttons.Up; if (name == "78" && Game.World.IsPlaying && (Game.Link.Y & 511) < 400) _hall = t; break; }
                _mod.Keeper.Free = false;
                if (t == _hall + 5) { Game.Memory.link_item_mirror = 2; if (Game.Launch.Get("GBA_SPIEGEL") == "L") Textbox.Carry(1623, 20); else if (Game.Launch.Get("GBA_SPIEGEL") is "Own" or "X") Textbox.Carry(1622, 20); else Game.Memory.hud_cur_item = Game.Memory.current_item_y = 20; _ctx.Log($"SPIEGEL {frame} in {name}, Dungeon {Game.Memory.cur_palace_index_x2:X2} Schluessel {Game.Memory.link_num_keys:X2}"); }
                if (t >= _hall + 6 && t < _hall + 10 && name == "78") _hold = Game.Launch.Get("GBA_SPIEGEL") switch { "L" => Buttons.L, "Own" => (Buttons)4096, "X" => Buttons.X, _ => Buttons.Y };
                if (t == _hall + 125) { _ctx.Log($"SPIEGEL {frame} danach in {name}, Dungeon {Game.Memory.cur_palace_index_x2:X2} Schluessel {Game.Memory.link_num_keys:X2} Tuersteher {_mod.Keeper.IsThere} {(name == "88" && _mod.Keeper.IsThere ? "GUT" : "FEHLER")}"); Next("Spiegel"); _ctx.Log("TEST 0 FERTIG"); }
                break;
            case 6: if (t is > 60 and < 90) _hold = Buttons.Up; if (t > 100) Next("Weg frei"); break;
            case 7: _hold = Buttons.Down; if (name == "draussen" && t > 60) Next("hinaus"); break;
            case 8: if (t > 90) { _hold = Buttons.Up; if (name == "88") Next("durch die Spalte hinein"); } break;
            case 9: if (t is > 90 and < 260) _hold = Buttons.Up; if (t > 270) Next("wieder drin, er muss wieder da sein"); break;
            case 10: Tap(20, Buttons.A); if (!_mod.Keeper.IsThere && t > 60) Next("noch einmal bezahlt"); break;
            case 11: _hold = Buttons.Down; if (name == "draussen" && t > 60) Next("noch einmal hinaus"); break;
            case 12: if (t > 120) { Next("Ende"); _ctx.Log("TEST FERTIG"); _time = -100000; } break;
        }
    }

    private static IEnumerable<(Palace.Door From, Palace.Door To)> Doors(string part) =>
        Palace.Ways.SelectMany(w => new[] { (From: w.A, To: w.B), (From: w.B, To: w.A) }).Where(w => w.From.Part == part);

    private bool _exact = true;
    private int _swimX;

    // im Wasserraum: in der Mitte hinauf, oben vor die Treppe. Link gleitet nach, deshalb zaehlt, wo er gleich sein wird
    private void Swim(int x, int y)
    {
        int glide = Math.Clamp((x - _swimX) * 10, -24, 24), want = y > 125 ? 384 : 336, off = want - x - glide;
        _swimX = x;
        if (Math.Abs(off) > 3) _hold |= off > 0 ? Buttons.Right : Buttons.Left;
        if (y > 125 || Math.Abs(want - x) < 5) { _hold |= Buttons.Up; if (_since % 16 < 4) _hold |= Buttons.A; }
    }

    private void Walk(long frame, GbaContentsMod.Place here, string name)
    {
        if (_step >= _tour.Length - 1) return;
        string to = _tour[_step + 1];
        if (name == to)
        {
            _step++; _since = 0; _good++; _path.Clear();
            _ctx.Log($"TEST {frame} OK {_tour[_step - 1]} -> {to} {Spot()}");
            if (_step == _tour.Length - 1 && !Game.Launch.Has("GBA_STORY")) _ctx.Log($"TEST {frame} FERTIG gut {_good} schlecht {_bad}");
            return;
        }
        if (here == null || name != _tour[_step]) { if (++_since > 200) Skip(frame, to, "falscher Ort " + name); return; }
        if (_exact && name != "88")                                  // Rooms.Enter kennt nur 16-Pixel-Kacheln, die Tuerrahmen sind enger
        {
            _exact = false;
            var (ix, iy) = _mod.Inside(Doors(name).First().From);
            (Game.Link.X, Game.Link.Y) = ((Game.Link.X & ~511) + ix, (Game.Link.Y & ~511) + iy);
            return;
        }
        if (Game.Launch.Has("GBA_FACKEL")) Game.Memory.Set_dung_torch_timers(0, (byte)(name == "DD" ? 0xE0 : 0));     // als haette Link sie angezuendet
        if (++_since > 1800 || _stuck > 90) { Skip(frame, to, "kam nicht an"); return; }
        int px = Game.Link.X & 511, py = (Game.Link.Y & 511) + 8;           // Fuesse
        var door = Doors(name).FirstOrDefault(d => d.To.Part == to);
        if (to == "draussen") door = (Palace.WayOut with { Y = 62 }, Palace.WayOut);
        bool warp = door.From == null;
        if (!warp && door.From.Side == Facing.Right) door.From = door.From with { X = _mod.Outer(door.From) - 1 };     // die Fuesse sind zwei Kacheln breit
        if (name == "DD" && to == "CDb" && Game.Memory.link_is_in_deep_water != 0) { Swim(px, py - 8); return; }
        if (_since % 12 == 1) _path = Path(here, (px + 4) / 8, (py + 4) / 8, door.From, warp);
        _stuck = _path.Count == 0 ? _stuck + 1 : 0;
        if (_path.Count == 0) { if (_since % 60 == 1) _ctx.Log($"TEST {frame} kein Weg in {name} nach {to} von {Spot()}"); return; }
        while (_path.Count > 1 && Math.Abs(_path[0].X * 8 - px) < 3 && Math.Abs(_path[0].Y * 8 - py) < 3) _path.RemoveAt(0);
        int dx = _path[0].X * 8 - px, dy = _path[0].Y * 8 - py;
        if (dx >= 2) _hold |= Buttons.Right; else if (dx <= -2) _hold |= Buttons.Left;
        if (dy >= 2) _hold |= Buttons.Down; else if (dy <= -2) _hold |= Buttons.Up;
        if (_path.Count == 1 && !warp && Math.Abs(dx) < 3 && Math.Abs(dy) < 3 || _hold == 0)
            _hold = warp ? 0 : door.From.Side switch { Facing.Up => Buttons.Up, Facing.Down => Buttons.Down, Facing.Left => Buttons.Left, _ => Buttons.Right };
    }

    private void Skip(long frame, string to, string why)
    {
        _bad++; _since = 0; _stuck = 0; _step++; _path.Clear(); _exact = true;
        _ctx.Log($"TEST {frame} FEHLER {_tour[_step - 1]} -> {to}: {why} {Spot()}");
        var (x, y) = _mod.Inside(Doors(to).First().From);
        _mod.Go(to, (x + 8) / 16, (y + 16) / 16);
    }

    // kuerzester Weg fuer Links Fuesse (2 x 2 Kacheln); in BDa verbinden die Treppen zwei Stockwerke
    private static List<(int X, int Y)> Path(GbaContentsMod.Place here, int x, int y, Palace.Door to, bool warp)
    {
        bool two = here.Part.Name == "BDa";
        bool Free(int level, int cx, int cy)
        {
            if (cx < 0 || cy < 0 || cx > 62 || cy > 62) return false;
            var kinds = level == 0 ? here.Kinds : here.LowKinds;
            for (int j = 0; j < 2; j++)
                for (int i = 0; i < 2; i++)
                    if (kinds[(cy + j) * 64 + cx + i] is not (0 or 0x08 or 0x0A or 0x09 or 0x0E or 0x22 or 0x6A or 0x1D or 0x1E or 0x3D or 0x3E or 0x4B or 0x8E)) return false;
            return true;
        }
        bool Goal(int cx, int cy) => warp ? here.Read.Warps[0] == (cx, cy) : (cx, cy) == (to.X, to.Y);
        var start = (L: two && Game.Memory.link_is_on_lower_level != 0 ? 1 : 0, X: x, Y: y);
        var from = new Dictionary<(int L, int X, int Y), (int L, int X, int Y)> { [start] = start };
        var queue = new Queue<(int L, int X, int Y)>();
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var n = queue.Dequeue();
            if (n.L == 0 && Goal(n.X, n.Y))
            {
                var path = new List<(int, int)>();
                for (; n != start; n = from[n]) path.Insert(0, (n.X, n.Y));
                if (path.Count == 0) path.Add((n.X, n.Y));
                return path;
            }
            void Try((int L, int X, int Y) m) { if (!from.ContainsKey(m) && Free(m.L, m.X, m.Y)) { from[m] = n; queue.Enqueue(m); } }
            Try((n.L, n.X + 1, n.Y)); Try((n.L, n.X - 1, n.Y)); Try((n.L, n.X, n.Y + 1)); Try((n.L, n.X, n.Y - 1));
            if (two && Palace.Steps.Any(s => s.Part == "BDa" && n.X == s.X + 1 && n.Y >= s.Y && n.Y < s.Y + 3)) Try((1 - n.L, n.X, n.Y));
        }
        if (!s_told.Add(here.Part.Name)) return new();
        for (int j = 0; j < 64; j++) s_ctx.Log($"KARTE {here.Part.Name} {j:00} " + string.Concat(Enumerable.Range(0, 64).Select(i => from.ContainsKey((0, i, j)) ? "+" : here.Kinds[j * 64 + i] is 1 or 2 or 4 ? "#" : here.Kinds[j * 64 + i] == 0 ? "." : ((char)('A' + here.Kinds[j * 64 + i] % 26)).ToString())));
        return new();
    }

    private static readonly HashSet<string> s_told = new();
    private static ModContext s_ctx;
}
