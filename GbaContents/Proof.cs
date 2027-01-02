using Triforge.Api;

namespace GbaContents;

/// <summary>Nur fuer Testlaeufe der Punkte aus EnemyRules, SmallLooks, Flashes, DarkRooms und den Nachbarn: --GBA_PROBE=gegner, grafik, kampf, dunkel. Stellt jede Szene her, einmal mit Schalter aus, einmal an.</summary>
internal sealed class Proof(ModContext ctx, EnemyRules enemies, SmallLooks small, Flashes flashes, Func<GbaColors> colors)
{
    private IEnumerator<int> _run;
    private Buttons _held;
    private int _wait, _play;

    public static bool Wanted => Game.Launch.Has("GBA_PROBE");

    public void Start() => Game.Events.Input.Read.Subscribe(e => { if (_run != null) e.Held = _held; });

    public void Frame()
    {
        if (Game.Launch.Get("GBA_PROBE") == "vorspann") { Intro(); return; }
        if (_run == null)
        {
            if (!Game.World.IsPlaying || ++_play < 90) return;
            _run = Game.Launch.Get("GBA_PROBE") switch { "gegner" => Enemies(), "grafik" => Looks(), "kampf" => Fight(), "dunkel" => Darkness(), "sperre" => Gate(), "bombe" => Bomb(), "ganon" => Ganon(), "wasser" => Water(), "zustand" => State(), "berg" => Mountain(), "freien" => Open(), "schau" => Look(), "reise" => Journey(), "karte" => Map(), _ => throw new ArgumentException("GBA_PROBE") };
        }
        if (_wait-- > 0) return;
        if (_run.MoveNext()) _wait = _run.Current - 1; else { _wait = int.MaxValue; ctx.Log("TEST PROBE FERTIG"); }
    }

    private void Say(string what) => ctx.Log("PROBE " + what);
    // der Vorspann ohne eine Taste: jede Szene alle 90 Bilder (--GBA_ART=aus oder an)
    private int _scene = -1, _since, _seen;
    private void Intro()
    {
        var m = Game.Memory;
        if (m.main_module_index != 20) { if (_seen > 600 && _scene != -2) { _scene = -2; ctx.Log("TEST PROBE FERTIG"); } return; }
        _seen++;
        int scene = m.attract_sequence * 100 + m.submodule_index;
        if (scene != _scene) { Say($"Vorspann: Folge {m.attract_sequence}, Schritt {m.submodule_index}, Bild {m.attract_next_legend_gfx}"); _scene = scene; _since = 0; }
        if (_since++ % 90 == 60) SelfTest.Shot($"v{_seen:00000}_{m.attract_sequence}_{m.submodule_index}_{(Game.Launch.Has("GBA_ART") ? Game.Launch.Get("GBA_ART") : "aus")}");
    }

    private static Sprite Put(int type, int x, int y, Action<Sprite> set = null) => Game.Sprites[(SpriteId)type].Spawn(x, y, s => set?.Invoke(s));
    private static void Hold(int place) { Game.Memory.hud_cur_item = (byte)place; Inner.Method("Hud", "Hud_UpdateEquippedItem", 0)?.Invoke(null, null); }
    private static string On(bool on) => on ? "an" : "aus";
    private static void Clean(params Sprite[] all) { foreach (var s in all) if (s is { Exists: true }) s.Remove(); }

