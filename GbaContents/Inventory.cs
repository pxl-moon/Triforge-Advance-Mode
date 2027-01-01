using System.Reflection;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Das Inventar des Spiels mit dem, was zum GBA gehoert: Im Palast steht statt der Kristalle und Amulette das "Schwert der Vier" mit den schon geholten
/// Schwertern. Die ROM (Europa 79416) stellt das beim Betreten des Palasts ein und bei jedem anderen Eingang wieder ab. Ausserhalb eines Dungeons
/// (und im Palast, der keiner ist) sitzt das Herzteil links, rechts daneben das Feld fuer den Korb des Holzfaellers.
/// </summary>
internal sealed class Inventory
{
    private const int Item = 14, Map = 0x1000, Blank = 0x24F5;      // das Menue ist Modul 14, Schritt 1; seine Karte hat 32 Kacheln je Reihe
    private const int Box = 22, BoxTop = 12, Wide = 8, High = 7;    // das Innere des Felds mit den Kristallen
    internal const int Up = -257;                                   // das Menue liegt ein Bild ueber der Anzeige, und das SNES zeigt die oberste Zeile einer Karte nicht
    private const int NameLeft = 22, NameTop = 8;                   // dort steht der Name des gewaehlten Gegenstands, 8 x 2 Kacheln wie auf dem GBA
    private const int Pieces = 25, Row = 27, Heart = 23, Basket = 27;

    private readonly Func<bool> _inPalace, _named;
    private readonly Func<int> _swords, _inBasket;
    private ModImage _title, _pictures, _basket, _frame, _names;

    /// <summary>basket: 0 ohne Korb, 1 leer, ab 2 mit Inhalt, in der Reihenfolge der Bilder in der ROM. named: die Gegenstaende heissen wie auf dem GBA.</summary>
    public Inventory(Func<bool> inPalace, Func<int> swords, Func<int> basket, Func<bool> named) => (_inPalace, _swords, _inBasket, _named) = (inPalace, swords, basket, named);

    public void Set(GbaPack rom, string language)
    {
        (_title, _pictures, _basket, _frame) = (rom.MenuTitle(language), rom.MenuSwords(), rom.MenuBasket(), rom.MenuBasketFrame());
        // die Namen nur in einer Sprache, die in dieser ROM steht: sonst kaemen sie auf Englisch
        bool there = rom.Region switch { "Japan" => language == "ja", "USA" => language == "en", _ => language is "en" or "fr" or "de" or "es" or "it" };
        _names = there ? rom.MenuNames(language) : null;
    }

    public void Frame()
    {
        var m = Game.Memory;
        if (_title == null || m.main_module_index != Item || m.submodule_index != 1 || m.overworld_map_state < 2) return;
        bool palace = _inPalace(), free = m.cur_palace_index_x2 == 0xFF, changed = false;
        int name = _names != null && _named() ? Name(m) : -1;
        ushort At(int x, int y) => m.Word(Map + (y * 32 + x) * 2);
        void Put(int x, int y, ushort tile) { if (At(x, y) == tile) return; m.SetWord(Map + (y * 32 + x) * 2, tile); changed = true; }
        if (palace)
            for (int y = 0; y < High; y++) for (int x = 0; x < Wide; x++) Put(Box + x, BoxTop + y, Blank);
        if (free && At(Pieces, Row) != Blank)
            for (int i = 0; i < 4; i++)
            {
                var (x, y) = (i & 1, i >> 1);
                Put(Heart + x, Row + y, At(Pieces + x, Row + y));
                Put(Pieces + x, Row + y, Blank);
            }
        if (changed) { m.nmi_subroutine_index = 1; m.SetByte(278, 34); }
        // das Menue liegt auf der HUD-Ebene ein Bild ueber der Anzeige, und die Bilder fahren mit der Ebene mit
        void Draw(ModImage picture, int frame, int x, int y) => Game.Graphics.DrawHud(picture, frame, x * 8, y * 8 + Up);
        if (palace)
        {
            Draw(_title, 0, Box, BoxTop + 1);
            for (int i = 0; i < 4; i++) Draw(_pictures, i * 2 + (_swords() >> i & 1), Box + i * 2, BoxTop + 4);
        }
        // das Spiel schreibt seinen Namen in jedem Bild neu in die Karte: das Bild deckt ihn mit dem Schwarz des Felds zu
        if (name >= 0) Draw(_names, name, NameLeft, NameTop);
        if (!free) return;
        int basket = Math.Clamp(_inBasket(), 0, 11);
        Draw(_basket, basket, Basket, Row);
        if (basket > 0) Draw(_frame, 0, Basket - 1, Row - 1);           // Europa AA53C: der Rahmen kommt mit dem Korb
    }

    // Welches Bild aus GbaRom.MenuNames zum gewaehlten Gegenstand gehoert, -1: der Name des Spiels bleibt. Die Auswahl ist die des Spiels (Hud_ItemName), die Plaetze sind die des GBA.
    private static int Name(GameMemory m)
    {
        if (ModPage) return -1;
        // haelt man X, L oder R, zeigt das Menue den Gegenstand dieser Taste (Triforges eigene Einstellung)
        int held = (m.Byte(Features) & 2) == 0 ? 0 : m.joypad1L_last;
        // der Gegenstand auf X hat seit Triforge 1.13 auf Wunsch eine eigene Taste (Bit 8); X ist dann nur die Karte (Bit 4)
        return Name(m, m.Byte((held & 8) != 0 || (held & 68) == 64 ? OnX : (held & 32) != 0 ? OnX + 1 : (held & 16) != 0 ? OnX + 2 : OnY));
    }

    /// <summary>Das Bild aus GbaRom.MenuNames fuer einen Gegenstand des Spiels, -1: keins.</summary>
    internal static int Name(GameMemory m, int item)
    {
        int Filled(int bottle) => m.Byte(Bottles + bottle) is >= 1 and <= 8 and var what ? 24 + what - 1 : -1;
        return item switch
        {
            1 => m.link_item_bow is >= 2 and <= 4 and var bow ? 36 + bow - 2 : 0,
            5 => m.link_item_mushroom >= 2 ? 32 : 4,
            13 => m.link_item_flute is 2 or 3 ? 33 + m.link_item_flute - 2 : 18,       // 1 ist die Schaufel
            16 => m.link_item_bottle_index is >= 1 and <= 4 and var bottle ? Filled(bottle - 1) : 18,
            20 => m.link_item_mirror >= 2 ? 35 : 22,
            >= 21 and <= 24 => Filled(item - 21),
            > 0 and < 20 => s_places[item],
            _ => -1
        };
    }
    private const int OnY = 0x202, OnX = 0x656, Features = 0x64C, Bottles = 0xF35C;
    private static readonly int[] s_places = { -1, 0, 1, 2, 3, 4, 6, 7, 8, 9, 10, 12, 13, 14, 15, 16, -1, 19, 20, 21 };

    // die Seite mit Gegenstaenden anderer Mods: deren Namen bleiben. Kein Teil der Mod-Schnittstelle; fehlt es nach einem Update, gibt es die Seite fuer uns nicht
    private static bool ModPage => (s_modPage ??= AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Triforge.Game")?.GetType("Triforge.ZeldaGame.Hud")
        ?.GetField("s_modPage", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))?.GetValue(null) is true;
    private static FieldInfo s_modPage;
}
