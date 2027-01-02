using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Was Link auf dem GBA zusammen mit einem Gegenstand bekommt (Europa AD530, der Augenblick, in dem er ihn hochhaelt; im SNES-Spiel steht dort nichts davon).
/// </summary>
internal sealed class Finds
{
    private const int MasterSword = 0x01, Bow = 0x0B, Arrows = 10, Whole = 0x80, Hearts = 0xA0;
    private static readonly int[] s_magic = { MasterSword, 0x07, 0x08, 0x12, 0x15, 0x18, 0x19 };       // Feuerstab, Eisstab, Lampe, Somaria, Byrna, Umhang

    private readonly ModContext _ctx;

    public Finds(ModContext ctx)
    {
        _ctx = ctx;
        Game.Events.Player.ItemReceived.Subscribe(e => Found((int)e.Item));
    }

    public bool Magic { get => _ctx.Settings.Get("FindsMagic", true); set => _ctx.Settings.Set("FindsMagic", value); }
    public bool Quiver { get => _ctx.Settings.Get("BowArrows", true); set => _ctx.Settings.Set("BowArrows", value); }

    // die Fueller zaehlt das Spiel selbst herunter, mit seinem Ton
    private void Found(int item)
    {
        if (Abroad.Now) return;
        var m = Game.Memory;
        if (Magic && s_magic.Contains(item) && m.link_magic_power < Whole) m.link_magic_filler = Whole;                                                    // AB418
        if (Magic && item == MasterSword && m.link_health_current < m.link_health_capacity) m.link_hearts_filler = Hearts;                                 // AB3CC
        if (Quiver && item == Bow) m.link_arrow_filler = Arrows;                                                                                         // AD648
    }
}