    private IEnumerator<int> Enemies()
    {
        var m = Game.Memory;
        foreach (var s in Game.Actors.OfType<Sprite>().ToArray()) s.Remove();
        foreach (bool on in new[] { false, true })
        {
            enemies.Moth = enemies.Quiet = enemies.Geldmen = enemies.Goriyas = enemies.Rising = enemies.Crows = on;
            yield return 4;
            // Kraehe: wie lange bleibt sie im Anflug (Zustand 2)?
            int x = Game.Link.X + 48; x = x & ~31 | 16;
            var crow = Put(0x00, x, Game.Link.Y - 40);
            int dive = 0;
            for (int i = 0; i < 460 && crow is { Exists: true } && crow.AiState < 3; i++) { if (crow.AiState == 2) dive++; yield return 1; }
            Say($"Kraehe {On(on)}: A {crow?.VarA}, {dive} Bilder im Anflug, danach Zustand {crow?.AiState}");
            Clean(crow); yield return 2;
            // Geldmann: Pause zwischen Verschwinden und naechstem Auftauchen
            var sand = Put(0x4C, Game.Link.X + 40, Game.Link.Y + 24);
            int before = -1, pause = -1;
            for (int i = 0; i < 420 && sand is { Exists: true }; i++)
            {
                if (before == 4 && sand.AiState == 0) pause = 0; else if (pause >= 0 && sand.AiState == 0) pause++; else if (pause >= 0) break;
                before = sand.AiState;
                yield return 1;
            }
            Say($"Geldmann {On(on)}: {pause} Bilder unter dem Sand");
            Clean(sand); yield return 2;
            // Skelett aus dem Ostpalast
            var bones = Put(0xA7, Game.Link.X + 56, Game.Link.Y, s => { s.VarE = 1; s.Timer = 24; });
            var through = new List<string>();
            for (int i = 0; i < 40 && bones is { Exists: true }; i++) { if (i % 6 == 0) through.Add($"{bones.Timer}/{bones.VarE}:{(bones.IgnoresProjectiles ? "durch" : "trifft")}"); yield return 1; }
            Say($"Skelett {On(on)}: {string.Join(" ", through)}");
            Clean(bones); yield return 2;
            // Mothula: goldenes Schwert
            foreach (int sword in new[] { 3, 4 })
            {
                m.link_sword_type = (byte)sword;
                _held = Buttons.Down; yield return 3; _held = 0; yield return 12;
                var moth = Put(0x88, Game.Link.X, Game.Link.Y + 26, s => { s.Harmless = true; s.Behavior = Behavior.From(a => { ((Sprite)a).CheckContactWithLink(); }); });
                yield return 3;
                int health = moth.Health, least = health;
                _held = Buttons.B; yield return 4; _held = 0;
                for (int i = 0; i < 24; i++) { yield return 1; if (moth.Exists) least = Math.Min(least, moth.Health); }
                Say($"Mothula {On(on)}: Schwert {sword}, Leben {health} -> {(moth.Exists ? least : 0)}, Klasse {m.damage_type_determiner}");
                Clean(moth); yield return 20;
            }
            // Y, waehrend ein Boss stirbt
            Hold(1);
            foreach (int dies in new[] { 1, 0 })
            {
                m.flag_block_link_menu = (byte)dies;
                int shots = 0;
                _held = Buttons.Y;
                for (int i = 0; i < 24; i++) { yield return 1; if (Enumerable.Range(0, 5).Any(a => m.ancilla_type[a] == 9)) shots++; if (i == 6) _held = 0; }
                Say($"Bogen {On(on)}, Merker {dies}: Pfeil in {shots} Bildern zu sehen");
                for (int a = 0; a < 5; a++) if (m.ancilla_type[a] == 9) m.ancilla_type[a] = 0;
                m.flag_block_link_menu = 0;
                yield return 20;
            }
            // Goriya: Link drueckt gegen etwas (ein Helfer setzt das Byte, das sonst Link beim Schieben setzt, bevor die Figur an der Reihe ist)
            var helper = Put(0x0B, Game.Link.X + 200, Game.Link.Y, s => s.Behavior = Behavior.From(_ => Game.Memory.bitmask_of_dragstate = 4));
            var goriya = Put(0x84, Game.Link.X + 40, Game.Link.Y - 32, s => s.VarB = 1);
            yield return 2;
            goriya.VarB = 1;
            int fromX = goriya.X, fromY = goriya.Y;
            _held = Buttons.Down;
            for (int i = 0; i < 30; i++) yield return 1;
            _held = 0;
            Say($"Goriya {On(on)}: Platz {goriya.Slot} hinter {helper?.Slot}, Weg {goriya.X - fromX},{goriya.Y - fromY} waehrend Link schiebt (30 Bilder nach unten)");
            Clean(goriya, helper);
            m.bitmask_of_dragstate = 0;
            _held = Buttons.Up; yield return 30; _held = 0; yield return 4;
            // dasselbe, waehrend das Schwert trifft
            helper = Put(0x0B, Game.Link.X + 200, Game.Link.Y, s => s.Behavior = Behavior.From(_ => Game.Memory.set_when_damaging_enemies = 16));
            goriya = Put(0x84, Game.Link.X + 40, Game.Link.Y - 32);
            yield return 2;
            goriya.VarB = 1; (fromX, fromY) = (goriya.X, goriya.Y);
            _held = Buttons.Down; yield return 30; _held = 0;
            Say($"Goriya {On(on)}: Weg {goriya.X - fromX},{goriya.Y - fromY} waehrend Links Schwert trifft (30 Bilder nach unten)");
            Clean(goriya, helper);
            _held = Buttons.Up; yield return 30; _held = 0; yield return 4;
        }
    }

    private IEnumerator<int> Looks()
    {
        var m = Game.Memory;
        foreach (var s in Game.Actors.OfType<Sprite>().ToArray()) s.Remove();
        foreach (bool on in new[] { false, true })
        {
            small.Stones = small.Blink = small.Grows = small.Seal = small.NoDust = on;
            flashes.EtherFlash = !on;
            yield return 4;
            var stone = Put(0x0C, Game.Link.X + 40, Game.Link.Y);
            stone.State = SpriteState.Dying; stone.Timer = 31;
            yield return 8;
            SelfTest.Shot($"stein_{On(on)}");
            Say($"Stein {On(on)}: " + Tiles(stone, 24));
            yield return 24; Clean(stone);
            // die grosse Bombe folgt Link
            m.follower_indicator = 13;
            Inner.Method("LoadGfx", "LoadFollowerGraphics", 0)?.Invoke(null, null);
            Inner.Method("Tagalong", "Follower_Initialize", 0)?.Invoke(null, null);
            _held = on ? Buttons.Left : Buttons.Right; yield return 50; _held = 0;
            for (int i = 0; i < 8; i++) { yield return 32; SelfTest.Shot($"gross_{On(on)}_{i}"); }
            _held = Buttons.A; yield return 4; _held = 0; yield return 4;
            Say($"Grosse Bombe {On(on)}: abgestellt {m.follower_dropped}, Zaehler {m.super_bomb_indicator_unk2}.{m.super_bomb_indicator_unk1}");
            m.super_bomb_indicator_unk2 = 1; m.super_bomb_indicator_unk1 = 60;
            _held = Buttons.Up; yield return 20; _held = 0;
            SelfTest.Shot($"gross_{On(on)}_waechst20"); yield return 32; SelfTest.Shot($"gross_{On(on)}_waechst52");
            yield return 120;
            m.follower_indicator = 0; m.follower_dropped = 0;
            // Aether
            m.link_item_ether_medallion = 1; Hold(9); m.link_magic_power = 0x80; m.link_sword_type = 2;
            _held = Buttons.Y; yield return 6; _held = 0;
            for (int i = 0; i < 260; i++) { if (i is 60 or 90 or 110 or 130 or 150 or 180) { SelfTest.Shot($"aether_{On(on)}_{i}"); Say($"Aether {i} weiss {(flashes.EtherFlash ? "an" : "aus")}: Ancilla {string.Join(",", Enumerable.Range(0, 5).Select(a => m.ancilla_type[a].ToString("X2")))} Farben {m.main_palette_buffer[0]:X4} {m.main_palette_buffer[40]:X4} gezeigt {Ppu.Colors?[0]:X4} {Ppu.Colors?[40]:X4}"); } yield return 1; }
        }
    }

