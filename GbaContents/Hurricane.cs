using System.Reflection;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die Wirbelattacke, der Lohn des Holzfaellers (Europa 9DE74 und 9D608). Link sammelt doppelt so lange Kraft wie fuer die Drehattacke; drueckt er waehrend der
/// Drehung noch einmal das Schwert, dreht er sich weiter und laesst sich dabei steuern. Jede weitere Runde kostet Magie.
/// </summary>
internal sealed class Hurricane
{
    private const int Spinning = 3, Usual = 48, Most = 64, Full = 0x60;                       // Zustand der Drehattacke; Aufladung: ihr Ton, wo das Spiel aufhoert, wo die ROM weiterzaehlt
    private const int First = 3, Last = 11, Short = 1, Long = 5, Spark = 0x2B, SparkBefore = 0x2A, Glitter = 13, Fading = 0x3C;
    private static readonly byte[] s_costs = { 2, 2, 0 };                                     // je Runde: normal, halbe Magie, viertel
    private static readonly byte[] s_spark = { 0x21, 0x20, 0x1F, 0x1E, 3, 2, 1, 0, 0x12, 0x11, 0x10, 0x0F, 0x31, 0x30, 0x2F, 0x2E };       // Tabelle 173546: wo die vier Funken beginnen
    private static readonly int[] s_tipX = { -3, 21, 25, -8 }, s_tipY = { 28, -2, 24, 6 };     // Tabellen 17355E und 173556: die Schwertspitze am Ende der Runde, je Blickrichtung
    private static readonly int[] s_ways = { 8, 4, 2, 1 };                                    // Steuerkreuz zu Links Blickrichtung: hoch, runter, links, rechts

    private readonly ModContext _ctx;
    private readonly Func<bool> _known;
    private readonly Perk _walk;
    private readonly PerkSet _set;
    private int _charge, _way, _step, _x, _y;
    private bool _ready, _again, _whirls, _spun, _follows, _stuckX, _stuckY, _pushed;

    public Hurricane(ModContext ctx, Func<bool> known)
    {
        (_ctx, _known) = (ctx, known);
        // Beim Drehen laufen kann Link in Triforge selbst: mit dieser Zahl als Anteil seines Schritttempos
        _walk = ctx.AddPerk("wirbel", "Wirbelattacke");
        _walk.Parts.Add(PerkPart.Plus(Game.Perks.SpinSpeed, _ => Pace()));
        _set = ctx.AddPerkSet("wirbel", "Wirbelattacke");
        _set.Perks.Add(_walk);
        _set.KeepInFile = false;
        // ohne Steuerkreuz behaelt er seine Richtung
        Game.Events.Input.Read.Subscribe(e =>
        {
            if (!Game.World.IsPlaying) return;
            const Buttons cross = Buttons.Up | Buttons.Down | Buttons.Left | Buttons.Right;
            if (_whirls && (e.Held & cross) == 0) e.Held |= Cross(_way);
            // ROM 9D786 (943DC): an schraegen Waenden gleitet er entlang wie beim Gehen. Triforge laesst diese Pruefung beim Drehen aus
            if (_whirls && s_slopes != null && Game.Memory.link_incapacitated_timer == 0)
            {
                Game.Memory.link_direction = (byte)(((e.Held & Buttons.Up) != 0 ? 8 : (e.Held & Buttons.Down) != 0 ? 4 : 0) | ((e.Held & Buttons.Left) != 0 ? 2 : (e.Held & Buttons.Right) != 0 ? 1 : 0));
                s_slopes();
                e.Held = e.Held & ~cross | Cross(Game.Memory.link_direction);
            }
            if (_follows) Follow(e.Held);
        });
    }

    private static readonly Action s_slopes = Type.GetType("Triforge.ZeldaGame.Player, Triforge.Game")
        ?.GetMethod("Link_HandleDiagonalCollision", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public, Type.EmptyTypes)?.CreateDelegate<Action>();
    private static Buttons Cross(int way) => ((way & 8) != 0 ? Buttons.Up : 0) | ((way & 4) != 0 ? Buttons.Down : 0) | ((way & 2) != 0 ? Buttons.Left : 0) | ((way & 1) != 0 ? Buttons.Right : 0);

    // ROM 9D2AC, Tabelle 1695B6 ab 1A: immer gleich schnell, 40 geradeaus und 32 je Richtung schraeg (Sechzehntel), auch im flachen Wasser und im hohen Gras.
    // Triforge nimmt den Anteil von seiner eigenen Tabelle, und die ist je nach Fassung des Spiels eine andere
    private double Pace()
    {
        if (!_whirls) return 0;
        var m = Game.Memory;
        int slant = (_way & 3) != 0 && (_way & 12) != 0 ? 1 : 0, setting = m.link_speed_setting;
        if (m.draw_water_ripples_or_grass != 0) setting = setting == 16 ? 22 : setting == 12 ? 14 : 12;
        var speeds = Game.Link.Speeds;
        int at = setting + slant, own = speeds.Table is { } table && at < table.Length ? table[at] : -1;
        if (own < 0) own = at < speeds.Original.Length ? speeds.Original[at] : 0;
        return own > 0 ? Math.Ceiling((slant == 1 ? 32 : 40) * 100.0 / own) / 100 : 0;
    }

