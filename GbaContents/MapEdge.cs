using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die klassische Weltkarte, herangezoomt (Messaging.WorldMap_PlayerControl). Im SNES-Spiel bleibt der Drehpunkt der Ebene in der Kartenmitte (M7X 256) und nur der Versatz wandert; weil jede
/// Zeile ihren eigenen Massstab hat, kippt die Karte dadurch nach links und rechts immer mehr. Das GBA (69770, B2610) setzt den Drehpunkt jeder Zeile auf die Stelle, auf die man gerade schaut
/// (950, zwischen 128 und 368): die Karte bleibt gerade. Hier wird nur das fertige Bild umgerechnet, so dass die mittlere Zeile stehen bleibt; die Zeichen auf der Karte ruecken mit.
/// </summary>
internal sealed class MapEdge(ModContext ctx)
{
    private const int Middle = 112, Center = 256, Least = 128, Most = 368;
    private static readonly Array s_zoom = Inner.Table("ZeldaRtl", "kMapMode_Zooms2");

    public bool On { get => ctx.Settings.Get("MapEdge", true); set => ctx.Settings.Set("MapEdge", value); }

    public void Frame()
    {
        var m = Game.Memory;
        if (!On || s_zoom == null || m.main_module_index != 14 || m.submodule_index is not (7 or 10) || (m.overworld_map_flags & 0x81) != 1 || m.BGMODE_copy != 7 || Ppu.Plane is not { Length: 8 } plane) return;
        float mid = Zoom(Middle);
        int off = (short)m.BG1HOFS_copy2 - 128, least = (int)((Least - Center) / mid), most = (int)((Most - Center) / mid);
        if (off < least || off > most) m.BG1HOFS_copy2 = (ushort)((off = Math.Clamp(off, least, most) & ~1) + 128);      // weiter geht es auf dem GBA nicht
        int look = Center + (int)MathF.Round(off * mid);
        Put(plane, 4, look); Put(plane, 6, look - 128);
        foreach (var p in Ppu.Pieces().ToArray())
            if ((int)MathF.Round(off * (1 - mid / Zoom(p.Y + p.Size / 2))) is var right and not 0) Ppu.Move(p, right);
    }

    private static float Zoom(int line) => Convert.ToInt32(s_zoom.GetValue(Math.Clamp(line, 0, s_zoom.Length - 1))) / 256f;
    private static void Put(Array plane, int at, int value) => plane.SetValue(Convert.ChangeType(value, plane.GetType().GetElementType()), at);
}