    private static bool Near(Sprite s, Ppu.Piece p, int far) => Math.Abs(p.X - (s.X - Game.Memory.BG2HOFS_copy2)) <= far && Math.Abs(p.Y - (s.Y - s.Z - Game.Memory.BG2VOFS_copy2)) <= far;
    private static string Tiles(Sprite s, int far) => string.Join(" ", Ppu.Pieces().Where(p => Near(s, p, far)).Select(p => $"{p.Tile:X3}r{p.Flags >> 1 & 7}"));

    // vor Agahnims Turm (a:1b:32:11:0)
    private IEnumerator<int> Gate()
    {
        var m = Game.Memory;
        foreach (bool on in new[] { false, true })
        {
            small.Seal = on;
            yield return 20;
            var gate = Game.Actors.OfType<Sprite>().FirstOrDefault(s => Game.Memory.sprite_type[s.Slot] == 0x40);
            if (gate == null) { Say("keine Sperre hier"); yield break; }
            for (int i = 0; i < 8; i++) { Say($"Sperre {On(on)} Bild {m.frame_counter & 7}: {Tiles(gate, 48)}"); SelfTest.Shot($"sperre_{On(on)}_{i}"); yield return 1; }
            yield return 30; SelfTest.Shot($"sperre_{On(on)}_9");
        }
    }

    // Die Weltkarte herangezoomt am linken und rechten Rand
    private IEnumerator<int> Map()
    {
        var m = Game.Memory;
        _held = Buttons.X; yield return 4; _held = 0; yield return 90;
        Say($"Karte: Modul {m.main_module_index}/{m.submodule_index}, nah {m.overworld_map_flags}, Stand {m.overworld_map_state}, Versatz {(short)m.BG1HOFS_copy2}");
        foreach (bool on in new[] { false, true })
        {
            ctx.Settings.Set("MapEdge", on);
            foreach (var way in new[] { Buttons.Left, Buttons.Right })
            {
                _held = way; yield return 330; _held = 0; yield return 12;
                for (int i = 0; i < 3; i++)
                {
                    SelfTest.Shot($"karte_{On(on)}_{way}{i}");
                    Say($"Karte {On(on)} {way}: Versatz {(short)m.BG1HOFS_copy2}, Ebene {(Ppu.Plane == null ? "-" : string.Join(" ", Ppu.Plane.Cast<object>()))}, Zeichen {string.Join(" ", Ppu.Pieces().Select(p => $"{p.Tile:X}@{p.X},{p.Y}"))}");
                    yield return 11;
                }
            }
            _held = Buttons.Left; yield return 110; _held = 0; yield return 12;
            for (int i = 0; i < 3; i++) { SelfTest.Shot($"karte_{On(on)}_mitte{i}"); yield return 11; }
        }
    }

    // die Bombe der Bombensoldaten, wo ihre Bilder geladen sind (a:1b:14:30:2)
    private IEnumerator<int> Bomb()
    {
        foreach (var s in Game.Actors.OfType<Sprite>().ToArray()) s.Remove();
        foreach (bool on in new[] { false, true })
        {
            small.Blink = small.Grows = on;
            yield return 4;
            var bomb = Put(0x4A, Game.Link.X + 40, Game.Link.Y, s => { s.VarC = 1; s.Timer2 = 150; s.Frame = 1; s.VelocityX = s.VelocityY = 0; });
            for (int i = 0; i < 4; i++) { yield return 22; SelfTest.Shot($"bombe_{On(on)}_liegt{i}"); Say($"Bombe {On(on)} liegt: Groesse {bomb.Scale:0.00}"); }
            string rows = "";
            for (int i = 0; i < 48 && bomb.Exists && bomb.VarC == 1; i++) { rows += Ppu.Pieces().Where(p => Near(bomb, p, 4)).Select(p => p.Flags >> 1 & 7).FirstOrDefault(9); SelfTest.Shot($"bombe_{On(on)}_{i:00}"); yield return 1; }
            Say($"Bombe {On(on)}: Farbreihe je Bild {rows}, Groesse {(small.Grows ? bomb.Scale : 1):0.00}");
            Clean(bomb); yield return 40;
        }
    }

    // Ganon (r:0:24:12:0, --TF_CODEVERSION=us): er blinzelt gerade, wenn die Zeit der rechten Fackel ablaeuft
    private IEnumerator<int> Ganon()
    {
        var m = Game.Memory;
        foreach (bool on in new[] { false, true })
        {
            ctx.Settings.Set("GanonTorches", on);
            yield return 30;
            var ganon = Game.Actors.OfType<Sprite>().FirstOrDefault(s => m.sprite_type[s.Slot] == 0xD6);
            if (ganon == null) { Say("kein Ganon hier"); yield break; }
            int k = ganon.Slot;
            for (int i = 0; i < 2; i++) { m.byte_7E0333 = (byte)(0xC0 + i); Inner.Method("Misc", "Dungeon_LightTorch", 0)?.Invoke(null, null); yield return 40; }
            int before = m.dung_num_lit_torches;
            SelfTest.Shot($"ganon_{On(on)}_vorher");
            m.sprite_delay_aux2[k] = 20; m.sprite_delay_aux1[k] = 0;
            yield return 8;                                          // die linke ist jetzt aus
            m.sprite_delay_aux1[k] = 30;
            yield return 60;
            Say($"Ganon {On(on)}: Fackeln vorher {before}, nachher {m.dung_num_lit_torches} (Zustand {m.sprite_ai_state[k]}, Zeiten {m.sprite_delay_aux1[k]}/{m.sprite_delay_aux2[k]})");
            SelfTest.Shot($"ganon_{On(on)}_nachher");
        }
    }

