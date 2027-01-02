using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Den Flug mit der Floete abbrechen: auf der Karte bricht die Taste B ab, mit einem eigenen Ton, und der Vogel setzt Link dort ab, wo er ihn geholt hat (Europa B3B9C: Zustand 10 und 11,
/// Ton 2F). B zaehlt sofort, auch solange die Karte sonst noch auf keine Taste hoert (B3BA6, der Zaehler erst ab B3BD4). Im SNES-Spiel waehlt B den Platz wie jede andere Taste. Das Spiel selbst laesst das Laden des neuen Gebiets aus, wenn in seinem Zaehler (some_menu_ctr) die 40 steht;
/// Triforge hat das fuer seine eigene Einstellung mit X, die daneben weiter gilt.
/// </summary>
internal sealed class FluteCancel
{
    private const int Interface = 14, FluteMap = 10, Choosing = 5, Loading = 6;
    private const byte Stay = 0x40;
    private const float Loud = 0.5f;

    private readonly GbaContentsMod _mod;
    private readonly ModContext _ctx;

    public FluteCancel(GbaContentsMod mod, ModContext ctx)
    {
        (_mod, _ctx) = (mod, ctx);
        Game.Events.Input.Read.Subscribe(Read);
    }

    public bool On { get => _ctx.Settings.Get("FluteCancel", true); set => _ctx.Settings.Set("FluteCancel", value); }

    private void Read(InputArgs e)
    {
        var m = Game.Memory;
        if (m.main_module_index != Interface || m.submodule_index != FluteMap || m.overworld_map_state != Choosing || (e.Held & Buttons.B) == 0) return;
        if (!On || _mod.Pack == null || Abroad.Now) return;
        bool now = (e.Pressed & Buttons.B) != 0;
        e.Held &= ~Buttons.B;                                    // eine noch gehaltene Taste waehlt auf dem GBA auch nichts aus
        if (!now) return;
        if (Game.Launch.Has("GBA_GEGEN")) _ctx.Log($"GEGEN Flug abgebrochen, Zaehler {m.some_menu_ctr}");
        m.some_menu_ctr = Stay;
        m.overworld_map_state = Loading;
        if (!Game.Sound.PlayEffectFile(_ctx, _mod.Pack.Sound("2F"), 0, Loud)) _ctx.LogWarning("Ton 2F fehlt");
    }
}
