using System.Reflection;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Wie oft Link was benutzt hat: die Zahlen der Liste am Ende des Abspanns. Das GBA zaehlt sie im Spielstand mit (BF804, hoechstens 9999, nie im Abspann),
/// das SNES-Spiel und Triforge nicht. Darum zaehlt die Mod selbst, ab dem Tag, an dem sie dabei ist. Gezaehlt wird, woran die ROM es festmacht: nicht der
/// Knopf, sondern dass wirklich etwas geschieht (Adressen in Europa).
/// </summary>
internal sealed class Counters
{
    public const int Time = 32;
    private const string Key = "Zaehler";
    private const int Arrows = 0, Boomerang = 1, Hookshot = 2, Bombs = 3, Powder = 4, FireRod = 5, IceRod = 6, Bombos = 7, Ether = 8, Quake = 9, Lamp = 10, Hammer = 11, Flute = 12, Net = 13,
        Book = 14, Shovel = 15, Somaria = 16, Byrna = 17, Cape = 18, MirrorUsed = 19, Red = 20, Green = 21, Blue = 22, SuperBomb = 23, Glove = 24, Boots = 25, Flippers = 26, Sword = 27,
        Saved = 28, Fairies = 29, Rupees = 30, Enemies = 31;

    // was neu in Links Umgebung erscheint: Nummer des Spiels -> Zahl
    private static readonly Dictionary<int, int> s_things = new()
    {
        [0x09] = Arrows, [0x05] = Boomerang, [0x1F] = Hookshot, [0x07] = Bombs, [0x02] = FireRod, [0x0B] = IceRod, [0x2F] = Lamp, [0x27] = Flute, [0x17] = Shovel, [0x30] = Byrna, [0x3A] = SuperBomb,
    };
    private static readonly int[] s_strength = { 0, 1, 0, 0, 2, 1, 2 };       // 169A34: was Link fuer einen schweren Brocken braucht

    private static readonly MethodInfo s_time = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Triforge.Engine")
        ?.GetType("Triforge.Engine.Achievements.AchievementBook")?.GetMethod("PlayTimeOf", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, new[] { typeof(int) });

    private readonly ModContext _ctx;
    private readonly int[] _counts = new int[33];
    private readonly byte[] _things = new byte[10], _bottles = new byte[4];
    private byte _hand, _state, _mode, _cape, _swim, _hearts, _dash, _lift, _module, _step, _swing, _button;
    private int _mirror;
    private long _frames;

    public Counters(ModContext ctx)
    {
        _ctx = ctx;
        Game.Events.Game.FileStarted.Subscribe(e => Read());
        Game.Events.Player.RupeesChanged.Subscribe(e => { if (e.Current > e.Previous) Add(Rupees, e.Current - e.Previous); });
        Game.Events.Sprites.Died.Subscribe(e => Add(Enemies));
    }

    public int Of(int which) => which == Time ? Seconds : _counts[which];

    /// <summary>Die Spielzeit, wie die Liste sie zeigt: Stunden dreistellig.</summary>
    public string TimeText { get { int s = Seconds; return $"{s / 3600:D3}:{s / 60 % 60:D2}:{s % 60:D2}"; } }

    // Triforge misst die Spielzeit jeder Spieldatei; sonst gilt, was die Mod selbst gemessen hat
    private int Seconds
    {
        get
        {
            long frames = _frames;
            if (s_time?.Invoke(null, new object[] { Game.File.Number }) is System.Runtime.CompilerServices.ITuple { Length: > 0 } known) frames = Math.Max(frames, Convert.ToInt64(known[0]));
            return (int)Math.Clamp(frames / 60, 0, 3599999);
        }
    }

    public void MirrorTaken() => _mirror = 4;

    /// <summary>Das Spiel schreibt die Spieldatei: auch das zaehlt die ROM (BF062).</summary>
    public void Save(ModFileData data)
    {
        Add(Saved);
        data.Set(Key, string.Join(",", _counts.Take(Time)) + "," + _frames);
    }

    private void Read()
    {
        Array.Clear(_counts);
        _frames = 0;
        var kept = _ctx.FileData.Get(Key, "").Split(',');
        if (kept.Length == Time + 1) { for (int i = 0; i < Time; i++) int.TryParse(kept[i], out _counts[i]); long.TryParse(kept[Time], out _frames); }
        if (Game.Launch.Has("GBA_ZAEHLER")) _ctx.Log("ZAEHLER gelesen: " + string.Join(" ", _counts));
    }