    /// <summary>Jedes Bild, nachdem das Spiel Link bewegt hat.</summary>
    public void Frame()
    {
        var m = Game.Memory;
        if (!_known()) { Stop(); return; }
        if (!Game.World.IsPlaying) return;
        Trail();
        if (!_set.Has(_walk)) _set.Give(_walk);
        if (m.link_player_handler_state == Spinning && m.link_auxiliary_state == 0) Spin();
        else { Stop(); Charge(); }
        _pushed = m.link_incapacitated_timer != 0;
        if (Test && (_whirls || _spun)) _ctx.Log($"WIRBEL {(_whirls ? "Runde" : "Drehung")} Stoss {m.link_incapacitated_timer} Schritt {m.step_counter_for_spin_attack} Warten {m.link_delay_timer_spin_attack} bei {Game.Link.X & 511},{Game.Link.Y & 511} Weg {_way} Magie {m.link_magic_power} Tempo {m.link_speed_setting} x {Game.Perks.SpinSpeed.Now:0.00} = {(sbyte)m.link_actual_vel_x},{(sbyte)m.link_actual_vel_y}");
    }

    /// <summary>Darf er beim Wirbeln ueber eine Absprungkante springen? Auf dem GBA geht das (9D608: jeder neue Zustand beendet den Wirbel, der Zaehler 9B18C laeuft wie beim Gehen), wohl aus Versehen; in Triforge von selbst auch.</summary>
    public bool Ledges { get => _ctx.Settings.Get("SpinLedges", false); set => _ctx.Settings.Set("SpinLedges", value); }
    private const int LedgeWait = 19;            // so lange muss Link gegen die Kante druecken

    private void Stop() => _whirls = _again = _ready = _spun = false;

    // ROM 9DE74: beim SNES-Spiel endet das Zaehlen bei 64. Hier geht es bis 96 weiter, dann kommt der Ton noch einmal, und das Schwert funkelt alle 8 Bilder
    private void Charge()
    {
        var m = Game.Memory;
        int games = m.link_spin_attack_step_counter;
        if (games < Most) { _charge = games; return; }
        _charge++;
        if (_charge == Full) { Game.Sound.PlayEffect(SoundEffect.SwordCharged); Shine(); if (Test) _ctx.Log("WIRBEL aufgeladen"); }
        else if (_charge > Full && (_charge & 7) == 0) Shine();
    }

    private int _rounds;                                                                       // wie oft er in dieser einen Wirbelattacke schon nachgesetzt hat

    private void Spin()
    {
        var m = Game.Memory;
        if (!_spun) { _spun = true; _rounds = 0; _ready = _charge >= Full; _charge = 0; if (Test) _ctx.Log($"WIRBEL beginnt, bereit: {_ready}"); }
        if (!_ready) return;
        if (!Ledges) m.link_timer_jump_ledge = LedgeWait;          // der Zaehler faengt immer wieder von vorn an, Link bleibt oben
        int step = m.step_counter_for_spin_attack;
        // ROM 169848: in jeder Runde ein Schritt je zwei Bilder, der letzte sechs. Die deutsche SNES-Fassung hat eigene, kuerzere Zeiten; damit liefen Schwert und Funken auseinander
        if (_whirls && step != _step && step >= First) m.link_delay_timer_spin_attack = (byte)(step == Last ? Long : Short);
        _step = step;
        // ROM 9D73C: solange ein Treffer Link zurueckstoesst, laesst er sich nicht steuern, und das Schwert verlaengert die Drehung nicht. Beim Drehen hoert der
        // Rueckstoss naemlich nicht von selbst auf (erst beim Gehen wieder): mit immer neuen Runden schoebe er Link bis in die naechste Ecke
        if (step >= First && !_pushed && (m.filtered_joypad_H & 0x80) != 0) _again = true;
        if (_whirls && (m.joypad1H_last & 15) is > 0 and var held) _way = held;
        if (step != Last || m.link_delay_timer_spin_attack != 0) return;
        // im naechsten Bild waere die Drehung vorbei
        if (!_again || !Pay()) { _whirls = _ready = false; return; }
        _again = false;
        if (!_whirls) _way = (m.joypad1H_last & 15) is > 0 and var pad ? pad : s_ways[m.link_direction_facing >> 1 & 3];
        _whirls = true;
        Deeds.Tell("round", ++_rounds);
        m.step_counter_for_spin_attack = (byte)(_step = First - 1);
        Game.Sound.PlayEffect(SoundEffect.Spin);
        Sparks();
        _follows = true;
    }

