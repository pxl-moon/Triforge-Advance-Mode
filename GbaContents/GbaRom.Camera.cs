namespace GbaContents;

public sealed partial class GbaRom
{
    // Diese Eingaenge bekommen in der ROM (79778 bis 797DE) einen groesseren Abstand als alle anderen: Haeuser und Hoehlen, auch die Feenhoehlen
    private static readonly HashSet<int> s_lower = new()
    {
        0x01, 0x0D, 0x0E, 0x0F, 0x10, 0x3C, 0x3E, 0x3F, 0x40, 0x44, 0x46, 0x49, 0x4B, 0x4C, 0x51, 0x57, 0x58, 0x5C, 0x5D, 0x5E, 0x60, 0x63, 0x64, 0x65, 0x67, 0x6B, 0x6D, 0x6F, 0x71, 0x72, 0x88,
    };

    internal const int EntrancesThere = 0x89, ExitsThere = 0x58, LandingsThere = 17;

    /// <summary>Alles fuer <see cref="GbaCamera"/> hintereinander: je Eingang eine Zahl, je Ausgang Raum, Gebiet und Zahl, je Landeplatz Gebiet und Zahl.</summary>
    public ushort[] Camera() => Enumerable.Range(0, EntrancesThere).Select(CameraAtEntrance)
        .Concat(CameraAtExits().SelectMany(e => new[] { e.Room, e.Area, e.Camera })).Concat(CameraAtLandings().SelectMany(l => new[] { l.Area, l.Camera })).Select(n => (ushort)n).ToArray();

    /// <summary>
    /// Die Grenze der Kamera ueber dem oberen Bildrand, wie 79416 sie beim Betreten setzt: Wert der Eingangstabelle plus 20, 30 oder 40 (hex), je nach Eingang.
    /// Link steht danach 11 Zeilen hoeher als diese Grenze.
    /// </summary>
    private int CameraAtEntrance(int entrance)
    {
        int row = _at.Entrances + 0x2C * entrance, top = Word(row + 0x14);
        return Word(row + 0x1A) + (top == 0x2000 ? -0x10 : entrance == 0x59 ? 0x40 : s_lower.Contains(entrance) ? 0x30 : 0x20) - (top & 0x1FF);
    }

    /// <summary>Dasselbe draussen, aus der Tabelle der Ausgaenge (770C8): Raum, Gebiet, Grenze.</summary>
    private (int Room, int Area, int Camera)[] CameraAtExits() => Enumerable.Range(0, ExitsThere).Select(n => _at.Entrances + 0x14F2F0 - 0x152690 + 0x34 * n)
        .Select(row => (Word(row), (int)_rom[row + 2], Word(row + 0x1C) - Word(row + 0x16))).ToArray();

    /// <summary>Und aus der Tabelle der Landeplaetze (790D4): acht Plaetze der Floete, der neunte, acht Strudel.</summary>
    private (int Area, int Camera)[] CameraAtLandings() => Enumerable.Range(0, LandingsThere).Select(n => _at.Entrances + 0x1522E4 - 0x152690 + 20 * n)
        .Select(row => (Word(row), Word(row + 10) - Word(row + 4))).ToArray();
}
