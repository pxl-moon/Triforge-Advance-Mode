namespace GbaContents;

// Link graebt auf dem GBA auch nach oben und unten: drei Haltungen je Richtung (Europa B6 bis BB), aus Links eigenen Kacheln und der Schaufel.
// Werkzeug/52_graben.py setzt sie fuer alle drei Fassungen zusammen
public sealed partial class GbaRom
{
    public const int DigSide = 64, DigLeft = 24, DigTop = 28;

    /// <summary>Sechs Bilder zu 64 x 64 nebeneinander (sein Platz bei 24, 28), erst nach oben, dann nach unten. 1 bis 15: Links Farbreihe, 17 bis 31: die der Schaufel.</summary>
    public byte[] DigPictures()
    {
        const int first = 0xB6, count = 6, wide = count * DigSide;
        var picture = new byte[wide * DigSide];
        var sheet = Unpack(Pointer(_at.Sheets + 0x350));                     // Europa 2A6A94 + 17C: das Blatt, aus dem 12F864 die Schaufel holt
        int Table(int europe) => _at.Poses + europe - 0x16A94C;
        int Small(int europe) => _at.PoseTiles + europe - 0x2A613C;
        for (int n = 0; n < count; n++)
        {
            int pose = first + n, order = _rom[Table(0x16C6DE) + pose];
            int Slot(int table) => _rom[(int)(BitConverter.ToUInt32(_rom, Table(table)) & 0x1FFFFFF) + order];
            var pieces = new List<(int Slot, int X, int Y, byte[] From, int At, bool Turned, bool Upside, int Color)>();
            int tool = _rom[Table(0x16B4AE) + pose], entry = Word(Table(0x16ACFA) + 6 * tool);
            pieces.Add((Slot(0x16CACC), (sbyte)_rom[Table(0x16BABD) + pose], (sbyte)_rom[Table(0x16B8B8) + pose] - 4, sheet,
                0x4C0 + (_rom[Table(0x16CB7A) + tool] - 64) * 0x40, (entry & 0x4000) != 0, (entry & 0x8000) != 0, 16));
            int body = Word(Table(0x16AF6C) + 2 * pose), place = Table(0x16A94C) + 3 * body, flips = _rom[place + 2], slot = Slot(0x16CAD4);
            pieces.Add((slot, (sbyte)_rom[place + 1], (sbyte)_rom[place] - 4, _rom, _at.LinkTiles + Word(Small(0x2A629C) + 2 * body) - 0x8000, (flips & 0x40) != 0, (flips & 0x80) != 0, 0));
            pieces.Add((slot + 4, 0, 4, _rom, _at.LinkTiles + Word(Small(0x2A6506) + 2 * body) - 0x8000, (flips & 4) != 0, (flips & 8) != 0, 0));
            foreach (var p in pieces.OrderByDescending(p => p.Slot))         // was weiter vorn in der Liste steht, liegt vorn
                for (int y = 0; y < 16; y++)
                    for (int x = 0; x < 16; x++)
                    {
                        int c = p.From[p.At + (y >> 3) * 0x200 + (x >> 3) * 32 + (y & 7) * 4 + (x & 7) / 2] >> (x & 1) * 4 & 15;
                        if (c != 0) picture[(DigTop + p.Y + (p.Upside ? 15 - y : y)) * wide + n * DigSide + DigLeft + p.X + (p.Turned ? 15 - x : x)] = (byte)(p.Color + c);
                    }
        }
        return picture;
    }

    // Die zehn Kacheln, in denen das Spiel graebt. Die ROM hat keine andere Liste, nur legt sie Baumkronen auf eine Ebene darueber: darunter bleibt das Gras ganz
    internal static readonly int[] Soft = { 0x34, 0x35, 0x71, 0xDA, 0xE1, 0xE2, 0xF8, 0x10D, 0x10E, 0x10F };

    /// <summary>Wo auf dem GBA draussen gegraben werden kann: 128 Bildschirme zu 32 x 32 Feldern, je Feld ein Bit.</summary>
    public byte[] SoftFields()
    {
        var all = new byte[128 * 128];
        ulong Look(int tile) => BitConverter.ToUInt64(_rom, _at.Entrances + 0x4C8A + 8 * tile);          // Europa 15731A: aus welchen vier Kacheln ein Feld besteht
        var soft = Soft.Select(Look).ToHashSet();
        for (int screen = 0; screen < 128; screen++)
        {
            var map = Unpack(Pointer(_at.Entrances - 0x1204 + 4 * screen));
            if (map.Length < 8192) continue;
            ulong Tile(int x, int y) => BitConverter.ToUInt16(map, 2 * ((y >> 5) * 2048 + (x >> 5) * 1024 + (y & 31) * 32 + (x & 31)));
            for (int n = 0; n < 1024; n++)
            {
                int x = n % 32 * 2, y = n / 32 * 2;
                if (soft.Contains(Tile(x, y) | Tile(x + 1, y) << 16 | Tile(x, y + 1) << 32 | Tile(x + 1, y + 1) << 48)) all[screen * 128 + n / 8] |= (byte)(1 << n % 8);
            }
        }
        return all;
    }
}
