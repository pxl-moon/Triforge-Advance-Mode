using System.Globalization;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Testschalter --GBA_GEGEN=Schritt,Schritt,...: Gegenstaende der Reihe nach ausprobieren, alles steht im Log (GEGEN ...). Zahlen von Kacheln, Figuren und Gegenstaenden hex, der Rest dezimal.
/// K36.0.8.0.1   Link neben die erste (.2: zweite) Kachel dieser Art stellen: Abstand x und y zu ihrer Ecke, Blick 0 hoch 2 runter 4 links 6 rechts
/// P0.8.0.1      dasselbe mit einem Krug            X100.200.0   Link dorthin (im Gebiet oder Raum)          A25.0.20.0   Link neben die erste Figur dieser Art
/// F8.0.-24      eine Figur neben Link stellen      H19.11       die erste Figur dieser Art mit dieser Waffenart treffen, V danach    R0B  einen Gegenstand finden    Sname.1  Schalter stellen
/// I12.4         Gegenstand auf Y (Platz in der Anzeige, Nummer)      =F340.4 Speicher setzen      ?F36E.F377 lesen     Y  druecken, Y* halten, Y! loslassen      W30 warten     ^Name Bild     L Lage     M1B.16.40 in die Welt einer anderen Mod     QBDb.48.53 in den Palast     T alle Schalter     Z20 so lange alles zeigen, was fliegt (Stelle zur letzten Kachel)     J29.0.-24.2 neben diese Bodenart     C Kacheln zaehlen     G5D.20.30 in dieses Gebiet     E117.24.27 in diesen Raum
/// </summary>
internal sealed class ItemTest(GbaContentsMod mod, ModContext ctx)
{
    private readonly string[] _steps = Game.Launch.Get("GBA_GEGEN").Split(',', StringSplitOptions.RemoveEmptyEntries);
    private int _at, _time, _played, _x, _y;
    private Buttons _kept, _now;

    public void Start()
    {
        Game.Events.Input.Read.Subscribe(e => { if (_played > 60 && _at < _steps.Length) e.Held = _kept | _now; }, HandlerOrder.First);
        Game.Events.World.TerrainBroken.Subscribe(e => Say($"KAPUTT {e} bei {e.X},{e.Y}"));
        Game.Events.Sprites.Died.Subscribe(e => Say($"BESIEGT {(int)e.Sprite.GameType:X2}"));
        Game.Events.Sprites.Damaged.Subscribe(e => Say($"GETROFFEN {(int)e.Sprite.GameType:X2} um {e.Amount}, noch {e.Sprite.Health}"));
        mod.Breaking.BushFlattened += () => Say("EREIGNIS Busch mit dem Hammer platt");
        mod.Flame.EnemyBurnt += () => Say("EREIGNIS Gegner durch die Lampe besiegt");
        mod.Trees.Spat += () => Say("EREIGNIS Baum spuckt nach dem Ansprechen");
        Game.Events.Frame.Ended.Subscribe(e => { _now = 0; if (mod.Pack != null && (int)Game.Memory.main_module_index is 7 or 9 or 14 && (++_played > 90) && _at < _steps.Length) Step(); });
    }

    private void Say(string text) => ctx.Log($"GEGEN {_at} {text}");

