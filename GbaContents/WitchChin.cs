using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Hexenkinn-Fix (Wunsch von pxl_moon): Zwei Punkte unter dem Gesicht der Hexe sind im SNES- und im GBA-Spiel weiss (Figurenblatt 4C, Kachel 10h, Zeile 6, in beiden ROMs Punkt fuer Punkt
/// gleich). In der Satellaview-Sendung sind sie braun wie ihre Haut, also ihr Kinn. Hier wird in dem Blatt, das aus der ROM des Spielers kommt, nur die Farbnummer dieser zwei Punkte geaendert.
/// Der Schalter gilt auch fuer Broadcast Mode: das liest und stellt GbaContentsMod._chin.On. Beide duerfen das Blatt aendern, steht es schon richtig, passiert nichts.
/// </summary>
internal sealed class WitchChin(ModContext ctx, Func<bool> byHud)
{
    private const int Sheet = 0x4C, First = 0x10 * 24 + 2 * 6, Third = 0x10 * 24 + 16 + 6, Dots = 3;       // die drei Bit-Ebenen der Zeile: First, First + 1, Third; Dots sind die zwei rechten Punkte
    private bool _mine;
    private int _wait;

    /// <summary>Ab Werk an. Im GBA Mode aus, dort bleibt es bei den weissen Punkten der ROM.</summary>
    public bool On
    {
        get => Game.Launch.Has("GBA_KINN") ? Game.Launch.Get("GBA_KINN") != "0" : ctx.Settings.Get("WitchChin", !byHud());       // Testschalter
        set { ctx.Settings.Set("WitchChin", value); _wait = 0; }
    }

    /// <summary>Einmal in der Sekunde nachsehen, eine andere Mod kann das Blatt tauschen. Zu sehen ist es, sobald das Spiel das Blatt wieder laedt.</summary>
    public void Frame()
    {
        if (--_wait > 0) return;
        _wait = 60;
        if (!On && !_mine) return;
        var sheet = Game.Graphics.SpriteSheets[(SpriteSheetId)Sheet];
        var raw = Unseen.Peek(() => sheet.Raw.ToArray());
        if (raw.Length != 1536 || (raw[First] & Dots) != Dots || (raw[Third] & Dots) != 0) return;       // nicht die Zeichnung des Spiels
        bool brown = (raw[First + 1] & Dots) == Dots;
        if (On == brown || !brown && (raw[First + 1] & Dots) != 0) return;
        raw[First + 1] ^= Dots;
        Unseen.Peek(() => sheet.ReplaceRaw(raw));
        _mine = On;
        ctx.Log("Hexenkinn: " + (On ? "braun" : "weiss"));
    }
}
