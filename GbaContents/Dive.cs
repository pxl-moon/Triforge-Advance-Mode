using System;
using System.Linq;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Tauchen mit den Flossen, das es nur auf dem GBA gibt. Ablauf aus der ROM (Europa 98B34): Wer schwimmt und die Schwerttaste (B) neu drueckt, ist 32 Bilder
/// unter Wasser und kann danach 64 Bilder lang nicht wieder tauchen; er schwimmt dabei weiter. Unten verfaellt jeder Treffer wie unter dem magischen
/// Umhang (9E61C). Zu sehen ist die Wasserfontaene des Hineinspringens; in Raeumen liegt Link hinter der Wasserebene und allen anderen Figuren (A51CC), draussen ist nur sein
/// Schatten auf dem Wasser zu sehen (A5E60).
/// </summary>
internal sealed class Dive(ModContext ctx)
{
    internal enum Where { Off, Palace, Everywhere }

    private const int Swimming = 4, Under = 32, Rest = 64, Splash = 0x15, Hidden = 12;
    private const int Colors = 128 + 7 * 16;                       // Links Farbreihe
    private const int WaterR = 8, WaterG = 9, WaterB = 23;         // die Farbe der Wasserebene im Wasserraum: Mittel ihrer drei Blautoene in der ROM (62, 71, 191)
    private readonly ushort[] _dry = new ushort[16], _wet = new ushort[16];
    private int _under, _rest, _hits;
    private bool _tinted, _hidden;

    /// <summary>Der Schalter im Menue. Neuer Inhalt, ab Werk ueberall (<see cref="Presets"/>).</summary>
    public Where Allowed { get => s_forced ?? (Where)ctx.Settings.Get("Diving", (int)Where.Everywhere); set => ctx.Settings.Set("Diving", (int)value); }

    /// <summary>Jedes Bild, nachdem das Spiel Link und die Gegner bewegt hat.</summary>
    public void Frame(bool palace)
    {
        var m = Game.Memory;
        Narrow(palace);
        bool swims = m.link_player_handler_state == Swimming && m.link_item_flippers != 0 && Allowed != Where.Off && (palace || Allowed == Where.Everywhere);
        if (!swims || m.main_module_index is not (7 or 9)) { if (!swims) _under = 0; Show(false); return; }
        if (Game.World.IsPlaying)
        {
            if (_under > 0) { if (--_under == 0) { _rest = Rest; if (Test) ctx.Log($"TAUCHEN endet, Herzen {m.link_health_current}, Treffer verfallen {_hits}"); } }
            else if (_rest > 0) _rest--;
            else if ((m.filtered_joypad_H & 0x80) != 0 || Danger())      // B, nicht A (98BD6: 0547, dieselbe Taste wie beim Schwerthieb 9DB68); einen Schwimmzug machen A, B und Y
            {
                _under = Under;
                Spray();
                _hits = 0;
                if (Test) ctx.Log($"TAUCHEN beginnt bei {Game.Link.X & 511},{Game.Link.Y & 511}, Herzen {m.link_health_current}");
            }
        }
        // Die Gegner sind nach Link an der Reihe: was sie ihm in diesem Bild angetan haben, gilt erst im naechsten
        if (_under > 0 && (m.link_give_damage != 0 || m.link_incapacitated_timer != 0))
        {
            _hits++;
            m.link_give_damage = m.link_auxiliary_state = m.link_incapacitated_timer = 0;
        }
        Show(_under > 0);
    }

    // Testschalter --GBA_TAUCHEN: 1 taucht von selbst, sobald etwas nahe ist; Aus, Palast, Ueberall stellen den Schalter fuer diesen Lauf
    private static readonly bool Test = Game.Launch.Has("GBA_TEST") || Game.Launch.Has("GBA_TAUCHEN"), Always = Game.Launch.Get("GBA_TAUCHEN") == "1";
    private static readonly Where? s_forced = Game.Launch.Get("GBA_TAUCHEN") switch { "Aus" => Where.Off, "Palast" => Where.Palace, "Ueberall" => Where.Everywhere, _ => null };

    private static bool Danger() => Always && Game.Actors.OfType<Sprite>().Any(s => s.Exists && (int)s.SpriteType.Id is >= 0x5D and <= 0x6B
        && Math.Abs(s.X - Game.Link.X) < 24 && Math.Abs(s.Y - Game.Link.Y) < 24);