    // eine Bombe im flachen Wasser
    private IEnumerator<int> Water()
    {
        var (startX, startY) = (Game.Link.X, Game.Link.Y);
        foreach (bool on in new[] { false, true })
        {
            ctx.Settings.Set("BombShadow", on);
            (Game.Link.X, Game.Link.Y) = (startX, startY);
            yield return 20;
            var bomb = Game.Ancillas[(AncillaId)7].LaunchFromLink();
            _held = Buttons.Up; yield return 16; _held = 0; yield return 12;
            SelfTest.Shot($"wasser_{On(on)}");
            Say($"Bombe im Wasser {On(on)}: Art der Bombe {(bomb == null ? 0 : Game.Memory.ancilla_tile_attr[bomb.Slot])}, {(bomb == null ? "keine Bombe" : $"Bilder {string.Join(" ", Ppu.Pieces().Where(p => Math.Abs(p.X + 4 - bomb.X + Game.Memory.BG2HOFS_copy2) < 20 && Math.Abs(p.Y + 4 - bomb.Y + Game.Memory.BG2VOFS_copy2) < 20).Select(p => p.Tile.ToString("X3")))}")}");
            yield return 200;
        }
    }

    // welche Kacheln der Karten (Speicher oder, draussen, Bildspeicher) benutzen diese Farben wirklich?
    private static string Users(ushort[] colors, int from, int second, bool memory, int fixedAt = -1)
    {
        var m = Game.Memory;
        int at = fixedAt >= 0 ? fixedAt : Enumerable.Range(0, 128 - colors.Length).FirstOrDefault(i => colors.Select((c, k) => m.main_palette_buffer[i + k] == c).All(x => x), -1);
        if (at < 0) return "diese Farben sind hier nicht geladen";
        if (Ppu.Video is not { } video) return "kein Bildspeicher";
        int row = at >> 4, first = at & 15, last = first + colors.Length - 1, words = 0, points = 0; string where = "";
        foreach (int map in new[] { from, second })
            for (int i = 0; i < 4096; i++)
            {
                int w = memory ? m.Byte(map + i * 2) | m.Byte(map + i * 2 + 1) << 8 : video[map + i];
                if ((w >> 10 & 7) != row) continue;
                int tile = 0x2000 + (w & 0x3FF) * 16, here = 0;
                for (int k = 0; k < 64; k++)
                {
                    int bit = k & 7, low = video[tile + (k >> 3)], high = video[tile + 8 + (k >> 3)];
                    int c = low >> bit & 1 | (low >> bit + 8 & 1) << 1 | (high >> bit & 1) << 2 | (high >> bit + 8 & 1) << 3;
                    if (c >= first && c <= last) here++;
                }
                if (here == 0) continue;
                if (words++ < 4) where += $" {i & 63},{i >> 6}:{w:X4}";
                points += here;
            }
        return $"Farben an Stelle {at} (Reihe {row}, {first} bis {last}): {words} Kacheln mit {points} Punkten benutzen sie,{where}";
    }

    private static List<(int X, int Y)> Signs()
    {
        var to = new List<(int, int)>();
        if (Ppu.Video is not { } video) return to;
        var m = Game.Memory;
        var tiles = new HashSet<int>();
        foreach (int sheet in new[] { 0x19, 0x1A })
        {
            var raw = Game.Graphics.BackgroundSheets[(BackgroundSheetId)sheet].Raw.ToArray();
            if (raw.Length != 0x600) continue;
            for (int n = 40; n < 0x400; n += 64)
                if (Enumerable.Range(0, 8).All(y => video[0x2000 + n * 16 + y] == (raw[960 + y * 2] | raw[961 + y * 2] << 8) && (video[0x2000 + n * 16 + 8 + y] & 255) == raw[976 + y])) tiles.Add(n);
        }
        foreach (int map in new[] { 0x2000, 0x4000 })
            for (int i = 0; i < 4096; i++) if (tiles.Contains((m.Byte(map + i * 2) | m.Byte(map + i * 2 + 1) << 8) & 0x3FF)) to.Add((i & 63, i >> 6));
        return to;
    }

