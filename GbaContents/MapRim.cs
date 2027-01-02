using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Der Wolkenrand um die klassische Karte der Schattenwelt. Das SNES-Spiel laedt dort nur die Mitte (32 x 32 Felder, WorldMap_LoadDarkWorldMap) ueber die Karte der Lichtwelt, deren Rand
/// bleibt stehen. Das GBA hat eine eigene ganze Karte (Europa 43CBE8): 36 Felder des Rands zeigen eine andere Wolke. Gesetzt werden nur sie, im Bildspeicher, solange genau diese Karte zu sehen ist.
/// </summary>
internal sealed class MapRim(ModContext ctx)
{
    private const int Side = 64, Plane = 128, First = 16, Last = 48;                  // 64 x 64 Felder in der Ebene von 128 x 128; die Mitte ist die Schattenwelt
    private byte[] _map;
    private bool _told;

    public bool On { get => ctx.Settings.Get("MapRim", false); set => ctx.Settings.Set("MapRim", value); }
    public void Set(GbaPack rom) => _map = rom.DarkMap();

    public void Frame()
    {
        var m = Game.Memory;
        if (!On || _map == null || m.main_module_index != 14 || m.submodule_index is not (7 or 10) || m.BGMODE_copy != 7 || Ppu.Video is not { } video) { _told = false; return; }
        if (_told) return;
        for (int y = First; y < Last; y++) for (int x = First; x < Last; x++) if ((video[y * Plane + x] & 255) != _map[y * Side + x]) return;      // die Lichtwelt, eine Karte einer anderen Mod oder noch nicht geladen
        int count = 0;
        for (int i = 0; i < _map.Length; i++)
        {
            int at = i / Side * Plane + i % Side;
            if ((video[at] & 255) == _map[i]) continue;
            video[at] = (ushort)(video[at] & 0xFF00 | _map[i]);
            count++;
        }
        _told = true;
        ctx.Log($"Karte der Schattenwelt: {count} Wolken am Rand wie auf dem GBA");
    }
}

public sealed partial class GbaRom
{
    /// <summary>Die Karte der Schattenwelt mit ihrem Rand, 64 x 64 Kachelnummern (Europa 43CBE8).</summary>
    public byte[] DarkMap() => _rom[(_at.Colors + 0x2FA0)..(_at.Colors + 0x3FA0)];
}
