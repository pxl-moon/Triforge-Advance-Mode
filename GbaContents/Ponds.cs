using System.Reflection;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die Feen am Wasser (Figur 72), drei Kleinigkeiten wie auf dem GBA. Am Wunschbrunnen schwebt das Teil, das sie zeigt, auf und ab (Europa E0540, USA DF648, Japan
/// E04C0). Am Gluecksteich bekommt Link nach dem Gespraech eine Bombe oder einen Pfeil, die aus ihm aufsteigen, wenn die Fee ihn mehr davon tragen laesst (E13E8).
/// Und die Fee selbst erscheint 70 Punkte ueber dem Teich statt 80 (E099A und E0EB2, in Haus und Pyramide dieselbe Stelle).
/// </summary>
internal sealed class Ponds(ModContext ctx, Func<bool> byHud)
{
    private const int Fairy = 0x72;
    private const RoomId Happiness = (RoomId)0x115;
    private const int MoreBombs = 8, MoreArrows = 12, Told = 9, Lights = 11;         // was die Fee am Teich gerade tut
    private const int OneBomb = 0x27, OneArrow = 0x43, Rising = 2;
    private const int Lower = 6;                                                     // so viel tiefer als im SNES-Spiel steht es in der Mitte (177EA8, 177EC8 und die 4 aus E0540)

    private const int Above = 80, Nearer = 70;                                       // so hoch ueber dem Teich erscheint sie im SNES-Spiel und auf dem GBA

    private static readonly Array s_places = Inner.Table("SpriteMain", "kWishPond2_Dmd");
    private static readonly int[] s_own = s_places == null ? null : Enumerable.Range(0, s_places.Length).Select(i => Inner.Get(s_places, i, "y")).ToArray();
    private static readonly MethodInfo s_receive = Inner.Method("Player", "Link_ReceiveItem", 2);

    private int _shift, _state = -1, _bombs, _arrows, _gift;

    private static readonly bool Test = Game.Launch.Has("GBA_FEEN");                 // Testschalter: an, und die Schritte stehen im Log

    public bool Floats { get => Test || ctx.Settings.Get("WellFloats", byHud()); set => ctx.Settings.Set("WellFloats", value); }
    public bool Gives { get => Test || ctx.Settings.Get("PondGift", true); set => ctx.Settings.Set("PondGift", value); }
    public bool Lowers { get => ctx.Settings.Get("FairyLower", byHud()); set => ctx.Settings.Set("FairyLower", value); }
    public static bool CanFloat => s_places != null;
    public static bool CanGive => s_receive != null;

    public void Forget() => (_state, _gift) = (-1, 0);

    public void Frame()
    {
        var m = Game.Memory;
        int at = !Game.World.IsIndoors ? -1 : Enumerable.Range(0, 16).FirstOrDefault(k => m.Get_sprite_type(k) == Fairy && m.Get_sprite_state(k) != 0 && m.Get_sprite_A(k) == 0 && m.Get_sprite_B(k) == 0, -1);
        int state = at < 0 ? -1 : m.Get_sprite_ai_state(at), before = _state;
        bool pond = Game.World.Room == Happiness;
        if (CanFloat) Shift(Floats && !pond && state is 5 or 6 or 11 or 12 ? Lower + Swing(m.frame_counter) : 0);
        _state = state;
        if (at >= 0) Place(m, at);
        if (at >= 0 && pond && Gives && CanGive) Follow(before, state);
        (_bombs, _arrows) = (m.link_bomb_upgrades, m.link_arrow_upgrades);
    }

    // Tabelle 1757A0: ein Sinus mit 256 Schritten fuer die halbe Runde; eine Bewegung hin und her dauert 128 Bilder und geht 8 Punkte weit
    private static int Swing(int frame)
    {
        int way = (int)(256 * Math.Sin(Math.PI * (frame * 4 & 255) / 256)) >> 5;
        return (frame & 0x40) != 0 ? -way : way;
    }

    private void Shift(int shift)
    {
        if (shift == _shift) return;
        for (int i = 0; i < s_own.Length; i++) Inner.Put(s_places, i, "y", s_own[i] + shift);
        _shift = shift;
    }

    // Sie steht, wo das Spiel sie hinsetzt, und bewegt sich nicht: am Abstand zum Teich ist zu sehen, ob sie schon richtig steht
    private void Place(GameMemory m, int pond)
    {
        int fairy = Enumerable.Range(0, 16).FirstOrDefault(k => m.Get_sprite_type(k) == Fairy && m.Get_sprite_state(k) != 0 && m.Get_sprite_B(k) != 0, -1);
        if (fairy < 0) return;
        int Y(int k) => m.sprite_y_lo[k] | m.sprite_y_hi[k] << 8;
        int above = Y(pond) - Y(fairy), want = Lowers ? Nearer : Above;
        if (above == want || above is not (Above or Nearer)) return;
        int y = Y(pond) - want;
        (m.sprite_y_lo[fairy], m.sprite_y_hi[fairy]) = ((byte)y, (byte)(y >> 8));
        if (Game.Launch.Has("GBA_FEENHOEHE")) ctx.Log($"FEE Raum {m.dungeon_room_index:X}, Teich {Y(pond)}, Fee {Y(pond) - above} -> {y}, Helligkeit {m.INIDISP_copy}, Bild {m.frame_counter}");       // Testschalter
    }

    private void Follow(int before, int state)
    {
        if (before == state) return;
        var m = Game.Memory;
        if (Test) ctx.Log($"TEICH {before} -> {state}, Bomben {m.link_bomb_upgrades}, Pfeile {m.link_arrow_upgrades}");
        if (before == MoreBombs && state == Told) _gift = m.link_bomb_upgrades > _bombs ? OneBomb : 0;
        else if (before == MoreArrows && state == Told) _gift = m.link_arrow_upgrades > _arrows ? OneArrow : 0;
        else if (before == Lights && state == 0 && _gift != 0)
        {
            m.item_receipt_method = Rising;
            s_receive.Invoke(null, s_receive.GetParameters().Select((p, i) => Convert.ChangeType(i == 0 ? _gift : 0, p.ParameterType)).ToArray());
            if (Test) ctx.Log($"TEICH gibt {_gift:X2}");
            _gift = 0;
        }
    }
}
