using Triforge.Api;

namespace GbaContents;

// Was die GBA-Fassung in der Schattenwelt mehr hat: Raubschleime neben der Pyramide und einen Laden im Dorf der Verstossenen.
// Die Tafeln stehen in jeder Fassung im selben Abstand zu denen, die schon bekannt sind (Werkzeug/48_regionen_laeden.py)
public sealed partial class GbaRom
{
    private const int NewShop = 0x128, DarkFirst = 64;

    /// <summary>Die Figuren eines Gebiets der Schattenwelt (Europa 2A34D0), 16-Pixel-Kacheln ab seiner Ecke.</summary>
    public List<Figure> AreaFigures(int area)
    {
        var all = new List<Figure>();
        for (int at = Pointer(_at.Figures - 0x1080 + 4 * (DarkFirst + area)); _rom[at] != 0xFF; at += 3) all.Add(new(_rom[at], _rom[at + 1], _rom[at + 2]));
        return all;
    }

    /// <summary>Raum 128, der neue Laden, wie ihn das Spiel speichert: Bau, Kopf und Figuren. Alle drei haben die Form des SNES-Spiels.</summary>
    public byte[] ShopRoom()
    {
        int objects = Pointer(_at.Maps + 0xE90 + 4 * NewShop), head = Pointer(_at.Headers + 4 * NewShop), figures = Pointer(_at.Figures + 4 * NewShop);
        var all = new byte[ShopRoomFigures + 32];
        _rom.AsSpan(objects, ShopRoomHead).CopyTo(all);
        _rom.AsSpan(head, 9).CopyTo(all.AsSpan(ShopRoomHead));             // dahinter laegen Treppen: er hat keine, dort faengt schon der naechste Kopf an
        _rom.AsSpan(figures, 32).CopyTo(all.AsSpan(ShopRoomFigures));
        return all;
    }
    public const int ShopRoomHead = 512, ShopRoomFigures = ShopRoomHead + 16;

    /// <summary>Die Karte eines grossen Gebiets (Europa 15148C): 128 x 128 Kacheln zu 8 x 8. Jeder Bildschirm liegt in vier Bloecken zu 32 x 32.</summary>
    public ushort[] AreaMap(int area)
    {
        var all = new ushort[128 * 128];
        for (int q = 0; q < 4; q++)
        {
            var map = Unpack(Pointer(_at.Entrances - 0x1204 + 4 * (area + (q & 1) + (q >> 1) * 8)));
            for (int i = 0; i < 4096; i++)
            {
                int x = (i & 31) + (i >> 10 & 1) * 32 + (q & 1) * 64, y = (i >> 5 & 31) + (i >> 11) * 32 + (q >> 1) * 64;
                all[y * 128 + x] = (ushort)(map[2 * i] | map[2 * i + 1] << 8);
            }
        }
        return all;
    }
}