    private void Step()
    {
        var m = Game.Memory;
        string k = _steps[_at], rest = k[1..];
        int t = _time++, end = 1;
        int[] Hex(int from) => rest.Split('.').Select((p, i) => i < from ? int.Parse(p, NumberStyles.HexNumber) : int.Parse(p)).ToArray();
        switch (k[^1] is '*' or '!' || k.Length > 1 && Enum.TryParse<Buttons>(k, out _) || k is "A" ? '+' : k[0])
        {
            case 'W': end = int.Parse(rest); break;
            case '^': if (t == 0) SelfTest.Shot(rest); end = 12; break;
            case '=' : { var p = rest.Split('.'); m.SetByte(Convert.ToInt32(p[0], 16), Convert.ToByte(p[1], 16)); break; }
            case '?': Say($"LIES {rest} = " + string.Join(" ", rest.Split('.').Select(a => m.Byte(Convert.ToInt32(a, 16)).ToString("X2")))); break;
            case 'S': { var p = rest.Split('.'); ctx.Settings.Set(p[0], p[1] == "1"); Say($"SCHALTER {p[0]} {(p[1] == "1" ? "an" : "aus")}"); break; }
            case 'I': { var p = Hex(0); (m.hud_cur_item, m.current_item_y) = ((byte)p[0], (byte)p[1]); break; }
            case 'R': Say($"FINDEN {rest}: {Game.Link.Receive((ReceiptId)Convert.ToInt32(rest, 16))}"); break;
            case 'L': Spot(); break;
            case 'Z': Say("FLIEGT " + string.Join(" | ", Enumerable.Range(0, 10).Where(i => m.ancilla_type[i] != 0).Select(i => $"{m.ancilla_type[i]:X2} {(m.ancilla_x_lo[i] | m.ancilla_x_hi[i] << 8) - _x},{(m.ancilla_y_lo[i] | m.ancilla_y_hi[i] << 8) - _y} v{(sbyte)m.ancilla_x_vel[i]},{(sbyte)m.ancilla_y_vel[i]} Lage {m.ancilla_dir[i]} Zeit {m.ancilla_item_to_link[i]} E{m.ancilla_floor[i]}"))); end = int.Parse(rest); break;
            case 'T': Say("STAND " + string.Join(" ", new[] { ("SpinGrass", mod.Breaking.SpinGrass), ("HammerBreaks", mod.Breaking.HammerBreaks), ("GoldenPots", mod.Breaking.GoldenPots), ("ArrowPots", mod.Breaking.ArrowPots), ("PowderPots", mod.Breaking.PowderPots),
                ("BoomerangCuts", mod.Breaking.BoomerangCuts), ("FireBurns", mod.Breaking.FireBurns), ("LampHurts", mod.Flame.On), ("TreesTalk", mod.Trees.On), ("GbaDamage", mod.Damage) }.Select(q => $"{q.Item1}={(q.Item2 ? 1 : 0)}")) + $" fremd {Abroad.Now}"); break;
            case 'G': if (t == 0) { var p = Hex(1); Game.World.IsDarkWorld = (p[0] & 0x40) != 0; Game.World.ModWorlds.Warp(null, p[0] & 63, p[1], p[2]); } end = Arrived(t); break;
            case 'Q': if (t == 0) { var p = rest.Split('.'); mod.Go(p[0], int.Parse(p[1]), int.Parse(p[2])); } end = Arrived(t); break;
            case 'M': if (t == 0) { var p = Hex(1); var w = Game.World.ModWorlds.All.FirstOrDefault(); Say($"WELT {w}"); if (w != null) Game.World.ModWorlds.Warp(w, p[0], p[1], p[2]); } end = Arrived(t); break;
            case 'E': if (t == 0) { var p = Hex(1); Game.World.Rooms.Enter((RoomId)p[0], p[1], p[2]); } end = Arrived(t); break;
            case 'C': Say("KACHELN " + string.Join(" ", new[] { 0x36, 0x72A, 0x37E, 0x20F, 0x239, 0x101 }.Select(q => $"{q:X}:{Squares(q).Count()}")) + $" Kruege {(Game.World.IsIndoors ? Pots().Count : 0)}"); break;
            case 'X': { var p = Hex(0); Put((m.link_x_coord & ~511) + p[0], (m.link_y_coord & ~511) + p[1], p[2]); break; }
            case 'K': { var p = Hex(1); Near(Squares(p[0]), p[1], p[2], p[3], p.Length > 4 ? p[4] : 1, rest); break; }
            case 'J': { var p = Hex(1); Near(Kinds(p[0]), p[1], p[2], p[3], p.Length > 4 ? p[4] : 1, "Bodenart " + rest); break; }
            case 'P': { var p = Hex(0); Near(Pots(), p[0], p[1], p[2], p.Length > 3 ? p[3] : 1, "Krug"); break; }
            case 'A': { var p = Hex(1); var s = Of(p[0], p.Length > 4 ? p[4] : 1); if (s == null) Say($"keine Figur {p[0]:X2}"); else { (_x, _y) = (s.X, s.Y); Put(s.X + p[1], s.Y + p[2], p[3]); Say($"Figur {p[0]:X2} bei {s.X},{s.Y}"); } break; }
            case 'F': { var p = Hex(1); var s = Game.Sprites[(SpriteId)p[0]].Spawn(Game.Link.X + p[1], Game.Link.Y + p[2]); Say($"FIGUR {p[0]:X2}: {(s == null ? "nein" : $"Leben {s.Health}")}"); break; }
            case 'H':
            {
                var p = Hex(1);
                var s = Game.Actors.OfType<Sprite>().FirstOrDefault(q => q.Exists && (int)q.GameType == p[0]);
                if (s == null) { Say("FIGUR nein"); break; }
                int before = s.Health;
                s.Hurt((Weapon)p[1]);
                Say($"WAFFE {p[1]} auf {p[0]:X2}: Leben {before}, Schaden {m.Get_sprite_give_damage(s.Slot)}, danach {s.Health}, Zustand {m.Get_sprite_state(s.Slot)}");
                _watched = s;
                break;
            }
            case 'V': if (_watched != null) Say($"FIGUR jetzt Leben {_watched.Health}, da {_watched.Exists}, Zustand {m.Get_sprite_state(_watched.Slot)}"); _watched?.Remove(); break;
            case 'D': foreach (var s in Game.Actors.OfType<Sprite>().Where(s => s.Exists && (rest == "" || (int)s.GameType == Convert.ToInt32(rest, 16))).ToArray()) s.Remove(); break;
            default:
                if (k[^1] == '*') _kept |= Key(k[..^1]); else if (k[^1] == '!') _kept &= ~Key(k[..^1]); else { _now = t < 3 ? Key(k) : 0; end = 5; }
                break;
        }
        if (t + 1 < end) return;
        (_time, _at) = (0, _at + 1);
        if (_at == _steps.Length) ctx.Log("TEST GEGEN FERTIG");
    }
    private Sprite _watched;
    private int Arrived(int t)
    {
        if (t < 30 || !Game.World.IsPlaying && t < 900) return t + 2;
        Say(Game.World.IsIndoors ? $"RAUM {(int)Game.World.Room:X}" : $"GEBIET {Game.Memory.overworld_screen_index:X2}");
        return t + 1;
    }

