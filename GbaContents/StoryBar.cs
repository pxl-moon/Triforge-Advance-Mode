using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die Vorgeschichte im Vorspann: das SNES-Spiel legt unter jedes Bild einen Schatten (ein zweites Fenster, 8 Punkte nach rechts unten versetzt). Das GBA hat ihn nicht; dort ist das erste Bild, die Berge mit
/// dem Triforce, 8 Punkte niedriger, und darunter bleibt ein schwarzer Balken (Aufnahme des Nutzers).
/// Die Bilder liegen auf der Anzeige-Ebene mit Vorrang, also vor allem, was eine Mod zeichnen kann. Der Balken entsteht deshalb in dieser Ebene selbst: ihre unterste Kachelreihe wird im fertigen Bild schwarz.
/// </summary>
internal sealed class StoryBar(ModContext ctx)
{
    private const int Story = 20, First = 2;                        // der Zaehler der Bilder steht schon auf dem naechsten
    private const int Row = 0x6205, Wide = 21, Picture = 5;         // die letzte Kachelreihe des Bildes (Attract.kAttract_LegendGraphics) und seine Farbreihe
    private const int Tiles = 0x7000, Free = 6;                     // die Kacheln der Ebene, je acht Worte; die Farbreihe, die hier niemand braucht (4 hat das Triforce, 5 das Bild, 7 die Schrift)
    private readonly Array _window = Inner.Table("ZeldaRtl", "kAttractDmaTable1");               // je Abschnitt Zeilen, linker und rechter Rand: 48h Zeilen ohne, 30h mit dem Schatten
    private (byte, byte)? _own;
    private ushort[] _row;
    private ushort _black;

    public bool On { get => ctx.Settings.Get("StoryBar", false); set => ctx.Settings.Set("StoryBar", value); }

    public void Frame()
    {
        if (_window is not byte[] { Length: > 5 } w) return;
        if (On && _own == null) { _own = (w[4], w[5]); (w[4], w[5]) = (255, 0); ctx.Log("Vorgeschichte: Balken statt Schatten"); }
        else if (!On && _own is { } own) { (w[4], w[5]) = own; _own = null; ctx.Log("Vorgeschichte: Schatten des SNES-Spiels"); }
        var m = Game.Memory;
        bool shown = On && m.main_module_index == Story && m.attract_sequence == 0 && m.attract_next_legend_gfx == First;
        if (!shown && _row == null || Ppu.Video is not { } video || Ppu.Colors is not { } colors) return;
        if (!shown)
        {
            for (int i = 0; i < Wide; i++) if (video[Row + i] == _black) video[Row + i] = _row[i];       // das naechste Bild hat die Reihe sonst schon selbst ersetzt
            _row = null; m.flag_update_cgram_in_nmi = 1;
            return;
        }
        if ((video[Row] >> 10 & 7) == Picture)
        {
            int full = Enumerable.Range(0x100, 0x100).FirstOrDefault(n => Enumerable.Range(Tiles + n * 8, 8).All(a => (video[a] | video[a] >> 8 & 0xFF) % 256 == 0xFF));       // eine Kachel ohne durchsichtigen Punkt
            if (full == 0) return;
            _row = video[Row..(Row + Wide)];
            _black = (ushort)(0x2000 | Free << 10 | full);
            Array.Fill(video, _black, Row, Wide);
            if (Game.Launch.Has("GBA_REGELN")) ctx.Log($"VORGESCHICHTE Balken da, Kachel {full:X3}; Farbreihen der Karte: " + string.Join(" ", Enumerable.Range(0x6000, 0x400).GroupBy(a => video[a] >> 10 & 7).OrderBy(g => g.Key).Select(g => $"{g.Key}:{g.Count()} ({string.Join(",", g.Select(a => (video[a] & 0x3FF).ToString("X")).Distinct().Take(3))})")));
        }
        if (_row != null) Array.Clear(colors, Free * 4 + 1, 3);
    }
}