    // das oberste Farbbit im Freien: an und aus an derselben Stelle umgeschaltet, dann ueber die Grenze in das naechste Gebiet (--GBA_GEH=Down) und zurueck. Die Kacheln im Bildspeicher gehen in Dateien, verglichen wird ausserhalb (vram.py)
    private IEnumerator<int> Open()
    {
        var m = Game.Memory; int n = 0;
        string Kept(string what)
        {
            var video = Ppu.Video; var b = new byte[0x4000]; for (int i = 0; i < 0x2000; i++) { b[2 * i] = (byte)video[0x2000 + i]; b[2 * i + 1] = (byte)(video[0x2000 + i] >> 8); }
            string name = $"{++n:00}_{m.overworld_screen_index:X2}_{what}_{m.main_tile_theme_index:X2}{m.aux_bg_subset_0:X2}{m.aux_bg_subset_1:X2}{m.aux_bg_subset_2:X2}{m.aux_bg_subset_3:X2}";
            File.WriteAllBytes(Path.Combine(Game.Launch.Get("GBA_BILDER"), name + ".vram"), b);
            int world = (int)Inner.Field("OpenWorld", "s_world").GetValue(null); using var banks = new BinaryWriter(File.Create(Path.Combine(Game.Launch.Get("GBA_BILDER"), name + ".bank")));
            if (world >= 0) foreach (var (bank, area) in Inner.Table("OpenWorld", "s_banks").Cast<object>().Select((x, i) => (x, i)))
                if (bank?.GetType().GetField("BgChars").GetValue(bank) is ushort[] chars) { banks.Write((short)(area | world)); banks.Write(Convert.ToInt16(Inner.Method("Overworld", "AuxThemeOf", 1).Invoke(null, new object[] { area | world }))); foreach (ushort w in chars.Take(4096)) banks.Write(w); }
            return $"Freien {name}: {RockSpots.Changed} Kacheln anders als auf dem SNES, Modul {m.main_module_index}/{m.submodule_index}, Link {Game.Link.X & 511},{Game.Link.Y & 511} in {(Game.Link.Y >> 9) * 8 + (Game.Link.X >> 9):X2}";
        }
        if (Game.Launch.Has("GBA_ROMS"))
            foreach (var path in Directory.GetFiles(Game.Launch.Get("GBA_ROMS"), "rom.gba", SearchOption.AllDirectories))
            {
                var all = GbaRom.Open(File.ReadAllBytes(path), out _) is { } rom ? (rom.Region.ToString(), rom.Shades()) : ("?", new ushort[0x258]);
                Say($"ROM {all.Item1}: {(all.Item2.Length - 0x258) / 17} Kacheln, Pruefsumme {Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(System.Runtime.InteropServices.MemoryMarshal.AsBytes<ushort>(all.Item2)))[..8]}");
            }
        yield return 40;
        foreach (int on in new[] { 0, 1, 0, 1 })
        {
            Set($"GbaColors:{on}"); yield return n < 2 ? 40 : 2;                          // die beiden letzten Male: wirkt es sofort?
            SelfTest.Shot($"freien_{m.overworld_screen_index:X2}_{n + 1}_{(on == 1 ? "an" : "aus")}"); Say(Kept(on == 1 ? "an" : "aus")); yield return 10;
        }
        if (!Game.Launch.Has("GBA_GEH")) yield break;
        var to = Enum.Parse<Buttons>(Game.Launch.Get("GBA_GEH")); var back = to switch { Buttons.Down => Buttons.Up, Buttons.Up => Buttons.Down, Buttons.Left => Buttons.Right, _ => Buttons.Left };
        foreach (var (way, on) in new[] { (to, 1), (back, 0), (to, 0), (back, 1) })
        {
            Set($"GbaColors:{on}"); yield return 20;
            foreach (var x in Game.Actors.OfType<Sprite>().ToArray()) x.Remove();
            int from = m.overworld_screen_index; _held = way;
            for (int i = 0; i < 300 && m.overworld_screen_index == from; i++) yield return 1;
            for (int i = 0; i < 200 && m.submodule_index != 0; i++) { if (i % 24 == 23) Say(Kept("wechsel" + (on == 1 ? "an" : "aus"))); yield return 1; }
            yield return 100; _held = 0; yield return 12;              // in der offenen Welt kommen die Blaetter des neuen Gebiets erst ein Stueck hinter der Grenze
            SelfTest.Shot($"freien_{m.overworld_screen_index:X2}_nach_{n + 1}_{(on == 1 ? "an" : "aus")}"); Say(Kept(on == 1 ? "an" : "aus")); yield return 10;
        }
    }

    // die eine andere Farbe am Todesberg (a:03, a:05, a:07)
    private IEnumerator<int> Mountain()
    {
        var m = Game.Memory;
        yield return 40;
        SelfTest.Shot($"berg_{m.overworld_screen_index:X2}"); yield return 10;
        Say($"Gebiet {m.overworld_screen_index:X2}, GBA-Farben {(int)colors().Chosen}: Farbe 118 {m.main_palette_buffer[118]:X4}; " + Users(new ushort[1], 0x0000, 0x1000, false, 118));
    }

    private static void Slot(int what) => Type.GetType("Triforge.ZeldaGame.ZeldaRtl, Triforge.Game")?.GetMethod("SaveLoadSlot", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)?.Invoke(null, new object[] { what, 10 });

    // die grosse Bombe als Begleiterin in einem gespeicherten Zustand (a:2c:20:27:2): mit Schalter an gespeichert, mit Schalter aus und ohne Bombe geladen
    private IEnumerator<int> State()
    {
        var m = Game.Memory;
        foreach (var s in Game.Actors.OfType<Sprite>().ToArray()) s.Remove();
        int Full() => Enumerable.Range(0, 0x400).Count(i => m.Byte(0xB940 + i) != 0);
        string Seen() => $"Begleiter {m.follower_indicator}, {Full()} Bytes Bild im Speicher, Stuecke {string.Join(" ", Ppu.Pieces().Where(p => (p.Tile & 0xFF) == 0x22 && p.Size == 16).Select(p => $"{p.Index}@{p.X},{p.Y}"))}";
        small.Grows = true;
        m.follower_indicator = 13;
        Inner.Method("LoadGfx", "LoadFollowerGraphics", 0)?.Invoke(null, null);
        Inner.Method("Tagalong", "Follower_Initialize", 0)?.Invoke(null, null);
        _held = Buttons.Left; yield return 50; _held = 0; yield return 30;
        Say("Zustand mit Bombe, an: " + Seen()); SelfTest.Shot("zustand_bombe_an"); yield return 6;
        Slot(0); yield return 10;
        m.follower_indicator = 0; small.Grows = false; yield return 40;
        Say("Zustand ohne Bombe, aus: " + Seen()); SelfTest.Shot("zustand_bombe_ohne"); yield return 6;
        Slot(1); yield return 40;
        Say("Zustand geladen, aus: " + Seen()); SelfTest.Shot("zustand_bombe_geladen_aus"); yield return 6;
        small.Grows = true; yield return 30;
        Say("Zustand geladen, wieder an: " + Seen()); SelfTest.Shot("zustand_bombe_geladen_an"); yield return 6;
        _held = Buttons.Start; yield return 4; _held = 0; yield return 60;
        Say($"Menue offen, an: Modul {m.main_module_index}, " + Seen()); SelfTest.Shot("zustand_bombe_menue"); yield return 6;
        _held = Buttons.Start; yield return 4; _held = 0; yield return 60;
    }

