using System;
using System.Collections.Generic;
using System.Linq;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Schilder zerschlagen, das es nur auf dem GBA gibt. Aus der ROM (Europa 8CE24): Das Schwert zerschlaegt die Kachel des Schilds ab Stufe 2 (Abfrage 8D1E4),
/// mit einem Hieb, dem Wirbel, im Rennen und wenn Link das gehaltene Schwert dagegen stoesst; kein Gegenstand kann es. Zurueck bleibt der Pfosten wie nach dem
/// Hochheben. Die zwei Haelften gleiten auseinander und werden zu Woelkchen (Truemmerart 10: C7970, CE568, Tabellen 174438 bis 1745B8), dazu Ton 18 (173924).
/// Die Bilder sind die des hochgehobenen Schilds, die auch das SNES-Spiel geladen hat.
/// </summary>
internal sealed class Signs(GbaContentsMod mod, ModContext ctx)
{
    private const int Sign = 0x101, Stump = 0xDC6, Shown = 31, Palette = 6, Left = 16;
    private const int Thrust = 1, Swing = 6, Run = 7;                                  // so nennt das Spiel die Arten zuzuschlagen
    private const int Spinning = 3, SpinningOn = 30, Dashing = 17;                     // was Link gerade tut
    private const float Loud = 0.5f;

    // die Stelle, die ein Hieb trifft, von Link aus: oben, unten, links, rechts (1699A0 und 169948)
    private static readonly Dictionary<int, (int X, int Y)[]> s_reach = new()
    {
        [Thrust] = new[] { (6, 4), (8, 28), (-1, 16), (22, 16) },
        [Swing] = new[] { (6, -4), (8, 36), (-10, 16), (29, 16) },
        [Run] = new[] { (6, 4), (8, 28), (-6, 16), (22, 16) },
    };
    private static readonly (int X, int Y)[] s_round = { (6, 4), (8, 28), (-4, 16), (22, 16), (-4, 4), (22, 4), (-4, 28), (22, 28) };      // beim Wirbel rundherum
    private static readonly int[] s_order = { 5, 3, 7, 1, 6, 2, 4, 0 };                // welche davon zu welchem Bild des Wirbels gehoert (1699FB)

    // acht Schritte zu vier Bildern, je vier Stuecke: Stelle, Zeichen (GBA 82 83 A2 A3 88 A8 sind im SNES-Spiel 42 43 52 53 48 58), auf den Kopf gestellt
    private static readonly (int X, int Y, int Char, bool Turned)[] s_pieces =
    {
        (0, 0, 0x42, false), (8, 0, 0x43, false), (0, 8, 0x52, false), (8, 8, 0x53, false),
        (-2, 0, 0x42, false), (6, 0, 0x43, false), (1, 8, 0x52, false), (9, 8, 0x53, false),
        (-4, 0, 0x42, false), (4, 0, 0x43, false), (2, 8, 0x52, false), (10, 8, 0x53, false),
        (-6, 1, 0x42, false), (2, 1, 0x43, false), (4, 9, 0x52, false), (12, 9, 0x53, false),
        (-7, 1, 0x42, false), (1, 1, 0x43, false), (5, 9, 0x52, false), (13, 9, 0x53, false),
        (-9, 2, 0x42, false), (-1, 2, 0x43, false), (6, 10, 0x52, false), (14, 10, 0x53, false),
        (-11, 3, 0x48, true), (-2, 2, 0x48, true), (5, 10, 0x58, true), (15, 11, 0x48, true),
        (-13, 3, 0x48, false), (-3, 1, 0x48, false), (5, 11, 0x48, false), (16, 12, 0x48, false),
    };

    private sealed class Cut { public int X, Y, Left; }

    private readonly List<Cut> _cuts = new();
    private readonly PictureStyle _style = new() { InFront = true, Blended = true };
    private int _swing, _spin;
    private ushort[] _stump;

    /// <summary>Der Schalter im Menue: neuer Inhalt, ab Werk an (<see cref="Presets"/>).</summary>
    public bool On { get => Test || ctx.Settings.Get("CutSigns", true); set => ctx.Settings.Set("CutSigns", value); }

    // Testschalter --GBA_SCHILDER=1: an, und jedes zerschlagene Schild steht im Log
    private static readonly bool Test = Game.Launch.Has("GBA_SCHILDER");

    /// <summary>Jedes Bild, nachdem das Spiel Link bewegt hat. Das Spiel prueft im selben Augenblick, was das Schwert trifft (dort Buesche und Gras).</summary>
    public void Frame()
    {
        var m = Game.Memory;
        int swing = m.button_b_frames, spin = m.step_counter_for_spin_attack, before = _swing, turned = _spin;
        (_swing, _spin) = (swing, spin);
        if (Game.World.IsIndoors || m.main_module_index is not (9 or 14)) { _cuts.Clear(); return; }      // 14: das Menue liegt ueber dem Gebiet
        Draw();
        if (Test && _area != m.overworld_screen_index) List();
        if (!Game.World.IsPlaying || !On || mod.Pack == null || m.link_sword_type is < 2 or > 4) return;
        int way = m.link_direction_facing >> 1 & 3;
        if (m.link_player_handler_state is Spinning or SpinningOn)
        {
            if (spin != turned && spin > 0 && m.state_for_spin_attack - 2 is >= 0 and < 8 and var at) Strike(s_round[s_order[at]]);
        }
        else if (m.link_player_handler_state == Dashing) { if (m.link_is_running != 0 && m.link_countdown_for_dash == 0) Strike(s_reach[Run][way]); }
        else if (swing == 5 && before != 5) Strike(s_reach[Swing][way]);
        else if (swing == 10 && before == 12 && (m.bitmask_of_dragstate & 9) != 0) Strike(s_reach[Thrust][way]);
    }