    /// <summary>Ein geladener Spielstand bringt seine eigenen Farben mit. Wurde er beim Tauchen gespeichert, sind es die nassen; daneben merkt sich das Spiel die richtigen.</summary>
    public void Forget()
    {
        var m = Game.Memory;
        _under = _rest = 0;
        _tinted = _hidden = false;
        if (m.link_player_handler_state != Swimming) return;
        if (m.link_visibility_status == Hidden) m.link_visibility_status = 0;
        var dry = Enumerable.Range(0, 16).Select(i => m.aux_palette_buffer[Colors + i]).ToArray();
        if (Enumerable.Range(1, 15).All(i => m.Get_main_palette_buffer(Colors + i) == Half(dry[i]))) Put(dry);
    }

    private void Show(bool under)
    {
        var m = Game.Memory;
        bool inside = Game.World.IsIndoors;
        if (under && !inside)
        {
            m.link_visibility_status = Hidden;
            _hidden = true;
            Shade();
        }
        else if (_hidden) { _hidden = false; if (m.link_visibility_status == Hidden) m.link_visibility_status = 0; }

        // Unser Wasser ist ins Raumbild gemalt und kann nicht vor Link liegen. Link bekommt deshalb die Farben, die er dahinter haette: halb seine, halb die des Wassers
        if (under && inside)
        {
            if (!_tinted) for (int i = 1; i < 16; i++) { _dry[i] = m.Get_main_palette_buffer(Colors + i); _wet[i] = Half(_dry[i]); }
            _tinted = true;
            Put(_wet);
            Below();
        }
        else if (_tinted) { _tinted = false; Put(_dry, _wet); }
    }

    // Links eigener Schatten, wo er auch im Original liegt: Versatz je Blickrichtung (Europa 16C2BC und 16C2C8), dieselbe Kachel zweimal, die zweite gespiegelt (16AF40).
    // Das Spiel hat beides in seinen eigenen Tabellen genauso, zeichnet aber nichts davon, solange Link unsichtbar ist: die zwei Stuecke kommen auf seine freien Plaetze.
    // Seine Liste hat es da schon uebergeben, deshalb geht es direkt in die, aus der gezeichnet wird. Fehlt der Zugriff nach einem Update, bleibt ein einfacher runder Schatten.
    private static readonly int[] s_right = { 0, 0, -1, 1 }, s_down = { 16, 16, 17, 17 };
    private static void Shade()
    {
        var m = Game.Memory;
        int way = m.link_direction_facing_mirror >> 1 & 3, at = (m.sort_sprites_offset_into_oam_buffer + 0x28) >> 2;
        int x = Game.Link.X - m.BG2HOFS_copy2 + s_right[way], y = Game.Link.Y - m.BG2VOFS_copy2 + s_down[way];
        if (Title.Drawn() is not { Length: >= 0x110 } list) { Game.Graphics.DrawShadow(Game.Link.X + 8, Game.Link.Y + 20); return; }
        if (at > 126 || y is < 0 or >= 224) return;
        int look = 0x286C & 0xCFFF | m.oam_priority_value_2;
        if (m.link_palette_bits_of_oam == 0) look = look & 0xF1FF | 0x600;
        for (int i = 0; i < 2; i++, at++, x += 8, look |= 0x4000)
        {
            (list[2 * at], list[2 * at + 1]) = ((ushort)(x & 255 | y << 8), (ushort)look);
            int eight = 0x100 + at / 8, bit = at % 8 * 2;       // Bildrand und Groesse (8 x 8): zwei Bit je Stueck
            list[eight] = (ushort)(list[eight] & ~(3 << bit) | (x >> 8 & 1) << bit);
        }
    }

    // Groesse und Bildrand eines Stuecks stehen zweimal da: einzeln und noch einmal gepackt, vier Stuecke je Byte. So holt es sich das Bild
    private static void Resize(int piece, byte more)
    {
        var m = Game.Memory;
        m.SetByte(Sizes + piece, more);
        int four = Packed + piece / 4, at = piece % 4 * 2;
        m.SetByte(four, (byte)(m.Byte(four) & ~(3 << at) | more << at));
    }

