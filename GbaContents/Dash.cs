using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Rennen ueber die flachen Treppen der Halle (Kachelart 22): im Original wird Link darauf kurz langsamer und rennt weiter. Mit Triforges Einstellung
/// "Drehen beim Rennen" bricht das Spiel dort den Lauf ab; im Palast laeuft er weiter, solange der Knopf gehalten wird.
/// </summary>
internal sealed class Dash
{
    private const int Dashing = 0x11, Stairs = 0x22;
    private bool _ran;
    private byte _speed, _turns;
    private ushort _push;

    public void Frame(GbaContentsMod.Place p)
    {
        var m = Game.Memory;
        if (m.link_is_running != 0 && m.link_countdown_for_dash == 0 && m.link_player_handler_state == Dashing && Game.World.IsPlaying) Through(p);
        if (_ran && m.link_is_running == 0 && m.link_player_handler_state == Dashing && m.link_auxiliary_state == 0 && (m.joypad1L_last & 0x80) != 0 && OnStairs(p))
        {
            m.link_is_running = 1;
            m.link_countdown_for_dash = 0;
            if (m.link_speed_setting == 0) m.link_speed_setting = _speed;         // 2: die Treppe bremst ihn, danach rennt er von selbst wieder voll
            m.link_cant_change_direction = _turns;
            m.Set_swimcoll_var5(0, _push);
        }
        _ran = m.link_is_running != 0 && m.link_countdown_for_dash == 0;
        if (_ran) (_speed, _turns, _push) = (m.link_speed_setting, m.link_cant_change_direction, m.Get_swimcoll_var5(0));
    }

    /// <summary>Triforge oeffnet eine Tuer nur, wenn Link geht. Wer hineinrennt, geht deshalb den letzten Schritt; sonst prallt er am Ende des Rahmens ab.</summary>
    private static void Through(GbaContentsMod.Place p)
    {
        const int step = 6;                                        // rennend sind es bis zu fuenf Bildpunkte je Bild
        var m = Game.Memory;
        int x = (Game.Link.X & 511) + 8, y = (Game.Link.Y & 511) + 12;        // damit prueft Triforge die Tueren
        foreach (var (side, a) in p.Exits)
        {
            if (side != Game.Link.Facing) continue;
            bool there = side switch
            {
                Facing.Up => x >= a.X && x < a.X + a.Width && y >= a.Y && y < a.Y + a.Height + step,
                Facing.Down => x >= a.X && x < a.X + a.Width && y >= a.Y - step && y < a.Y + a.Height,
                Facing.Left => y >= a.Y && y < a.Y + a.Height && x >= a.X && x < a.X + a.Width + step,
                _ => y >= a.Y && y < a.Y + a.Height && x >= a.X - step && x < a.X + a.Width,
            };
            if (!there) continue;
            Game.Link.X += Math.Clamp(x, a.X, a.X + a.Width - 1) - x;
            Game.Link.Y += Math.Clamp(y, a.Y, a.Y + a.Height - 1) - y;
            m.link_countdown_for_dash = m.link_speed_setting = m.link_is_running = m.link_cant_change_direction = m.link_player_handler_state = 0;
            m.Set_swimcoll_var5(0, 0);
            return;
        }
    }

    private static bool OnStairs(GbaContentsMod.Place p)
    {
        int x = (Game.Link.X & 511) >> 3, y = (Game.Link.Y & 511) >> 3;
        for (int j = 0; j < 5; j++) for (int i = 0; i < 3; i++) if (y + j < 64 && x + i < 64 && p.Kinds[(y + j) * 64 + x + i] == Stairs) return true;
        return false;
    }
}
