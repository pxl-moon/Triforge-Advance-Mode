using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Ganons Arm mit dem Dreizack, wie ihn das GBA zeichnet. Zwei Stellen sind in der ROM anders (Europa 17DD64, USA 17C4FC, Japan 17D8FC; in allen drei gleich): der
/// Unterarm in Haltung 15 und die zwei Stuecke der Hand, wenn er den Dreizack haelt. Seine Schatten haben im Spiel eine eigene Tabelle und behalten den alten Arm.
/// Dazu ein eigener Schalter, den es auf dem GBA nicht gibt (Wunsch von pxl_moon): dort verschwindet der Stab in dieser Haltung hinter der Schulter, hier laeuft er davor durch und erst an der Faust dahinter.
/// </summary>
internal sealed class GanonArm(ModContext ctx, Func<bool> byHud)
{
    private const int Forearm = 15 * 12 + 8;
    private static readonly Array s_hold = Inner.Table("SpriteMain", "kGanon_HoldDmd"), s_body = Inner.Table("SpriteMain", "kGanon_Draw_Char");
    private static readonly int[] s_own = Works ? new[] { Inner.Get(s_hold, 0, "char_flags"), Inner.Get(s_hold, 1, "char_flags"), Convert.ToInt32(s_body.GetValue(Forearm)) } : null;
    private static readonly int[] s_gba = { 0x0C0A, 0x0C4A, 0x48 };

    private bool _changed;

    public bool On { get => Game.Launch.Has("GBA_ARM") || ctx.Settings.Get("GanonArm", byHud()); set => ctx.Settings.Set("GanonArm", value); }       // Testschalter
    public bool Staff { get => Game.Launch.Has("GBA_STAB") ? Game.Launch.Get("GBA_STAB") != "0" : ctx.Settings.Get("GanonStaff", !byHud()); set => ctx.Settings.Set("GanonStaff", value); }       // Testschalter
    public static bool Works => s_hold is { Length: 2 } && s_body is { Length: > Forearm };

    public void Frame()
    {
        if (!Works) return;
        if (_changed && Staff) InFront();
        if (On == _changed) return;
        _changed = !_changed;
        var to = _changed ? s_gba : s_own;
        for (int i = 0; i < 2; i++) Inner.Put(s_hold, i, "char_flags", to[i]);
        s_body.SetValue(Convert.ChangeType(to[2], s_body.GetType().GetElementType()), Forearm);
    }

    private const int Ganon = 0xD6, Holds = 9, Hand = 10, Shaft = 0x64, Prongs = 0x44, Spare = 0x75;

    // Ueber einem anderen Stueck liegt, was in der Bilderliste weiter vorn steht. Das Spiel legt die zwei Stuecke der Hand in dieser Haltung immer auf die festen Plaetze
    // 10 und 11, der Dreizack (vier Stuecke Stab, dann die Zinken) kommt danach. Dieselben sieben Plaetze in anderer Reihenfolge: die zwei oberen Stuecke des Stabs liegen
    // ueber der Schulter und kommen nach vorn, die an der Faust und darunter bleiben hinter der Hand.
    private static readonly int[] s_order = { 2, 3, 0, 1, 4, 5, 6 };
    // Ein Stueck Stab ohne die vier Punkte, die auf der Hand laegen (es wird senkrecht gespiegelt gezeichnet). Es kommt auf ein Feld, das im Blatt des Spiels als unbenutzt durchgekreuzt ist
    private static bool Shorten()
    {
        if (Textbox.Screen is not { } all) return false;
        const int Sheet = 0x5000;
        for (int i = 0; i < 16; i++) all[Sheet + 16 * Spare + i] = (ushort)(all[Sheet + 16 * Shaft + i] & ((i & 7) < 2 ? 0x3F3F : 0xFFFF));
        return true;
    }

    private static void InFront()
    {
        var m = Game.Memory;
        if (!Game.Actors.OfType<Sprite>().Any(s => (int)s.GameType == Ganon && m.Get_sprite_G(s.Slot) == Holds) || Title.Drawn() is not { Length: >= 0x110 } list) return;
        int Tile(int i) => list[2 * i + 1] & 0xFF;
        if (Tile(Hand) != (s_gba[0] & 0xFF) || Tile(Hand + 1) != (s_gba[1] & 0xFF)) return;
        int first = Enumerable.Range(Hand + 2, 128 - 5 - Hand - 2).FirstOrDefault(i => Tile(i) == Shaft && Tile(i + 1) == Shaft && Tile(i + 2) == Shaft && Tile(i + 3) == Shaft && Tile(i + 4) == Prongs);
        if (first == 0) return;
        int[] places = { Hand, Hand + 1, first, first + 1, first + 2, first + 3, first + 4 };
        int More(int i) => list[0x100 + i / 8] >> i % 8 * 2 & 3;        // Bildrand und Groesse: zwei Bit je Stueck
        var had = places.Select(i => (Place: list[2 * i], Look: list[2 * i + 1], More: More(i))).ToArray();
        // Hand und Armband sind ein einziges Stueck, und das zweite Stueck des Stabs deckt unten links auch den Rand der Hand zu: dort hoert es auf, wo die Hand beginnt
        var (stick, hand) = (had[3], had[0]);
        if ((stick.Place & 0xFF) - (hand.Place & 0xFF) == 8 && (stick.Place >> 8) - (hand.Place >> 8) == -1 && (stick.Look & 0xC000) == 0x8000 && Shorten()) had[3].Look = (ushort)(stick.Look & ~0xFF | Spare);
        for (int n = 0; n < places.Length; n++)
        {
            int i = places[n], bit = i % 8 * 2;
            var (place, look, more) = had[s_order[n]];
            (list[2 * i], list[2 * i + 1]) = (place, look);
            list[0x100 + i / 8] = (ushort)(list[0x100 + i / 8] & ~(3 << bit) | more << bit);
        }
    }
}
