using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Was Links Gegenstaende nur auf dem GBA zerschlagen. Alles laeuft dort durch eine Stelle (Europa A1104), draussen 8CE24, drinnen 824F8; im SNES-Spiel rufen sie nur das
/// Schwert, der Hammer (nur Pfloecke) und das Pulver (nur Buesche). Gerufen wird sie auf dem GBA auch von Pfeil (11A788), rotem Bumerang (122CF8), Feuerstab (1185CC) und Lampe (AD278).
/// Jeder Aufruf mit dem goldenen Schwert am Guertel zerbricht drinnen auch Kruege (82618). Zerbrochen wird ueber Triforge: was darunter liegt, kommt genau wie im Spiel heraus,
/// und was schon weg ist, bricht kein zweites Mal. Im Palast der vier Schwerter gelten weiter seine eigenen Regeln (<see cref="Puzzles"/>).
/// </summary>
internal sealed class Breaking(GbaContentsMod mod, ModContext ctx, Signs signs)
{
    private const int Hammer = 2, Powder = 0x40, Spinning = 3, Gold = 4, Red = 2;                                     // was Link in der Hand hat; die Drehattacke; Schwert und Bumerang
    private const int FireShot = 2, Boomerang = 5, Flame = 0x2F, Places = 10;
    private const int Stone = 0x20F, Bush = 0x36, DarkBush = 0x72A;
    private const int Poke = 4, Mallet = 12;                                                                          // Zeilen der Tabellen 1699A0 und 169948
    private const int Strikes = 1, Scatters = 9, Halfway = 5;

    private readonly int[] _flames = new int[Places];
    private int _used, _turn, _hand;

    /// <summary>Ein Busch wurde mit dem Hammer platt geschlagen.</summary>
    public Action BushFlattened;

    public bool SpinGrass { get => ctx.Settings.Get("SpinGrass", true); set => ctx.Settings.Set("SpinGrass", value); }
    public bool HammerBreaks { get => ctx.Settings.Get("HammerBreaks", true); set => ctx.Settings.Set("HammerBreaks", value); }
    public bool GoldenPots { get => ctx.Settings.Get("GoldenPots", true); set => ctx.Settings.Set("GoldenPots", value); }
    public bool ArrowPots { get => ctx.Settings.Get("ArrowPots", false); set => ctx.Settings.Set("ArrowPots", value); }
    public bool PowderPots { get => ctx.Settings.Get("PowderPots", false); set => ctx.Settings.Set("PowderPots", value); }
    public bool BoomerangCuts { get => ctx.Settings.Get("BoomerangCuts", false); set => ctx.Settings.Set("BoomerangCuts", value); }
    public bool FireBurns { get => ctx.Settings.Get("FireBurns", false); set => ctx.Settings.Set("FireBurns", value); }

    /// <summary>Jedes Bild, nachdem das Spiel gerechnet hat.</summary>
    public void Frame()
    {
        var m = Game.Memory;
        int used = m.player_handler_timer, turn = m.step_counter_for_spin_attack, hand = m.link_item_in_hand, usedBefore = _used, turnBefore = _turn, handBefore = _hand;
        (_used, _turn, _hand) = (used, turn, hand);
        bool plays = Game.World.IsPlaying && mod.Here == null && !Abroad.Now, inside = Game.World.IsIndoors, gold = m.link_sword_type == Gold;
        int way = m.link_direction_facing >> 1 & 3;
        for (int k = 0; k < Places; k++)
        {
            int kind = m.ancilla_type[k], burns = kind == Flame ? m.ancilla_timer[k] : 0, burnt = _flames[k];
            _flames[k] = burns;
            if (!plays) continue;
            // der Schuss des Feuerstabs in jedem Bild, in dem er fliegt (1185CC); die Lampe einmal, wenn Link sie benutzt (AD278)
            if (kind == FireShot && m.ancilla_step[k] == 0 && FireBurns && (!inside || gold)) Break(X(k) + 8, Y(k) + 8, m.ancilla_floor[k]);
            if (burns > burnt && FireBurns && (!inside || gold)) Hit(Poke + way);
            // der rote Bumerang, solange er unterwegs ist, hin und zurueck (122CF8). Ein Krug im Weg laesst ihn umkehren, bevor er ihn erreicht, erst auf dem Rueckweg fliegt er darueber. Schilder faellt er im Augenblick des Werfens immer, danach nur ab Schwert 2 (8D1E4)
            if (kind == Boomerang && m.ancilla_aux_timer[k] != 0 && m.link_item_boomerang == Red && BoomerangCuts)
            {
                if (inside) { if (gold) Break(X(k) + 8, Y(k) + 8, m.ancilla_floor[k]); }
                else if (Break(X(k) + 8, Y(k) + 8) == null && (hand != 0 || m.link_sword_type is >= 2 and <= Gold)) signs.Chop(X(k) + 8, Y(k) + 8);
            }
        }
        if (!plays) return;
        if (inside)
        {
            mod.Puzzles.GoldenSword(GoldenPots);
            mod.Puzzles.Arrows(ArrowPots);
            // das Pulver allein zerbricht auch auf dem GBA keinen Krug, nur mit dem goldenen Schwert (A3754, 82618). Im neunten Schritt faellt es, und das Spiel legt es im selben Bild weg
            if (PowderPots && gold && (handBefore & Powder) != 0 && (hand & Powder) == 0 && usedBefore == Scatters - 1 && used == 0) Hit(Poke + way);
            return;
        }
        // ROM 9D608: im fuenften Schritt jeder Drehung prueft das GBA zusaetzlich die Stelle unter Link, im SNES-Spiel bleibt genau dieses Gras stehen
        if (SpinGrass && m.link_player_handler_state == Spinning && turn == Halfway && turnBefore != Halfway) Break(m.link_x_coord + 8, m.link_y_coord + 20);
        if (HammerBreaks && (hand & Hammer) != 0 && used == Strikes && usedBefore != Strikes) Smash(Puzzles.s_swordX[Mallet + way], Puzzles.s_swordY[Mallet + way]);

        int X(int k) => m.ancilla_x_lo[k] | m.ancilla_x_hi[k] << 8;
        int Y(int k) => m.ancilla_y_lo[k] | m.ancilla_y_hi[k] << 8;
        void Hit(int at) => Break(m.link_x_coord + Puzzles.s_swordX[at], m.link_y_coord + Puzzles.s_swordY[at]);
    }

    // ROM 8CF10 bis 8D08E: kleine Steine (in der Schattenwelt Schaedel) und Buesche, kein Gras und keine schweren Steine
    private void Smash(int dx, int dy)
    {
        int x = Game.Memory.link_x_coord + dx, y = Game.Memory.link_y_coord + dy, kind = Game.Memory.Get_overworld_tileattr(Signs.Place(x, y) >> 1);
        if (kind is not (Stone or Bush or DarkBush) || Break(x, y, null, kind == Stone) == null) return;
        if (kind != Stone) BushFlattened?.Invoke();
    }

    private static Terrain? Break(int x, int y, int? floor = null, bool rocks = false) => Game.World.Break(x, y, floor, rocks);
}