    private void Add(int which, int by = 1)
    {
        if (Game.File.Number == 0 || Game.Memory.main_module_index is < 6 or 0x1A) return;
        _counts[which] = Math.Min(9999, _counts[which] + by);
        if (Game.Launch.Has("GBA_ZAEHLER")) _ctx.Log($"ZAEHLER {which}: {_counts[which]}");
    }

    /// <summary>Jedes Bild: was hat sich seit dem letzten geaendert?</summary>
    public void Frame()
    {
        var m = Game.Memory;
        if (Game.File.Number != 0 && m.main_module_index is >= 6 and < 0x18) _frames++;
        bool byrna = false;
        for (int i = 0; i < 10; i++)
        {
            byte now = m.ancilla_type[i];
            if (now != _things[i] && s_things.TryGetValue(now, out int what) && !(now == 0x1F && _things.Contains((byte)0x1F))) { Add(what); byrna |= now == 0x30; }
            _things[i] = now;
        }
        if (Up(ref _hand, m.link_item_in_hand, 0x40)) Add(Powder);                                    // A37C0
        else if (_hand != 0x40 && _hammer != ((_hand & 2) != 0) && (_hammer = !_hammer)) Add(Hammer);   // A2D3C
        byte state = m.link_player_handler_state;
        if (state != _state) switch (state) { case 8: Add(Ether); break; case 9: Add(Bombos); break; case 10: Add(Quake); break; }       // A3EDA, A4012, A415A
        _state = state;
        byte mode = m.link_position_mode, began = (byte)(mode & ~_mode);
        if ((began & 0x10) != 0) Add(Net);                                                           // A2FEA
        if ((began & 0x20) != 0) Add(Book);                                                          // F5A1E, F5E48
        if ((began & 8) != 0 && !byrna) Add(Somaria);                                                // A4204
        _mode = mode;
        if (m.link_cape_mode != 0 && _cape == 0) Add(Cape);                                          // A43C2
        _cape = m.link_cape_mode;
        if (m.link_swim_hard_stroke != 0 && _swim == 0) Add(Flippers);                               // 98D22
        _swim = m.link_swim_hard_stroke;
        if (m.link_hearts_filler == 0x38 && _hearts < 0x30) Add(Fairies);                            // B2508, D03C4
        _hearts = m.link_hearts_filler;
        byte dash = m.link_countdown_for_dash;
        if (state == 0x11 && dash == 0 && _dash == 1) Add(Boots);                                    // 99BC8
        _dash = dash;
        byte lift = (byte)(m.link_state_bits & 0x80);
        if (lift != 0 && _lift == 0 && m.flag_is_sprite_to_pick_up == 0 && m.interacting_with_liftable_tile_x1b < s_strength.Length && s_strength[m.interacting_with_liftable_tile_x1b] > 0) Add(Glove);        // A0272
        _lift = lift;
        for (int i = 0; i < 4; i++)
        {
            byte now = m.Get_link_bottle_info(i);
            if (now == 2 && _bottles[i] is >= 3 and <= 5) Add(Red + _bottles[i] - 3);                // A396E bis A3A36
            _bottles[i] = now;
        }
        // ein Hieb beginnt: der Knopf wird neu gehalten, oder die Bewegung faengt von vorn an (9DAA0)
        byte button = (byte)(m.button_mask_b_y & 0x80), swing = m.button_b_frames;
        if (button != 0 && m.link_sword_type is > 0 and < 0xFF && swing < 9 && (_button == 0 || swing < _swing)) Add(Sword);
        (_button, _swing) = (button, swing);
        // der Spiegel wirkt: draussen der Sprung in die Lichtwelt, drinnen zurueck an den Eingang (A4654)
        byte module = m.main_module_index, step = m.submodule_index;
        if (_mirror > 0)
        {
            if ((module != _module || step != _step) && (module == 9 && step == 0x23 || module == 7 && step == 0x19)) { Add(MirrorUsed); _mirror = 0; }
            else _mirror--;
        }
        (_module, _step) = (module, step);
    }
    private bool _hammer;

    private static bool Up(ref byte old, byte now, byte to)
    {
        bool began = now == to && old != to;
        old = now;
        return began;
    }
}
