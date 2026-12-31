using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Ein Stromschlag verpixelt den Raum. Triforge laesst dabei unsere Raumbilder weg und zeigt den Raum des SNES-Spiels, der darunter liegt:
/// deshalb zeichnet die Mod den verpixelten Palast selbst, hinter allen Figuren. Stufen nach der ROM (8C004): je Bild eine mehr, bis 12, dann zurueck;
/// Stufe n gibt Bloecke von n + 1 Punkten, gezaehlt vom Bildrand des GBA. Das SNES-Spiel geht mit denselben Stufen nur bis 7 Punkte.
/// Genauso auf dem Warp-Feld: dort wird das Bild dabei dunkel, der Raum wechselt, und es kommt wieder. Nur Link bleibt die ganze Zeit zu sehen.
/// </summary>
internal sealed class Mosaic
{
    private const int Margin = 24;
    private uint[] _room;
    private int _left, _top, _wide, _high;
    private RoomId? _of;
    private const int WarpPad = 0x15, Swaps = 2, Returns = 0xD;       // Untermodul des Spiels und seine Schritte: davor dunkler (0 bereitet nur vor), ab Returns wieder heller

    /// <param name="low">Das untere Stockwerk (512 x 512), wenn der Raum eines hat.</param>
    public void Frame(uint[] low)
    {
        var m = Game.Memory;
        int block = (m.mosaic_level >> 4) + 1, light = 31;
        if (m.main_module_index == 7 && m.submodule_index == WarpPad)
            light = m.subsubmodule_index == 0 ? 31 : m.subsubmodule_index is >= Swaps and < Returns ? 0 : 31 - Math.Min(31, (int)m.palette_filter_countdown);
        if (block == 1 && light == 31) { _room = null; return; }
        if (_of != Game.World.Room) (_of, _room) = (Game.World.Room, null);
        var (x0, y0, wide, high) = Game.World.View;
        if (_room == null || x0 - _left < block || y0 - _top < block || x0 + wide > _left + _wide || y0 + high > _top + _high) Read(x0, y0, wide, high, low);
        int gx = m.BG2HOFS_copy2 + 8, gy = Math.Clamp(Game.Link.Y + 1, m.BG2VOFS_copy2 + 80, m.BG2VOFS_copy2 + 143) - 80;     // wo das Bild des GBA beginnt
        var picture = new uint[wide * high];
        for (int y = 0; y < high; y++)
        {
            int row = (Start(y0 + y - gy, block) + gy - _top) * _wide + gx - _left;
            for (int x = 0; x < wide; x++) picture[y * wide + x] = Dim(_room[row + Start(x0 + x - gx, block)], light);
        }
        Game.Graphics.DrawWorldStanding(new ModImage(wide, high, picture), 0, x0, y0 - 1, y0 - 64, 3);        // Figuren zeichnet das Spiel ein Pixel tiefer als den Hintergrund
        m.MOSAIC_copy = 0;
        if (Game.Launch.Has("GBA_TEST") || Game.Launch.Has("GBA_TOUR")) Seen?.Invoke($"MOSAIK {block} Punkte, Licht {light}, Schritt {m.submodule_index:X}/{m.subsubmodule_index:X}, Raum {_of}, Bild {x0},{y0} {wide}x{high}, Raster ab {gx},{gy}");
    }

    public Action<string> Seen;

    private static uint Dim(uint c, int light) =>
        light == 31 ? c : c & 0xFF000000 | (c >> 16 & 255) * (uint)light / 31 << 16 | (c >> 8 & 255) * (uint)light / 31 << 8 | (c & 255) * (uint)light / 31;

    private static int Start(int at, int block) => at - ((at % block + block) % block);

    private void Read(int x0, int y0, int wide, int high, uint[] low)
    {
        (_left, _top) = (x0 - Margin & ~7, y0 - Margin & ~7);
        (_wide, _high) = ((wide + 2 * Margin + 15) & ~7, (high + 2 * Margin + 15) & ~7);
        _room = new uint[_wide * _high];
        for (int y = 0; y < _high; y += 8)
            for (int x = 0; x < _wide; x += 8)
            {
                var ground = Game.World.Tiles.ShownAt(_left + x, _top + y, TileLayer.Ground);
                var above = Game.World.Tiles.ShownAt(_left + x, _top + y, TileLayer.Top);
                for (int i = 0; i < 64; i++)
                {
                    int px = x + (i & 7), py = y + (i >> 3);
                    uint c = above?[i & 7, i >> 3] ?? 0;
                    if (c == 0) c = ground?[i & 7, i >> 3] ?? 0;
                    if (c == 0 && low != null) c = low[(_top + py & 511) * 512 + (_left + px & 511)];
                    _room[py * _wide + px] = c == 0 ? 0xFF000000 : c;
                }
            }
    }
}
