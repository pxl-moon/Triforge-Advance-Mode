using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Blitze, die das GBA anders zeigt. Geaendert wird nur das fertige Bild (<see cref="Ppu.Colors"/>), die Farben des Spiels bleiben, wie sie sind.
/// </summary>
internal sealed class Flashes(ModContext ctx)
{
    private const int Ether = 0x18, Bolt = 0xBF, StormTime = 48;

    /// <summary>
    /// Der weisse Hintergrund beim Aether-Medaillon. Das GBA hellt nur noch die Farben 123 und 124 auf (120A24, 134AAC), damit die unsichtbaren Boeden zu sehen sind.
    /// Aus heisst hier: in den vier Raeumen mit solchen Boeden wie auf dem GBA, sonst gar kein Blitz (dort ist es auf dem GBA ein Flackern einzelner Bodenfarben). So macht es auch Triforges eigenes NoFlashes.
    /// </summary>
    public bool EtherFlash { get => ctx.Settings.Get("EtherFlash", false); set => ctx.Settings.Set("EtherFlash", value); }

    /// <summary>Agahnims Blitze verdunkeln den Raum (CB1B8, Dauer in DCC2C), statt ihn weiss flackern zu lassen.</summary>
    public bool Storm { get => ctx.Settings.Get("DarkLightning", true); set => ctx.Settings.Set("DarkLightning", value); }

    private static bool Logs => Game.Launch.Has("GBA_TEST") || Game.Launch.Has("GBA_REGELN");
    private readonly ushort[] _calm = new ushort[128];
    private bool _casting;
    private int _storm;

    public void Frame()
    {
        if (Ppu.Colors is not { } shown) return;
        var m = Game.Memory;
        bool casting = Enumerable.Range(0, 5).Any(i => m.ancilla_type[i] == Ether);
        if (!casting || !_casting) for (int i = 0; i < 128; i++) _calm[i] = m.main_palette_buffer[i];
        if (casting && Logs && m.frame_counter % 8 == 0) ctx.Log($"AETHER Farbe 64: {m.main_palette_buffer[64]:X4}, gezeigt {(EtherFlash ? shown[64] : _calm[64]):X4}");
        if (casting && !EtherFlash)
        {
            bool floors = m.main_module_index == 7 && m.dungeon_room_index is (0x3C or 0x9C or 0x9D or 0xA5);
            shown[0] = _calm[0];
            for (int i = 32; i < 128; i++) if (!floors || i is not (123 or 124)) shown[i] = _calm[i];
        }
        else if (_casting) m.flag_update_cgram_in_nmi = 1;           // danach wieder ganz die Farben des Spiels
        _casting = casting;

        if (Storm && m.main_module_index == 7 && m.intro_times_pal_flash is > 0 and <= 32 && Enumerable.Range(0, 16).Any(k => m.sprite_type[k] == Bolt && m.sprite_state[k] != 0))
            (_storm, m.intro_times_pal_flash) = (StormTime, 0);
        if (_storm == 0) return;
        _storm--;
        if (m.main_module_index != 7 || _storm == 0) { _storm = 0; m.flag_update_cgram_in_nmi = 1; return; }
        int less = _storm < 12 ? _storm * 16 / 12 : _storm <= 36 ? 15 : (StormTime - _storm) * 16 / 12;
        for (int i = 32; i < 128; i++)
        {
            int c = m.main_palette_buffer[i];
            shown[i] = (ushort)(Math.Max((c & 31) - less, 0) | Math.Max((c >> 5 & 31) - less, 0) << 5 | Math.Max((c >> 10 & 31) - less, 0) << 10);
        }
        if (Logs && _storm % 6 == 0) ctx.Log($"GEWITTER {_storm}: {less} Stufen dunkler, Farbe 64 {m.main_palette_buffer[64]:X4} -> {shown[64]:X4}");
    }
}