    // ein dunkler Raum: Kegel im Raum um- und zurueckschalten, Zustaende ueber Kreuz laden. Nach "aus" muss jedes Mal dasselbe dastehen wie beim Betreten
    private IEnumerable<int> DarkState(string rest)
    {
        var m = Game.Memory;
        string Now() => $"TS {m.TS_copy}, Kegel {m.hdr_dungeon_dark_with_lantern}, Farbe {m.COLDATA_copy0:X2} {m.COLDATA_copy1:X2} {m.COLDATA_copy2:X2}, Stufe {m.overworld_fixed_color_plusminus}, schwarze Ebene {LampCone.Shown}";
        IEnumerable<int> Step(string name, int wait = 30) { yield return wait; Say($"Zustand {name}: {Now()}"); SelfTest.Shot($"zustand_{name}"); yield return 8; }
        const string gba = "DarkRoomCone:1,ConeStays:1,KodongoFire:1";
        for (int lit = 0; lit < 2; lit++)
        {
            foreach (int i in Go(0x21, 8, 13, rest)) yield return i;
            if (lit == 1) { m.byte_7E0333 = 0xC0; Inner.Method("Misc", "Dungeon_LightTorch", 0)?.Invoke(null, null); yield return 60; }
            foreach (int i in Step($"{lit}_betreten_aus")) yield return i;
            Slot(0); yield return 10;                                // ohne den Kegel gespeichert
            Set(gba); foreach (int i in Step($"{lit}_im_raum_an")) yield return i;
            Set(rest); foreach (int i in Step($"{lit}_im_raum_aus")) yield return i;
            Set(gba); yield return 20;
            Slot(1); foreach (int i in Step($"{lit}_geladen_an")) yield return i;
            Slot(0); yield return 10;                                // mit dem Kegel gespeichert
            Set(rest); yield return 20;
            Slot(1); foreach (int i in Step($"{lit}_geladen_aus")) yield return i;
            foreach (int i in Go(0x104, 24, 27, rest)) yield return i;
        }
        byte torch = m.link_item_torch;                             // ohne Lampe
        m.link_item_torch = 0;
        foreach (int i in Go(0x21, 8, 13, rest)) yield return i;
        foreach (int i in Step("ohne_lampe_aus")) yield return i;
        Set(gba); foreach (int i in Step("ohne_lampe_an")) yield return i;
        Set(rest); foreach (int i in Step("ohne_lampe_zurueck")) yield return i;
        m.link_item_torch = torch;
    }

    // nur ein Bild des Ortes
    private IEnumerator<int> Look()
    {
        string mode = Game.Launch.Has("GBA_ART") ? Game.Launch.Get("GBA_ART") : "aus";
        yield return 60; SelfTest.Shot($"schau_{mode}"); yield return 12;
        Say($"Ort {(Game.World.IsIndoors ? "Raum " + Game.Memory.dungeon_room_index.ToString("X3") : "Gebiet " + Game.Memory.overworld_screen_index.ToString("X2"))} {mode}");
    }

    // drinnen: Agahnims Blitze und der Staub einer gesprengten Wand
    private IEnumerator<int> Fight()
    {
        var m = Game.Memory;
        for (int i = 0; i < 40 && m.main_module_index == 14; i++) { _held = Buttons.A; yield return 3; _held = 0; yield return 12; }      // Agahnims Begruessung
        foreach (var s in Game.Actors.OfType<Sprite>().ToArray()) s.Remove();
        yield return 10;
        foreach (bool on in new[] { false, true })
        {
            flashes.Storm = small.NoDust = on;
            yield return 4;
            var mage = Put(0x0B, Game.Link.X, Game.Link.Y - 64, s => s.Behavior = Behaviors.Still());
            Inner.Method("SpriteMain", "Sprite_SpawnLightning", 1)?.Invoke(null, new object[] { mage.Slot });
            var seen = new List<string>();
            for (int i = 0; i < 60; i++) { if (i % 4 == 1) seen.Add($"{Ppu.Colors?.Skip(32).Take(96).Sum(c => (c & 31) + (c >> 5 & 31) + (c >> 10 & 31))}"); if (i is 5 or 6 or 7 or 8 or 20) SelfTest.Shot($"blitz_{On(on)}_{i:00}"); yield return 1; }
            Say($"Blitz {On(on)}: Helligkeit aller Bodenfarben (sonst {Enumerable.Range(32, 96).Sum(i => (m.main_palette_buffer[i] & 31) + (m.main_palette_buffer[i] >> 5 & 31) + (m.main_palette_buffer[i] >> 10 & 31))}) {string.Join(" ", seen)}");
            Clean(mage);
            foreach (var s in Game.Actors.OfType<Sprite>().ToArray()) s.Remove();
            yield return 20;
            // der Ort des Staubs steht im Feld der aufgesprengten Tuer
            for (int k = 0; k < 2; k++) { m.door_debris_x[k] = (ushort)(m.link_x_coord + 24); m.door_debris_y[k] = (ushort)(m.link_y_coord - 24); m.door_debris_direction[k] = 0; }
            Inner.Method("Ancilla", "AncillaAdd_DoorDebris", 0)?.Invoke(null, null);
            for (int i = 0; i < 24; i++) { if (i % 6 == 2) { Say($"Staub {On(on)} {i}: Ancilla {(Enumerable.Range(0, 5).Any(a => m.ancilla_type[a] == 8) ? "8 laeuft" : "keine")}, Stellen {m.door_debris_x[0]:X},{m.door_debris_y[0]:X}"); SelfTest.Shot($"staub_{On(on)}_{i:00}"); } yield return 1; }
            yield return 30;
        }
    }

