namespace GbaContents;

/// <summary>
/// Orte, die auf dem GBA anders gebaut sind. Ein Raum steht dort als fertige Karte (drei Ebenen), und nur was sich bewegt oder oeffnet, als Liste. Alle Listen liegen in
/// jeder Fassung gleich weit weg von den Raumkoepfen (Europa 1657EC) und den Figuren (2A4550): Dinge 163F34, Tueren 1643F4, Schiebebloecke 164BFC, Verstecke 2A1C24 (USA 2264C8, ein Zeiger naeher).
/// </summary>
public sealed partial class GbaRom
{
    /// <summary>Ein Raum: die untere Ebene Kachel fuer Kachel, wie das SNES-Spiel sie schreibt, und die Listen in der Form des SNES-Spiels.</summary>
    public sealed record PlaceRoom(ushort[] Map, byte[] Things, byte[] Doors, byte[] Secrets, byte[] Blocks, byte[] Figures, byte Tag);

    private const int Hollow = 492;                                                  // die leere Kachel der Raumkarten

    public PlaceRoom Place(int room)
    {
        int[] low = Map(room, 0), front = Map(room, 2);
        var map = new ushort[4096];
        for (int i = 0; i < map.Length; i++) map[i] = front[i] != Hollow ? (ushort)(Snes(front[i]) | 0x2000) : (ushort)Snes(low[i]);

        // Dinge: nach zwei Byte Kopf drei Ebenen zu je drei Byte das Stueck, hier kommt die Ebene davor. Jede Ebene endet mit FFFF, auch hinter der leeren Stelle fuer Tueren (FFF0)
        var things = new List<byte>();
        int at = Pointer(_at.Headers - 0x18B8 + 4 * room) + 2;
        for (int layer = 0; layer < 3; layer++, at += 2)
        {
            for (; Word(at) is not (0xFFFF or 0xFFF0); at += 3) { things.Add((byte)layer); things.AddRange(_rom.AsSpan(at, 3)); }
            while (Word(at) != 0xFFFF) at += 2;
        }

        // Tueren: Platz und Art
        var doors = new List<byte>();
        for (at = Pointer(_at.Headers - 0x13F8 + 4 * room); Word(at) != 0xFFFF; at += 2) doors.AddRange(_rom.AsSpan(at, 2));

        int secrets = Pointer(_at.Figures - (_at.Name == "USA" ? 0x2928 : 0x292C) + 4 * room), end = secrets;
        while (Word(end) != 0xFFFF) end += 3;

        // Schiebebloecke aller Raeume in einer Liste: Raum und Platz
        var blocks = new List<byte>();
        for (at = _at.Headers - 0xBF0; Word(at) != 0xFFFF; at += 4) if (Word(at) == room) blocks.AddRange(_rom.AsSpan(at + 2, 2));

        int figures = Pointer(_at.Figures + 4 * room) + 1, last = figures;
        while (_rom[last] != 0xFF) last += 3;
        return new(map, things.ToArray(), doors.ToArray(), _rom[secrets..end], blocks.ToArray(), _rom[figures..last], _rom[Pointer(_at.Headers + 4 * room) + 5]);
    }

    // Kachel, Farbtafel und Spiegelungen liegen im Wort des GBA anders als in dem des SNES
    private static int Snes(int word) => word & 0x3FF | (word >> 12 & 7) << 10 | ((word & 0x400) != 0 ? 0x4000 : 0) | ((word & 0x800) != 0 ? 0x8000 : 0);

    private const int Clear = 0x1E3;                                                 // die leere Kachel der vorderen Oberweltkarten

    /// <summary>Ein Bildschirm der Oberwelt (Europa 15148C, 160 untere und 160 vordere Karten), 64 x 64 Kacheln: 4096 Worte fuer das Bild und danach 4096 Bodenarten. Gelaufen wird auf der unteren Karte.</summary>
    public ushort[] PlaceOutside(int screen)
    {
        var all = new ushort[2 * 4096];
        byte[] low = Unpack(Pointer(_at.Entrances - 0x1204 + 4 * screen)), front = Unpack(Pointer(_at.Entrances - 0x1204 + 4 * (screen + 160)));
        for (int i = 0; i < 4096; i++)
        {
            int to = ((i >> 5 & 31) + (i >> 11) * 32) * 64 + (i & 31) + (i >> 10 & 1) * 32;
            int under = low[2 * i] | low[2 * i + 1] << 8, over = front.Length == low.Length ? front[2 * i] | front[2 * i + 1] << 8 : 0;
            int kind = _rom[_at.CommonKinds - 0x200 + (under & 0x1FF)];
            if (kind is >= 0x10 and < 0x1C && (under & 0x400) != 0) kind |= 1;       // Schraegen: gespiegelt die andere Seite
            all[to] = (ushort)((over & 0x3FF) is not (Clear or 0) ? Snes(over) | 0x2000 : Snes(under));
            all[4096 + to] = (ushort)kind;
        }
        return all;
    }
}
