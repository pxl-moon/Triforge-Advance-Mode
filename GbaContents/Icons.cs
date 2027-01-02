using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die Symbole des GBA im Inventar, im Feld des gewaehlten Gegenstands und ueber den Pfeilen. Form und Lage sind die des SNES-Spiels, aber die Farben sind andere:
/// Hammer, Zauberpulver und Schaufel gelb, die Stiefel rot, der Pfeil golden mit blauen Federn. Die Tafel dazu liegt in der ROM direkt vor den vier Schwertern.
/// </summary>
internal sealed class Icons
{
    private const int Item = 14, Map = 0x1000, Rows = 32, Bar = 0xC700, BarRows = 5, BarTop = 2, Silver = 3;      // die Anzeige faengt in der dritten Reihe ihrer Karte an

    // Kacheln, die das GBA an eine andere Stelle gelegt hat: die Ziffern der Schwerter, die Handschuhe, Bombos
    private static readonly Dictionary<int, int> s_moved = new()
    {
        [0x125] = 0x140, [0x126] = 0x141, [0x148] = 0x142, [0x139] = 0x143, [0x130] = 0x6A, [0x131] = 0x6B, [0x140] = 0x7A, [0x141] = 0x7B, [0x7D] = 0x60, [0x7E] = 0x61,
    };
    // Farbgruppe des SNES-Spiels zur Farbreihe des GBA; alles andere steht dort in Reihe 0
    private static readonly Dictionary<int, int> s_rows = new() { [1] = 8, [7] = 9, [3] = 10, [2] = 11 };

    private readonly ModContext _ctx;
    private ModImage _pictures;
    private ushort[] _words;
    private readonly Dictionary<int, List<int>> _places = new();       // erste Kachel -> die Symbole, die mit ihr anfangen

    public Icons(ModContext ctx) => _ctx = ctx;

    public bool On
    {
        get => Game.Launch.Has("GBA_SYMBOLE") || _ctx.Settings.Get("GbaIcons", false);
        set => _ctx.Settings.Set("GbaIcons", value);
    }

    public void Set(GbaPack rom)
    {
        (_words, _pictures) = (rom.IconWords(), rom.Icons());
        _places.Clear();
        for (int n = 0; n < _words.Length / 4; n++)
        {
            int tile = _words[4 * n] & 0x3FF;
            if (!_places.TryGetValue(tile, out var all)) _places[tile] = all = new();
            all.Add(n);
        }
    }

    /// <summary>Das Symbol, das mit dieser Kachel anfaengt, einzeln; ohne ROM null.</summary>
    public ModImage Picture(int tile) => _pictures != null && _places.TryGetValue(tile, out var all) ? _pictures.Crop(all[0] * 16, 0, 16, 16, false) : null;

    /// <summary>menu: auch im Menue des Spiels.</summary>
    public void Frame(bool menu)
    {
        if (_pictures == null || !On || !Game.Graphics.IsHudShown) return;
        var m = Game.Memory;
        if (!BsHud.On) Look(Bar, BarRows, BarTop * 8 - 1);          // im HUD der Sendung stehen ihre eigenen Bilder
        if (m.link_item_bow < Silver && !BsHud.On)
        {
            var (x, y) = Game.Ui.Hud.NumberAt(HudPart.Arrows);
            Game.Graphics.DrawHud(_pictures, _words.Length / 4, x, y - 8 - 1);
        }
        if (menu && m.main_module_index == Item && m.submodule_index == 1 && m.overworld_map_state >= 2) Look(Map, Rows, Inventory.Up);
    }

    // sucht in einer Karte der Anzeige nach den Symbolen und legt das Bild des GBA darauf
    private void Look(int map, int rows, int top)
    {
        var m = Game.Memory;
        for (int y = 0; y + 1 < rows; y++)
            for (int x = 0; x < 31; x++)
            {
                int first = m.Word(map + (y * 32 + x) * 2);
                if (!_places.TryGetValue(Tile(first), out var some)) continue;
                var all = (first, m.Word(map + (y * 32 + x + 1) * 2), m.Word(map + (y * 32 + x + 32) * 2), m.Word(map + (y * 32 + x + 33) * 2));
                int found = -1;
                foreach (int n in some)
                {
                    if (!Same(n, 0, all.Item1) || !Same(n, 1, all.Item2) || !Same(n, 2, all.Item3) || !Same(n, 3, all.Item4)) continue;
                    bool color = _words[4 * n] >> 12 == s_rows.GetValueOrDefault(first >> 10 & 7);
                    if (found < 0 || color) found = n;
                    if (color) break;
                }
                if (found >= 0 && Moved(map, x, y) is { } moved) Game.Graphics.DrawHud(_pictures, found, (x + moved.X) * 8, top + (y + moved.Y) * 8);
            }
    }

    // Verschiebt eine andere Mod das Feld des gewaehlten Gegenstands (HudDrawings.SetPart), zieht das Bild mit um; die Karte des Spiels aendert sich dabei nicht
    private static (int X, int Y)? Moved(int map, int x, int y)
    {
        if (map != Bar) return (0, 0);
        var box = HudDrawings.PartArea(HudPart.ItemBox);
        if (x < box.X || x >= box.X + box.Width || y < box.Y || y >= box.Y + box.Height) return (0, 0);
        return s_moves?.Invoke(Game.Ui.Hud, new object[] { HudPart.ItemBox }) is System.Runtime.CompilerServices.ITuple { Length: 3 } at ? at[2] is true ? null : ((int)at[0], (int)at[1]) : (0, 0);
    }

    // die Abfrage gibt es erst seit Triforge 1.14
    private static readonly System.Reflection.MethodInfo s_moves = typeof(HudDrawings).GetMethod("PartMoved", new[] { typeof(HudPart) });

    private static int Tile(int word) => s_moved.GetValueOrDefault(word & 0x3FF, word & 0x3FF);
    private bool Same(int n, int part, int word) => (_words[4 * n + part] & 0xFFF) == (Tile(word) | word >> 4 & 0xC00);
}
