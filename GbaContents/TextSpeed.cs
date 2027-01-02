using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die Textgeschwindigkeit des GBA: dort stellt man sie in der Spielstand-Auswahl ein (03000006), das Spiel liest sie beim Oeffnen eines Textes (Europa 12838E) und bei jedem Befehl fuer
/// die Geschwindigkeit (12A04C). Beim Oeffnen: langsam 4 Bilder je Zeichen, normal 1, schnell alles auf einmal wie auf dem SNES. Ein Befehl im Text (1 bis 3) gilt bei langsam als 4, bei schnell
/// als 1. Ein Druck auf die Taste zum Sprechen zeigt die ganze Seite sofort, bei langsam geht es danach mit 1 weiter (128D7C). Der Text rueckt je Bild 2 Punkte weiter, bei schnell 3 (081821F4 und
/// 1283D4), auf dem SNES 5. In Triforge: Ram.vwf_line_speed, vwf_line_speed_cur und dialogue_scroll_speed, gezaehlt in Messaging.RenderText_Draw_MessageCharacters und RenderText_Draw_Scroll.
/// </summary>
internal sealed class TextSpeed(ModContext ctx, Func<bool> byHud)
{
    private static readonly int[] s_open = { 4, 1, 0 }, s_scroll = { 1, 1, 2 };

    /// <summary>Die Geschwindigkeit des laufenden Spielstands, in der Auswahl eingestellt; sie geht der allgemeinen vor.</summary>
    public PerFile Own { private get; set; }
    private int Mine => Own?.Get() ?? -1;

    public bool On { get => Mine >= 0 || All; set { if (!value && Mine >= 0) Own.Set(-1); ctx.Settings.Set("TextSpeed", value); } }
    /// <summary>Der Schalter aus dem Menue allein, fuer die Voreinstellungen: was ein Spielstand fuer sich hat, lassen sie stehen.</summary>
    public bool All { get => ctx.Settings.Get("TextSpeed", byHud()); set => ctx.Settings.Set("TextSpeed", value); }
    /// <summary>0 langsam, 1 normal, 2 schnell.</summary>
    public int Pace { get => Mine is >= 0 and var mine ? mine : Common; set { if (Mine >= 0) Own.Set(value); else ctx.Settings.Set("TextPace", value); } }
    private int Common => Math.Clamp(ctx.Settings.Get("TextPace", 1), 0, 2);
    /// <summary>Was ein Spielstand ohne eigenen Wert hat.</summary>
    public int Usual => All ? Common : 1;

    private int _seen = -1;     // die Geschwindigkeit nach unserem letzten Blick; -1: der Text ist noch nicht eingerichtet

    public void Frame()
    {
        var m = Game.Memory;
        if (!On || m.main_module_index != 14 || m.messaging_module == 0 || Abroad.Now) { _seen = -1; return; }
        int speed = m.vwf_line_speed;
        if (_seen < 0)
        {
            Put(m, s_open[Pace]);
            m.dialogue_scroll_speed = (byte)s_scroll[Pace];
        }
        // ein Befehl im Text hat sie gesetzt
        else if (speed != _seen) Put(m, Pace == 0 && speed is >= 1 and <= 3 ? 4 : Pace == 2 && speed > 0 ? 1 : speed);
        // der Knopf zum Sprechen
        else if ((m.filtered_joypad_L & 0x80) != 0) { if (Pace != 0) Put(m, 0); else if (m.vwf_line_speed_cur > 1) Put(m, 1); }
        if (KlangTest.On && _seen != m.vwf_line_speed) ctx.Log($"TEXTTEMPO {_seen}: {speed} -> {m.vwf_line_speed}");
        _seen = m.vwf_line_speed;
    }
    private static void Put(GameMemory m, int speed) => m.vwf_line_speed = m.vwf_line_speed_cur = (byte)speed;
}