    private int _area = -1;

    private void List()
    {
        var m = Game.Memory;
        _area = m.overworld_screen_index;
        ctx.Log($"SCHILDER in Gebiet {_area:X2}: " + string.Join(" ", Enumerable.Range(0, 4096).Where(i => m.Get_overworld_tileattr(i) == Sign).Select(i => $"{(i & 63) + (m.overworld_offset_base_x >> 1)},{(i >> 6) + (m.overworld_offset_base_y >> 4)}")) + $" (Basis {m.overworld_offset_base_x:X},{m.overworld_offset_base_y:X} Masken {m.overworld_offset_mask_x:X},{m.overworld_offset_mask_y:X})");
    }

    public void Forget() { _cuts.Clear(); (_swing, _spin) = (Game.Memory.button_b_frames, Game.Memory.step_counter_for_spin_attack); }

    private void Strike((int X, int Y) reach)
    {
        var m = Game.Memory;
        if (Chop(m.link_x_coord + reach.X, m.link_y_coord + reach.Y)) Deeds.Tell("sign", m.link_player_handler_state == Dashing ? 1 : 0);      // nicht beim Bumerang
    }

    /// <summary>Wo eine Stelle der Welt in der Karte des Gebiets steht, mal zwei.</summary>
    internal static int Place(int x, int y)
    {
        var m = Game.Memory;
        (x, y) = (x & m.tilemap_location_calc_mask, y & m.tilemap_location_calc_mask);
        return (y - m.overworld_offset_base_y & m.overworld_offset_mask_y) * 8 + ((x >> 3) - m.overworld_offset_base_x & m.overworld_offset_mask_x);
    }

    /// <summary>Steht an dieser Stelle der Welt ein Schild, zerbricht es (auch fuer den Bumerang).</summary>
    internal bool Chop(int x, int y)
    {
        var m = Game.Memory;
        int place = Place(x, y);
        (x, y) = (x & m.tilemap_location_calc_mask, y & m.tilemap_location_calc_mask);
        if (mod.Pack == null || m.Get_overworld_tileattr(place >> 1) != Sign) return false;
        Replace(place);
        _cuts.Add(new Cut { X = x & ~15, Y = y & ~15, Left = Shown });
        if (!Game.Sound.PlayEffectFile(ctx, mod.Pack.Sound("18"), 0, Loud)) ctx.LogWarning("Ton 18 fehlt");
        if (Test) ctx.Log($"SCHILD zerschlagen bei {x & ~15},{y & ~15}, Gebiet {m.overworld_screen_index:X2}, Link {m.link_x_coord},{m.link_y_coord}, Schwert {m.link_sword_type}, Zustand {m.link_player_handler_state}, Schlagbild {m.button_b_frames}");
        return true;
    }

    // wie das Spiel, wenn Link ein Schild hochhebt (Overworld_LiftingSmallObj): Kachel, Merkliste fuer das Menue und die vier Stuecke im Bild
    private void Replace(int place)
    {
        var m = Game.Memory;
        if (_stump == null) { var tiles = new OverworldTiles(Game.Data.Assets); _stump = Enumerable.Range(0, 4).Select(q => (ushort)tiles.Square(Stump, q)).ToArray(); }
        m.Set_overworld_tileattr(place >> 1, Stump);
        int note = m.num_memorized_tiles;
        m.Set_memorized_tile_value(note >> 1, Stump);
        m.Set_memorized_tile_addr(note >> 1, (ushort)place);
        m.num_memorized_tiles = (ushort)(note + 2);
        int at = ((place & 63) < 32 ? 0 : 1024) + ((place & 4095) < 2048 ? 0 : 2048) + (place & 31) + ((place & 1920) >> 1), to = m.vram_upload_offset >> 1;
        foreach (ushort word in new ushort[] { Turn(at), 0x300, _stump[0], _stump[1], Turn(at + 32), 0x300, _stump[2], _stump[3], 0xFFFF }) m.Set_vram_upload_data(to++, word);
        m.vram_upload_offset += 16;
        m.nmi_load_bg_from_vram = 1;
    }

    private static ushort Turn(int word) => (ushort)(word << 8 | word >> 8 & 255);

    private void Draw()
    {
        foreach (var cut in _cuts)
        {
            int step = (cut.Left >> 2 ^ 7) & 7;
            var image = ModImage.Compose(48, 24, s_pieces.Skip(step * 4).Take(4)
                .Select(p => (Game.Graphics.SpriteChars(p.Char, 8, Palette, false), 0, 0, 8, 8, p.X + Left, p.Y, false, p.Turned)).ToArray());
            Game.Graphics.DrawWorld(image, 0, cut.X - Left, cut.Y, _style);
            if (Game.World.IsPlaying) cut.Left--;
        }
        _cuts.RemoveAll(c => c.Left <= 0);
    }
}
