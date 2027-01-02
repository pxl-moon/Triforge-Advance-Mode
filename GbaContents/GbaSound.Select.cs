namespace GbaContents;

internal sealed partial class GbaSound
{
    private const int SelectSong = 0x193;           // das Lied der Spielstand-Auswahl (Startprogramm, Europa: Liedliste 43F8AC)
    private const int Samples = 0xB0, Half = 0x630; // auch dieser Treiber gibt 176 Werte je Bild aus, rechts und links liegen so weit auseinander
    private int _line;                              // die Bildzeile, auf die der Treiber beim Start wartet

    // Einspruenge des zweiten Tontreibers (er gehoert zum Startprogramm, nicht zum Spiel): Einrichten, je Bild rechnen, Lied beginnen, Bildwechsel
    private static (uint Init, uint Main, uint Start, uint Turn) Second(byte[] rom) => rom[0xAF] switch
    {
        (byte)'E' => (0x134684, 0x1346FC, 0x134708, 0x134028), (byte)'J' => (0x1358E0, 0x135958, 0x135964, 0x135254), _ => (0x135944, 0x1359BC, 0x1359C8, 0x1352B8)
    };

    /// <summary>Die Musik der Spielstand-Auswahl. Sie laeuft auf dem GBA mit einem anderen Treiber als die des Spiels; auch hier rechnet er selbst.</summary>
    public static short[] RenderSelect(byte[] rom, int frames, int gain = 18, int song = SelectSong)
    {
        var me = new GbaSound(rom) { _fineness = MusicFineness };
        var at = Second(rom);
        me.Call(at.Init);
        me.Call(at.Start, (uint)song);
        uint info = me.Read32(0x03007FF0);
        var all = new List<short>();
        for (int f = 0; f < frames; f++)
        {
            me.Call(at.Turn);
            // wohin er gleich schreibt: sein Puffer fasst mehrere Bilder, der Zaehler (Byte 4) sagt, das wievielte dran ist (Byte 11: so viele sind es)
            int count = me.Read8(info + 4), all_ = me.Read8(info + 11), step = count > 1 ? all_ - (count - 1) : 0;
            me.Call(at.Main);
            uint right = info + 0x350 + (uint)(step * Samples);
            for (int i = 0; i < Samples; i++)
            {
                int b = (sbyte)me.Read8(right + (uint)i), a = (sbyte)me.Read8(right + Half + (uint)i);
                for (int k = 0; k < me._fineness; k++)
                {
                    var (l, r) = me._chip.Next(Rate * me._fineness, me._io[0x80], me._io[0x81], me._io[0x82] & 3);
                    all.Add((short)Math.Clamp((a * 4 + l) * gain, -32768, 32767)); all.Add((short)Math.Clamp((b * 4 + r) * gain, -32768, 32767));
                }
            }
        }
        return all.ToArray();
    }
}