    // ROM A4734: ohne genug Magie bleibt es beim Fehlerton
    private static bool Pay()
    {
        var m = Game.Memory;
        int cost = s_costs[Math.Min((int)m.link_magic_consumption, 2)];
        if (m.link_magic_power == 0 || m.link_magic_power < cost) { Game.Sound.PlayEffect(SoundEffect.Error); return false; }
        m.link_magic_power -= (byte)cost;
        return true;
    }

    // ROM C2790 und C1104: die kreisenden Funken beginnen von vorn
    private static void Sparks()
    {
        var m = Game.Memory;
        int k = 9;
        while (k >= 0 && m.ancilla_type[k] != Spark) k--;
        if (k < 0) { k = 4; while (k >= 0 && m.ancilla_type[k] != 0) k--; }
        if (k < 0) return;
        int from = m.link_direction_facing * 2;
        m.ancilla_type[k] = Spark;
        for (int i = 0; i < 4; i++) m.swordbeam_arr[i] = s_spark[from + i];
        m.swordbeam_var1 = s_spark[from + 3];
        m.ancilla_aux_timer[k] = 2;
        m.ancilla_item_to_link[k] = 0x4C;
        m.ancilla_arr3[k] = 8;
        m.ancilla_step[k] = m.ancilla_L[k] = 0;
        m.ancilla_arr1[k] = 3;
        m.swordbeam_var2 = 20;
        m.swordbeam_temp_x = (ushort)(m.link_x_coord + 8);
        m.swordbeam_temp_y = (ushort)(m.link_y_coord + 12);
        m.ancilla_floor[k] = m.link_is_on_lower_level;
    }

    // ROM C11CC: die Funken kreisen in jedem Bild um die Stelle, an der Link gerade ist. Das SNES-Spiel merkt sie sich nur einmal, denn dort bleibt er beim Drehen stehen.
    // Das Spiel zeichnet die Funken, gleich nachdem Link gelaufen ist, und dazwischen kommt eine Mod nicht heran: deshalb steht hier schon vorher, wohin er laeuft (Link_MovePosition)
    private void Follow(Buttons held)
    {
        var m = Game.Memory;
        int side = (held & Buttons.Right) != 0 ? 1 : (held & Buttons.Left) != 0 ? -1 : 0, up = (held & Buttons.Down) != 0 ? 1 : (held & Buttons.Up) != 0 ? -1 : 0;
        int speed = !_whirls ? 0 : side != 0 && up != 0 ? 32 : 40;
        int x = m.link_x_coord, y = m.link_y_coord;
        if (!_stuckX) x = x * 256 + m.link_subpixel_x + side * speed * 16 >> 8;
        if (!_stuckY) y = y * 256 + m.link_subpixel_y + up * speed * 16 >> 8;
        m.swordbeam_temp_x = (ushort)(x + 8);
        m.swordbeam_temp_y = (ushort)(y + 12);
        // dort blitzt es, wenn die Runde zu Ende geht
        int facing = m.link_direction_facing >> 1 & 3;
        (x, y) = (x + s_tipX[facing], y + s_tipY[facing]);
        for (int k = 9; k >= 0; k--)
            if (m.ancilla_type[k] == Spark) (m.ancilla_x_lo[k], m.ancilla_x_hi[k], m.ancilla_y_lo[k], m.ancilla_y_hi[k]) = ((byte)x, (byte)(x >> 8), (byte)y, (byte)(y >> 8));
    }

    // nach jedem Bild: kam Link voran oder stand er vor einer Wand, und gibt es die Funken noch
    private void Trail()
    {
        if (!_follows) return;
        var m = Game.Memory;
        int x = m.link_x_coord, y = m.link_y_coord, k = 9;
        if (Test) _ctx.Log($"FUNKEN Mitte {m.swordbeam_temp_x - 8 & 511},{m.swordbeam_temp_y - 12 & 511} Link {x & 511},{y & 511} daneben {(short)(m.swordbeam_temp_x - 8 - x)},{(short)(m.swordbeam_temp_y - 12 - y)}");
        (_stuckX, _stuckY) = (x == _x && m.link_actual_vel_x != 0, y == _y && m.link_actual_vel_y != 0);
        (_x, _y) = (x, y);
        while (k >= 0 && m.ancilla_type[k] != Spark) k--;
        if (k < 0) _follows = _stuckX = _stuckY = false;
    }

    // das Funkeln des geladenen Schwerts (im SNES-Spiel AncillaAdd_ChargedSpinAttackSparkle)
    private static void Shine()
    {
        var m = Game.Memory;
        for (int k = 9; k >= 0; k--)
        {
            if (m.ancilla_type[k] != 0 && m.ancilla_type[k] != Fading) continue;
            m.ancilla_type[k] = Glitter;
            m.ancilla_floor[k] = m.link_is_on_lower_level;
            m.ancilla_timer[k] = 6;
            return;
        }
    }

    private static readonly bool Test = Game.Launch.Has("GBA_WIRBEL");
}
