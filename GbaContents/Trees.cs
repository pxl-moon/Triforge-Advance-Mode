using System.Reflection;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die Baeume der Schattenwelt mit Gesicht (Figur 25). Im SNES-Spiel spucken sie, sobald Link sie beruehrt, und reden erst danach. Auf dem GBA (Europa F689C, F6A44) passiert beim
/// Beruehren nichts, Link muss sie ansprechen: die eine Haelfte gibt Hinweise, die andere (nach ihrer Stelle, Bit 4) beschwert sich und spuckt dann, und zwar jedes Mal.
/// Der Mund bewegt sich nur, wenn Link nahe ist. Reden und Spucken kann das SNES-Spiel schon, nur die Reihenfolge ist anders: seine Zustaende 3 (reden), 1 und 2 (spucken)
/// werden hier so verbunden wie dort 0, 1 und 2.
/// </summary>
internal sealed class Trees(ModContext ctx)
{
    private const int Tree = 0x25, Active = 9, Touch = 0, Swell = 1, Spit = 2, Talk = 3, Outside = 9, Text = 14, Slots = 16;
    private const int Push = 0x30, Dazed = 0x10, Wait = 0x30, Growls = 0x2E, Growl = 50, Shoots = 7, JustSpoken = 64;
    private static readonly byte[] s_faces = { 1, 2, 3, 1, 3, 1, 2, 3 }, s_times = { 13, 13, 13, 11, 11, 6, 16, 8 };       // 17B108 und 17B110: Gesichter und wie lange
    private static readonly MethodInfo s_away = Inner.Method("Sprite", "Sprite_ProjectSpeedTowardsLink", 2), s_sound = Inner.Method("Misc", "SpriteSfx_QueueSfx3WithPan", 2), s_halt = Inner.Method("Player", "Link_CancelDash", 0);

    private readonly int[] _delay = new int[Slots], _step = new int[Slots], _rest = new int[Slots], _face = new int[Slots];
    private readonly bool[] _ours = new bool[Slots];
    private int _module;

    /// <summary>Ein Baum hat eine Bombe gespuckt, weil Link ihn angesprochen hat.</summary>
    public Action Spat;

    public bool On { get => ctx.Settings.Get("TreesTalk", false); set => ctx.Settings.Set("TreesTalk", value); }
    public static bool Works => s_away != null && s_sound != null && s_halt != null;

    /// <summary>Jedes Bild, nachdem das Spiel gerechnet hat.</summary>
    public void Frame()
    {
        var m = Game.Memory;
        int module = (int)m.main_module_index, before = _module;
        _module = module;
        bool on = On && Works && !Game.World.IsIndoors && !Abroad.Now;
        for (int k = 0; k < Slots; k++)
        {
            if (m.Get_sprite_type(k) != Tree || m.Get_sprite_state(k) != Active || m.Get_sprite_subtype2(k) != 0) { _ours[k] = false; continue; }
            int state = m.Get_sprite_ai_state(k), delay = m.Get_sprite_delay_main(k), was = _delay[k];
            _delay[k] = delay;
            if (!on)
            {
                if (_ours[k] && state == Talk) m.Set_sprite_ai_state(k, Touch);             // wieder wie im SNES-Spiel: er spuckt beim Beruehren
                _ours[k] = false;
                continue;
            }
            if (!_ours[k]) { _ours[k] = true; _step[k] = _rest[k] = _face[k] = 0; }
            if (state == Touch) { m.Set_sprite_ai_state(k, Talk); m.Set_sprite_A(k, 0); }
            else if (state == Swell && delay == Growls && was != Growls) s_sound.Invoke(null, new object[] { k, Convert.ChangeType(Growl, s_sound.GetParameters()[1].ParameterType) });       // F69E8
            else if (state == Spit && delay == Shoots && was != Shoots) Spat?.Invoke();
            else if (state == Talk)
            {
                // er hat eben zu reden begonnen; folgt kein zweiter Satz (A ist 0), dann spuckt er danach
                if (module == Text && before == Outside && m.sprite_delay_aux4[k] == JustSpoken && m.Get_sprite_A(k) == 0) Throw(k);
                else if (module == Outside && Game.World.IsPlaying) Mouth(k);
            }
        }
    }

    // F689C: Link taumelt vom Baum weg, der Baum holt Luft
    private static void Throw(int k)
    {
        var m = Game.Memory;
        var speed = s_away.Invoke(null, new object[] { k, Convert.ChangeType(Push, s_away.GetParameters()[1].ParameterType) });
        byte Part(string name) => (byte)Convert.ToInt32(speed.GetType().GetField(name).GetValue(speed));
        s_halt.Invoke(null, null);
        m.link_incapacitated_timer = Dazed;
        (m.link_actual_vel_x, m.link_actual_vel_y) = (Part("x"), Part("y"));
        m.Set_sprite_ai_state(k, Swell);
        m.Set_sprite_delay_main(k, Wait);
    }

    // F690C: nur alle 16 Bilder ein neues Gesicht, und nur wenn Link nahe steht
    private void Mouth(int k)
    {
        var m = Game.Memory;
        if (_rest[k] > 0) _rest[k]--;
        if (((k ^ m.frame_counter) & 15) == 0 && _rest[k] == 0)
        {
            int x = (m.Get_sprite_x_lo(k) | m.Get_sprite_x_hi(k) << 8) - m.link_x_coord, y = (m.Get_sprite_y_lo(k) | m.Get_sprite_y_hi(k) << 8) - m.link_y_coord;
            if (x is >= -0x28 and <= 0x1F && y is >= -0x18 and <= 7) { _step[k] = _step[k] + 1 & 7; (_face[k], _rest[k]) = (s_faces[_step[k]], s_times[_step[k]]); }
            else _face[k] = 0;
        }
        m.Set_sprite_graphics(k, (byte)_face[k]);
    }
}