    // Ueber einer anderen Figur liegt, wer in der Bilderliste weiter vorn steht. In Raeumen mit zwei Ebenen kommt Link dort vor den Walzen und Kugeln (Platz 56,
    // sie ab 80) und laege beim Tauchen auf ihnen. Auf dem GBA ist er unter Wasser hinter allem: seine Stuecke ruecken so lange auf die letzten Plaetze.
    private static void Below()
    {
        var m = Game.Memory;
        int first = m.sort_sprites_offset_into_oam_buffer >> 2;
        bool Free(int i) => m.Byte(Pieces + i * 4 + 1) == Unused;
        var own = Enumerable.Range(first, 16).Where(i => i < 128 && !Free(i)).ToArray();
        int to = 128 - own.Length;
        if (own.Length == 0 || own[^1] >= to || Enumerable.Range(to, own.Length).Any(i => !Free(i))) return;
        foreach (int from in own)
        {
            for (int b = 0; b < 4; b++) m.SetByte(Pieces + to * 4 + b, m.Byte(Pieces + from * 4 + b));
            m.SetByte(Pieces + from * 4 + 1, Unused);
            Resize(to, (byte)(m.Byte(Sizes + from) & 3));
            to++;
        }
    }

    private const int Pieces = 0x800, Packed = 0xA00, Sizes = 0xA20;       // die Bilderliste des Spiels: 128 Stuecke zu 4 Byte, dazu Groesse und Bildrand
    private const byte Unused = 0xF0;

    // zurueck nur, wo noch die eigene Farbe steht: beim Verlassen des Raums hat das Spiel vielleicht schon neue geladen
    private static void Put(ushort[] colors, ushort[] over = null)
    {
        var m = Game.Memory;
        for (int i = 1; i < 16; i++) if (over == null || m.Get_main_palette_buffer(Colors + i) == over[i]) m.Set_main_palette_buffer(Colors + i, colors[i]);
        m.flag_update_cgram_in_nmi = 1;
    }

    private static ushort Half(ushort c) => (ushort)((c & 31) + WaterR >> 1 | (c >> 5 & 31) + WaterG >> 1 << 5 | (c >> 10 & 31) + WaterB >> 1 << 10);

    // Die zwei Haelften der Fontaene stehen auf dem GBA enger zusammen: 6 statt 11 Punkte neben Link (ADEEA), beim Tauchen wie beim Hineinspringen
    private const int Near = 6, Wide = 11;

    private readonly bool[] _known = new bool[5];

    /// <summary>Im Palast auch die Fontaene des Spiels beim Hineinspringen so eng setzen wie auf dem GBA: einmal, wenn sie neu auftaucht.</summary>
    private void Narrow(bool palace)
    {
        var m = Game.Memory;
        for (int i = 0; i < 5; i++)
        {
            bool there = m.ancilla_type[i] == Splash;
            if (there && !_known[i] && palace)
            {
                int x = (m.ancilla_x_lo[i] | m.ancilla_x_hi[i] << 8) + Wide - Near;
                (m.ancilla_x_lo[i], m.ancilla_x_hi[i]) = ((byte)x, (byte)(x >> 8));
            }
            _known[i] = there;
        }
    }

    // dieselbe Fontaene wie beim Sprung ins Wasser, mit ihrem Ton (ADE70; im SNES-Spiel AncillaAdd_Splash)
    private void Spray()
    {
        var m = Game.Memory;
        int slot = 4;
        for (int i = 0; i < 5; i++) if (m.ancilla_type[i] == Splash) return;
        while (slot >= 0 && m.ancilla_type[slot] != 0) slot--;
        Game.Sound.PlayEffect(SoundEffect.BigSplash);
        if (slot < 0) return;
        int x = Game.Link.X - Near, y = Game.Link.Y + 8;
        m.ancilla_type[slot] = Splash;
        _known[slot] = true;
        m.ancilla_floor[slot] = m.link_is_on_lower_level;
        m.ancilla_floor2[slot] = m.link_is_on_lower_level_mirror;
        m.ancilla_x_vel[slot] = m.ancilla_y_vel[slot] = m.ancilla_objprio[slot] = m.ancilla_U[slot] = m.ancilla_item_to_link[slot] = 0;
        m.ancilla_numspr[slot] = 12;
        m.ancilla_aux_timer[slot] = 2;
        (m.ancilla_x_lo[slot], m.ancilla_x_hi[slot], m.ancilla_y_lo[slot], m.ancilla_y_hi[slot]) = ((byte)x, (byte)(x >> 8), (byte)y, (byte)(y >> 8));
    }
}
