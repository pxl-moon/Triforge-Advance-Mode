using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Der Wasserraum DD. Im Original liegt das Wasser auf einer zweiten Ebene, hier ist es ins Raumbild gemalt; was das Spiel an der zweiten Ebene
/// festmacht, steht deshalb hier: wie weit Link an den Stufen springt und dass man im Wasser die Figuren sieht. Dazu die Stroemung.
/// </summary>
internal sealed class Water(ModContext ctx)
{
    private const int Swimming = 4, Hopping = 6;
    private readonly Afloat _afloat = new();
    private bool _hops, _pulls;
    private byte _collision;
    private int _rest;

    // Im HD-Wasser sieht man nicht, dass es zieht: ein eigener Effekt legt Schlieren darueber, die genau so schnell nach unten ziehen wie Link
    // (Shaders/Current.fx). Mit brennender Fackel sind sie langsam und etwas schwaecher. Nachgebaut, das Original kennt kein HD-Wasser
    private const float Round = 1024;                               // danach wiederholt sich das Muster
    private readonly ModShader _current = Load(ctx);
    private float _moved, _speed, _strength;
    private int _seen;

    // fehlt die Datei, oder kennt ein anderes Triforge das nicht: dann ohne Schlieren
    private static ModShader Load(ModContext ctx)
    {
        try { return ctx.AddShader("Shaders/Current.mgfx", ShaderStep.Water, ShaderPlace.After); }
        catch (Exception e) { ctx.Log("Stroemung im HD-Wasser nicht verfuegbar: " + e.Message); return null; }
    }

    /// <summary>Der Schalter im Menue.</summary>
    public bool ShowsCurrent { get => ctx.Settings.Get("PalaceCurrent", true); set => ctx.Settings.Set("PalaceCurrent", value); }

    /// <summary>Jedes Bild, auch ausserhalb des Palasts (dann null).</summary>
    public void Frame(GbaContentsMod.Place p)
    {
        Pull(p?.Part.Room == 0xDD);
        Show(p?.Part.Room == 0xDD);
        if (p?.Part.Room != 0xDD) { _hops = false; return; }
        foreach (var s in Game.Actors.OfType<Sprite>()) if (s.Exists && s.Behavior == null) s.Behavior = _afloat;
        var m = Game.Memory;
        Strand(p);
        bool hops = m.link_player_handler_state == Hopping;
        // das Spiel springt in einem Raum ohne zweite Ebene mit 24 und 36, mit ihr mit 16 und 24: genau ueber die Stufe
        if (hops && !_hops && m.about_to_jump_off_ledge == 0 && (sbyte)m.link_actual_vel_y is 24 or -24)
        {
            int up = (sbyte)m.link_actual_vel_z;
            m.link_actual_vel_y = (byte)(Math.Sign((sbyte)m.link_actual_vel_y) * 16);
            m.link_actual_vel_z = (byte)(up - 12);
            m.link_actual_vel_z_copy = 24;
            if (Game.Launch.Has("GBA_TEST")) ctx.Log($"SPRUNG {(sbyte)m.link_actual_vel_y}, hoch {up} -> {up - 12}");
        }
        _hops = hops;
    }

    // Spielstaende von frueher, in denen Link schon auf dem festen Boden schwimmt: dort steht er wieder auf. Im Raum selbst kommt das nicht mehr vor
    private void Strand(GbaContentsMod.Place p)
    {
        var m = Game.Memory;
        if (!Game.World.IsPlaying || m.link_player_handler_state != Swimming || m.link_auxiliary_state != 0) return;
        if (p.LowKinds[((Game.Link.Y + 16 & 511) >> 3) * 64 + ((Game.Link.X + 8 & 511) >> 3)] != 0) return;
        (m.link_player_handler_state, m.link_is_in_deep_water, m.link_maybe_swim_faster, m.link_swim_hard_stroke) = (0, 0, 0, 0);
        ctx.Log("Link schwamm auf dem Boden und steht wieder");
    }

    // Der Raumkopf der ROM (90 29 15 30 08) nennt die Bodenart 4, treibendes Wasser wie im Sumpfpalast, und den Effekt 8, den es nur auf
    // dem GBA gibt (ABED8): brennt keine Fackel, zieht das Wasser mit 2 Punkten je Bild nach unten, sonst mit einem halben. Alles Weitere macht das Spiel
    private void Pull(bool here)
    {
        var m = Game.Memory;
        if (here)
        {
            if (!_pulls) (_pulls, _collision, _rest) = (true, m.dung_hdr_collision, 0);
            m.dung_hdr_collision = 4;
            _rest += Torches.Burn ? 0x80 : 0x200;
            m.dung_floor_y_vel = (ushort)(_rest >> 8);
            _rest &= 0xFF;
        }
        else if (_pulls)
        {
            _pulls = false;
            m.dung_floor_y_vel = 0;
            if (m.dung_hdr_collision == 4) m.dung_hdr_collision = _collision;
        }
    }

    private void Show(bool here)
    {
        if (_current == null) return;
        _current.On = here && ShowsCurrent && PictureSettings.HdWater;
        var (speed, strength) = Torches.Burn ? (0.5f, 0.6f) : (2f, 1f);
        if (!here) { (_speed, _strength) = (speed, strength); return; }
        if (Game.Memory.main_module_index != 7) return;             // Menue und Texte halten das Spiel an
        // das Wasser wird sichtbar schneller und langsamer, nicht auf einen Schlag
        _speed += (speed - _speed) / 16;
        _strength += (strength - _strength) / 16;
        _moved = (_moved + _speed) % Round;
        _current.Set("Flow", _moved).Set("Strength", _strength);
        if (Game.Launch.Has("GBA_LICHT") && ++_seen % 30 == 0) ctx.Log($"SCHLIEREN an {_current.On} Fehler {_current.Failed} Weg {_moved:0.0} je Bild {_speed:0.00} Staerke {_strength:0.00} Fackel {Torches.Burn}");
    }

    // Figuren im Wasser stehen im unteren Stockwerk (nur so treffen sie Link beim Schwimmen), das Spiel zeichnet sie dort hinter den Boden.
    // Unser Raumbild ist aber undurchsichtig: sie bekommen den Rang der Figuren oben. Ganz nach vorn stellt die ROM, anders als das SNES-Spiel, die
    // Wandkanonen (D7F14; sonst verschwinden sie hinter der Oberkante der Wand) und im Palast (Merker 1651) auch ihre Kugeln (F92C4) und die Walze (106002)
    private sealed class Afloat : Behavior
    {
        public override void Update(Actor actor)
        {
            var s = (Sprite)actor;
            int type = (int)s.GameType;
            bool front = type is >= 0x5D and <= 0x60 or >= 0x66 and <= 0x69 || type == 0x6B && Game.Memory.Get_sprite_C(s.Slot) != 0;
            Game.Memory.Set_sprite_obj_prio(s.Slot, (byte)(Game.Memory.Get_sprite_obj_prio(s.Slot) & 0xCF | (front ? 0x30 : 0x20)));
            s.RunOriginal();
        }
    }
}
