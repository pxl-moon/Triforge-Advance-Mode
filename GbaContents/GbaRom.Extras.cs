namespace GbaContents;

public sealed partial class GbaRom
{
    /// <summary>Kachel 40 der Hintergrundblaetter 19 und 1A, das Zeichen im Ostpalast, im Format der SNES-Blaetter (drei Bit-Ebenen, je 24 Byte).</summary>
    public byte[] EastSigns()
    {
        var to = new byte[48];
        for (int n = 0; n < 2; n++)
        {
            var sheet = Unpack(Pointer(_at.Sheets + 4 * (0x19 + n)));
            for (int i = 0; i < 64; i++)
            {
                int c = sheet[40 * 32 + i / 2] >> (i & 1) * 4 & 7, y = i >> 3, bit = 7 - (i & 7);
                to[n * 24 + y * 2] |= (byte)((c & 1) << bit);
                to[n * 24 + y * 2 + 1] |= (byte)((c >> 1 & 1) << bit);
                to[n * 24 + 16 + y] |= (byte)((c >> 2 & 1) << bit);
            }
        }
        return to;
    }

    /// <summary>
    /// Kacheln, deren oberstes Farbbit auf dem GBA anders steht als auf dem SNES, wo es fuer ein ganzes Blatt gilt (<see cref="RockSpots.High"/>). Zuerst die Blaetter der 22h Blattsaetze der Raeume und der beiden
    /// Welten (Europa 2A6C6C) und die der 52h Zusatzsaetze (2A6FD4), dieselben wie im SNES-Spiel, dann je Kachel 17 Worte: Blatt und Kachel, dann ihre Zeilen wie im Bildspeicher des SNES (erst Ebene 1 und 2, dann 3 und 4).
    /// </summary>
    public ushort[] Shades()
    {
        const int Sets = 0x22, Indoors = 0x20;
        var places = new Dictionary<int, int>();                     // Blatt: 1 steht drinnen auf einem Platz mit dem Bit, 2 auf einem ohne; 4 und 8 dasselbe im Freien
        void Place(int sheet, int slot, bool inside) => places[sheet] = places.GetValueOrDefault(sheet) | (RockSpots.High(slot, inside) ? 1 : 2) << (inside ? 0 : 2);
        for (int i = 0; i < Sets * 8; i++) Place(_rom[_at.MainSets + i], i & 7, i < Indoors * 8);
        for (int i = 0; i < 0x52 * 4; i++)
        {
            if (_rom[_at.ExtraSets + i] is not (0 or 0xFF) and var sheet) { Place(sheet, 3 + (i & 3), true); if (i >= Indoors * 4) Place(sheet, 3 + (i & 3), false); }
        }
        var to = new List<ushort>(Enumerable.Range(0, Sets * 8).Select(i => (ushort)_rom[_at.MainSets + i]).Concat(Enumerable.Range(0, 0x52 * 4).Select(i => (ushort)_rom[_at.ExtraSets + i])));
        foreach (var (sheet, place) in places.Where(p => p.Key < 0x73).OrderBy(p => p.Key))
        {
            var data = Unpack(Pointer(_at.Sheets + 4 * sheet));
            for (int tile = 0; tile < 64 && tile * 32 + 32 <= data.Length; tile++)
            {
                var bits = new ushort[16];
                for (int i = 0; i < 64; i++)
                {
                    int c = data[tile * 32 + i / 2] >> (i & 1) * 4 & 15, y = i >> 3, bit = 7 - (i & 7);
                    bits[y] |= (ushort)((c & 1) << bit | (c >> 1 & 1) << bit + 8);
                    bits[8 + y] |= (ushort)((c >> 2 & 1) << bit | (c >> 3) << bit + 8);
                }
                bool all = true, none = true, most = true, some = false;
                for (int y = 0; y < 8; y++)
                {
                    int shape = (bits[y] | bits[y] >> 8 | bits[8 + y]) & 255, top = bits[8 + y] >> 8;
                    all &= top == shape; none &= top == 0; most &= (top & shape) == shape; some |= (top & shape) != 0;
                }
                if ((place & 1) != 0 && !all || (place & 2) != 0 && !none || (place & 4) != 0 && !most || (place & 8) != 0 && some) { to.Add((ushort)(sheet << 6 | tile)); to.AddRange(bits); }
            }
        }
        return to.ToArray();
    }
}