    private void Set(string what)
    {
        foreach (var p in what.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split(':')))
            if (p[0] == "GbaColors") colors().Chosen = (GbaColors.Level)int.Parse(p[1]); else if (p[0] is "EastSign") ctx.Settings.Set(p[0], int.Parse(p[1])); else ctx.Settings.Set(p[0], p[1] == "1");
    }

    // in einen Raum, mit diesen Schaltern
    private IEnumerable<int> Go(int room, int x, int y, string what)
    {
        Set(what);
        yield return 6;
        // Link kann gerade getroffen sein oder fallen; dann geht der Sprung nicht
        for (int i = 0; i < 300; i++) { bool there = false; Game.Link.Health = Game.Link.MaxHealth; try { Game.World.Rooms.Enter((RoomId)room, x, y); there = true; } catch (InvalidOperationException) { } if (there) break; yield return 1; }
        yield return 30;
        for (int i = 0; i < 400 && !(Game.World.IsPlaying && Game.Memory.dungeon_room_index == room && Game.Memory.main_module_index == 7 && Game.Memory.submodule_index == 0); i++) yield return 1;
        yield return 50;
        var m = Game.Memory;
        for (int i = 0; i < 60 && m.main_module_index == 14; i++) { _held = Buttons.A; yield return 3; _held = 0; yield return 12; }      // die Namenstafel im GBA Mode wartet auf eine Taste
        Say($"REISE Raum {m.dungeon_room_index:X3}, Link {Game.Link.X & 511},{Game.Link.Y & 511}, dunkel {m.dung_want_lights_out}, {what}");
    }

    // alles, was drinnen zu sehen ist, in einem Lauf (beginnt an einem See, a:35:24:20:2, mit --TF_CODEVERSION=us)
    private IEnumerator<int> Journey()
    {
        var m = Game.Memory;
        if (Game.Launch.Has("GBA_ROMS"))
            foreach (var path in Directory.GetFiles(Game.Launch.Get("GBA_ROMS"), "rom.gba", SearchOption.AllDirectories))
            {
                var rom = GbaRom.Open(File.ReadAllBytes(path), out _);
                static string Sum(byte[] b) => Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(b))[..8];
                static byte[] Of(ushort[] w) => w.SelectMany(BitConverter.GetBytes).ToArray();
                Say($"ROM {rom.Region}: Zeichen {Sum(rom.EastSigns())}, Farbbits {Sum(Of(rom.Shades()))} ({(rom.Shades().Length - 0x110 - 0x148) / 17} Kacheln)");
            }
        IEnumerable<int> All(IEnumerator<int> of) { while (of.MoveNext()) yield return of.Current; }
        const string rest = "DarkRoomCone:0,ConeStays:0,KodongoFire:0";
        bool Part(string name) => !Game.Launch.Has("GBA_TEILWEISE") || Game.Launch.Get("GBA_TEILWEISE").Contains(name);
        if (Part("wasser")) foreach (int room in new[] { 0x22, 0x32, 0x41, 0x11, 0x42, 0x76, 0x36, 0x16, 0x51 })
        {
            foreach (int i in Go(room, 16, 16, rest)) yield return i;
            int Kind(int i) => m.Byte(0x12000 + i);
            var spots = Enumerable.Range(64 * 4, 64 * 54).Where(i => (i & 63) is > 4 and < 58 && Enumerable.Range(0, 36).All(k => Kind(i + k % 6 + (k / 6) * 64) == 9)).ToArray();
            Say($"Raum {room:X3}: {spots.Length} Stellen mit flachem Wasser");
            if (spots.Length == 0) continue;
            int at = spots[spots.Length / 2];
            foreach (int i in Go(room, ((at & 63) + 3) / 2, ((at >> 6) + 3) / 2, rest)) yield return i;
            foreach (int i in All(Water())) yield return i;
            break;
        }
        if (Part("fackeln")) foreach (var (mode, what) in new[] { ("aus", rest), ("bleibt", "DarkRoomCone:0,ConeStays:1,KodongoFire:0"), ("an", "DarkRoomCone:1,ConeStays:1,KodongoFire:1"), ("ohne", "DarkRoomCone:1,ConeStays:0,KodongoFire:1") })
        {
            foreach (int i in Go(0x21, 8, 13, what)) yield return i;
            foreach (int i in All(Darkness(mode))) yield return i;
            foreach (int i in Go(0x104, 24, 27, rest)) yield return i;
        }
        if (Part("feuer")) foreach (var (mode, what) in new[] { ("aus", rest), ("nur", "DarkRoomCone:0,ConeStays:0,KodongoFire:1"), ("an", "DarkRoomCone:1,ConeStays:1,KodongoFire:1"), ("hell", "DarkRoomCone:1,ConeStays:1,KodongoFire:0") })
        {
            foreach (int i in Go(0x19, 20, 13, what)) yield return i;
            for (int i = 0; i < 12; i++) { yield return 24; SelfTest.Shot($"feuer_{mode}_{i:00}"); }
            foreach (int i in Go(0x104, 24, 27, rest)) yield return i;
        }
        if (Part("ost")) foreach (var (sign, colors) in new[] { (0, 0), (1, 0), (2, 0), (3, 0), (1, 1) })
        {
            foreach (int i in Go(0xC9, 16, 24, $"EastSign:{sign},GbaColors:{colors}")) yield return i;
            SelfTest.Shot($"ost_{sign}_{colors}"); yield return 12;
            var (ground, area) = (Game.Graphics.Palettes[PaletteId.DungeonBackground], Game.Graphics.Palettes[PaletteId.OverworldBackgroundAux3]);
            Say($"Farben GBA {On(colors == 1)}: Farbsatz 3 Reihe 3 {string.Join(" ", Enumerable.Range(3 * 90 + 3 * 15, 7).Select(i => ((int)ground[i]).ToString("X4")))}; Gebiete Reihe 5 Farbe 6 {(int)area[7 * 5 + 5]:X4}");
            foreach (int i in Go(0x104, 24, 27, "")) yield return i;
        }
        if (Part("fels")) foreach (var (room, x, y) in new[] { (0xEF, 20, 11), (0xE1, 8, 17), (0xFE, 19, 27), (0x36, 0, 0), (0x28, 0, 0), (0x10, 0, 0) })
                foreach (int colors in new[] { 1, 0 })
                {
                    foreach (int i in Go(room, x == 0 ? 16 : x, y == 0 ? 16 : y, $"EastSign:0,GbaColors:{colors}")) yield return i;
                    SelfTest.Shot($"fels_{room:X3}_{colors}");
                    Say($"Felsen Raum {room:X3}, GBA-Farben {colors}: {RockSpots.Changed} Kacheln wie auf dem GBA; Kachel 080 zweite Haelfte {string.Join(" ", Enumerable.Range(0x2808, 8).Select(k => Ppu.Video[k].ToString("X4")))}");
                    yield return 12;
                    if (room != 0xEF) continue;
                    Set($"EastSign:0,GbaColors:{1 - colors}"); yield return 6;              // Schalter im Raum
                    SelfTest.Shot($"fels_{room:X3}_{colors}_dann_{1 - colors}"); yield return 12;
                }
        if (Part("zeichen"))
        {
            bool shown = false;
            foreach (int room in new[] { 0xC9, 0xB9, 0xA9, 0xAA, 0xA8, 0xB8, 0xBA, 0xD8, 0xD9, 0xDA, 0x99, 0x89, 0xC8 })
            {
                foreach (int i in Go(room, 16, 24, "EastSign:0,GbaColors:0")) yield return i;
                Say($"Raum {room:X3}: " + Users(new ushort[] { 0x1505, 0x2168, 0x2DCB, 0x3E4F, 0x4B5D, 0x3699, 0x25F5 }, 0x2000, 0x4000, true));
                var at = Signs();
                Say($"Raum {room:X3}: Zeichen an {at.Count} Stellen, zuerst {string.Join(" ", at.Take(4).Select(a => $"{a.X},{a.Y}"))}");
                if (shown || at.Count == 0) continue;
                shown = true;
                var (sx, sy) = at[at.Count / 2];
                foreach (int sign in new[] { 0, 1, 2, 3, 0 })
                {
                    foreach (int i in Go(room, Math.Clamp(sx / 2 + 2, 4, 28), Math.Clamp(sy / 2 + 2, 4, 28), $"EastSign:{sign}")) yield return i;
                    yield return 70;                                 // die Blaetter tauscht die Mod einmal in der Sekunde, zu sehen ab dem naechsten Laden
                    foreach (int i in Go(0x104, 24, 27, "")) yield return i;
                    foreach (int i in Go(room, Math.Clamp(sx / 2 + 2, 4, 28), Math.Clamp(sy / 2 + 2, 4, 28), $"EastSign:{sign}")) yield return i;
                    SelfTest.Shot($"zeichen_{sign}"); yield return 12;
                }
            }
        }
        if (Part("zustand")) foreach (int i in DarkState(rest)) yield return i;
        Set("GbaColors:0");
        if (Part("ganon"))
        {
            foreach (int i in Go(0x00, 24, 12, "")) yield return i;
            foreach (int i in All(Ganon())) yield return i;
        }
        if (Part("kampf"))
        {
            foreach (int i in Go(0x20, 8, 22, rest)) yield return i;
            foreach (int i in All(Fight())) yield return i;
        }
    }

    // ein dunkler Raum mit Lampe: SNES-Bild, Kegel, Fackeln
    private IEnumerator<int> Darkness(string mode = null)
    {
        var m = Game.Memory;
        mode ??= Game.Launch.Has("GBA_ART") ? Game.Launch.Get("GBA_ART") : "aus";
        for (int i = 0; i < 4; i++)
        {
            SelfTest.Shot($"dunkel_{mode}_{i}fackeln");
            Say($"{mode}: {m.dung_num_lit_torches} Fackeln, TS {m.TS_copy}, Kegel {m.hdr_dungeon_dark_with_lantern}, Farbe {m.COLDATA_copy0:X2}, schwarze Ebene {LampCone.Shown}");
            yield return 12;
            if (i == 3) break;
            m.byte_7E0333 = (byte)(0xC0 + i);
            Inner.Method("Misc", "Dungeon_LightTorch", 0)?.Invoke(null, null);
            yield return 60;
        }
        foreach (var way in new[] { Buttons.Left, Buttons.Up, Buttons.Right }) { _held = way; yield return 14; _held = 0; yield return 3; SelfTest.Shot($"dunkel_{mode}_{way}"); yield return 11; }
    }
}