    private static Buttons Key(string s) => s.Split('+').Aggregate((Buttons)0, (all, one) => all | Enum.Parse<Buttons>(one));
    private static Sprite Of(int type, int which) => Game.Actors.OfType<Sprite>().Where(s => s.Exists && (int)s.GameType == type && Game.Memory.Get_sprite_subtype2(s.Slot) == 0).OrderBy(s => Math.Abs(s.X - Game.Link.X) + Math.Abs(s.Y - Game.Link.Y)).Skip(which - 1).FirstOrDefault();

    private void Put(int x, int y, int facing) { (Game.Link.X, Game.Link.Y) = (x, y); Game.Memory.link_direction_facing = (byte)facing; }

    private void Near(IEnumerable<(int X, int Y)> all, int dx, int dy, int facing, int which, string what)
    {
        var at = all.OrderBy(p => Math.Abs(p.X - Game.Link.X) + Math.Abs(p.Y - Game.Link.Y)).Skip(which - 1).Take(1).ToArray();
        if (at.Length == 0) { Say($"{what}: keine da"); return; }
        (_x, _y) = at[0];
        Put(_x + dx, _y + dy, facing);
        Say($"{what} bei {_x},{_y}");
    }

    private static IEnumerable<(int, int)> Squares(int kind)
    {
        var m = Game.Memory;
        int wide = (m.overworld_offset_mask_x & 0x40) != 0 ? 64 : 32, high = (m.overworld_offset_mask_y & 0x200) != 0 ? 64 : 32;
        for (int y = 0; y < high; y++) for (int x = 0; x < wide; x++) if (m.Get_overworld_tileattr(y * 64 + x) == kind) yield return ((x + (m.overworld_offset_base_x >> 1)) * 16, (y + (m.overworld_offset_base_y >> 4)) * 16);
    }

    private static readonly System.Reflection.MethodInfo s_ground = Inner.Method("Overworld", "Overworld_ReadTileAttribute", 2);
    private static IEnumerable<(int, int)> Kinds(int kind)
    {
        object Of(int at, int value) => Convert.ChangeType(value, s_ground.GetParameters()[at].ParameterType);
        for (int y = Game.Link.Y - 160; y < Game.Link.Y + 160; y += 8) for (int x = Game.Link.X - 160; x < Game.Link.X + 160; x += 8)
            if (x > 0 && y > 0 && Convert.ToInt32(s_ground.Invoke(null, new[] { Of(0, x >> 3), Of(1, y) })) == kind) yield return (x & ~7, y & ~7);
    }

    private static List<(int X, int Y)> Pots()
    {
        var found = new List<(int, int)>();
        int left = Game.Link.X & ~511, top = Game.Link.Y & ~511;
        for (int y = 0; y < 512; y += 8) for (int x = 0; x < 512; x += 8)
            if (Game.World.BreakableAt(left + x + 2, top + y + 2) == Terrain.Pot && !found.Contains((left + x - 8, top + y)) && !found.Contains((left + x, top + y - 8)) && !found.Contains((left + x - 8, top + y - 8))) found.Add((left + x, top + y));
        return found;
    }

    private void Spot()
    {
        var m = Game.Memory;
        string tile = Game.World.IsIndoors ? $"{Game.World.BreakableAt(_x + 4, _y + 4)}" : $"{m.Get_overworld_tileattr(Signs.Place(_x + 4, _y + 4) >> 1):X3}";
        Say($"LAGE {(Game.World.IsIndoors ? $"Raum {(int)Game.World.Room:X}" : $"Gebiet {m.overworld_screen_index:X2}")} Link {Game.Link.X & 511},{Game.Link.Y & 511} M{(int)m.main_module_index:X}/{(int)m.submodule_index:X}/{m.overworld_map_state:X} Zustand {m.link_player_handler_state:X} Leben {m.link_health_current} Magie {m.link_magic_power} Pfeile {m.link_num_arrows}, Stelle {_x},{_y}: {tile}, Figuren "
            + string.Join(" ", Game.Actors.OfType<Sprite>().Where(s => s.Exists).Select(s => $"{(int)s.GameType:X2}:{m.Get_sprite_ai_state(s.Slot)}:{s.Health}")));
    }
}
