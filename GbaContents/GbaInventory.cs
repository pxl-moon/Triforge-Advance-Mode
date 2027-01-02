using System.Reflection;
using Microsoft.Xna.Framework;
using Triforge.Api;
using Triforge.Presentation.Ui;

namespace GbaContents;

/// <summary>
/// Das Inventar des GBA (eigener Schalter): 24 feste Plaetze, Schaufel und Floete getrennt, die vier Flaschen in ihrer Spalte, gruene Klammern statt des Kreises.
/// Aufbau, Bilder und Woerter kommen aus der ROM und werden wie dort Kachel fuer Kachel zusammengesetzt; auch das Steuerkreuz geht nach ihren Regeln.
/// Darunter laeuft das Menue des Spiels weiter: es oeffnet, schliesst und merkt sich den Gegenstand. Nur zu sehen ist es nicht, solange dieses hier davorsteht.
/// Eine Seite, die eine andere Mod dazulegt, zeigt das Spiel wie immer.
/// </summary>
internal sealed class GbaInventory
{
    private const int Item = 14, Map = 0x1000, Words = 1024;
    private const ushort Clear = 0x207F;                                                    // damit leert das Spiel seine Karte: eine leere Kachel
    private const int Left = 1, Top = 9, Columns = 30, Rows = 20, Wide = Columns * 8, High = Rows * 8;       // der Ausschnitt der Karte, den der Bildschirm des GBA zeigt
    private const int Usual = 4, Bottles = 7, BottlesLast = 12, Closed = 232, ScreenHigh = 224;
    private const int OnY = 0x202, OnX = 0x656, Features = 0x64C, Save = 0xF300;
    private const Buttons Cross = Buttons.Up | Buttons.Down | Buttons.Left | Buttons.Right;

    // je Platz: das erste Bild in der Tafel der ROM (GbaRom.BoardIcons) und der Gegenstand des Spiels; 0: eine Flasche
    private static readonly (int Icon, int Item)[] s_places =
    {
        (0, 1), (5, 2), (8, 3), (10, 4), (12, 5), (39, 0),
        (15, 6), (17, 7), (19, 8), (21, 9), (23, 10), (39, 0),
        (25, 11), (27, 12), (29, 13), (33, 14), (35, 15), (39, 0),
        (37, 13), (48, 17), (50, 18), (52, 19), (54, 20), (39, 0),
    };
    private const int Flute = 14, Shovel = 18, Bomb = 3;
    private const int Gloves = 58, Boots = 61, Flippers = 63, Pearl = 65, Blade = 68, Guard = 73, Mail = 77, Compass = 80, BigKey = 82, Chart = 85, Pendants = 87, Four = 100, Hearts = 95, Field = 108;

    private readonly ModContext _ctx;
    private readonly Func<bool> _inPalace, _whole, _byHud;
    private readonly Func<int> _swords, _inBasket;
    private readonly Shovel _shovel;
    private byte[] _tiles;
    private ushort[] _words;
    private uint[] _colors;

    private readonly ushort[] _now = new ushort[Words], _shown = new ushort[Words];
    private readonly ushort[] _letters = new ushort[4 * 9], _lettersShown = new ushort[4 * 9];
    private readonly Dictionary<string, ModImage> _pictures = new();
    private ModImage _picture;
    private bool _hides, _open;
    private int _down;
    private Buttons _before;

    /// <summary>whole: das Bild ist genau der Bildschirm des GBA. byHud: ohne eigene Wahl gilt die des GBA HUD.</summary>
    public GbaInventory(ModContext ctx, Func<bool> inPalace, Func<int> swords, Func<int> basket, Func<bool> whole, Func<bool> byHud, Shovel shovel)
    {
        (_ctx, _inPalace, _swords, _inBasket, _whole, _byHud, _shovel) = (ctx, inPalace, swords, basket, whole, byHud, shovel);
        Game.Events.Input.Read.Subscribe(Read, HandlerOrder.Last);
        Game.Ui.Hud.AddFixed(Paint);
    }

    public bool On
    {
        get => Game.Launch.Has("GBA_INVENTAR") ? Game.Launch.Get("GBA_INVENTAR") != "0" : _ctx.Settings.Get("GbaInventory", _byHud());       // Testschalter
        set => _ctx.Settings.Set("GbaInventory", value);
    }

    public void Set(GbaPack rom, string language)
    {
        (_tiles, _words, _colors) = (rom.BoardTiles(language), rom.BoardWords(language), rom.BoardColors());
        _pictures.Clear();
        _brackets = null;
        _shown[0] = 0xFFFF;
    }

    /// <summary>Jedes Bild. true: das Inventar auf dem Schirm ist dieses.</summary>
    public bool Frame()
    {
        var m = Game.Memory;
        bool menu = m.main_module_index == Item && m.submodule_index == 1;
        if (!menu) { if (_open) _pictures.Clear(); _hides = _open = false; _picture = null; _marked.Clear(); return false; }
        _open = true;
        // die Schaufel neben der Floete ist ein Gegenstand der Mod; hier hat sie ihren Platz und braucht dessen Seite nicht
        if (On && _words != null && _shovel.IsOn(OnY) && s_modPage?.GetValue(null) is true) s_modPage.SetValue(null, false);
        // ohne Zugriff auf den Bildspeicher (nach einem Update von Triforge) stuenden beide Menues uebereinander: dann bleibt das des Spiels
        if (_words == null || !On || Textbox.Screen == null || OtherPage || OwnMenu) { Show(m); _picture = null; Mark(m); return false; }
        _marked.Clear();
        Hide();
        // das Spiel klappt fuer die Flaschen ein zweites Feld auf; hier haben sie ihre Plaetze
        if (m.overworld_map_state is >= Bottles and <= BottlesLast) m.overworld_map_state = Usual;
        _down = Math.Clamp(-(short)m.BG3VOFS_copy2, 0, Closed);
        Lay(m);
        if (_picture == null || !_now.AsSpan().SequenceEqual(_shown) || !_letters.AsSpan().SequenceEqual(_lettersShown))
        {
            _now.CopyTo(_shown, 0); _letters.CopyTo(_lettersShown, 0);
            string key = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(System.Runtime.InteropServices.MemoryMarshal.AsBytes(_now.Concat(_letters).ToArray().AsSpan())));
            if (_pictures.Count > 80) _pictures.Clear();
            if (!_pictures.TryGetValue(key, out _picture)) _pictures[key] = _picture = Render();
        }
        return true;
    }

    // ---------------------------------------------------------------- das Menue des Spiels darunter

    // Das Spiel malt sein Menue in jedem Bild neu und legt die Karte vor uns in den Bildspeicher. Nur dort wird sie geleert: seine eigene bleibt, wie sie ist
    private void Hide()
    {
        if (Textbox.Screen is { } screen) Array.Fill(screen, Clear, s_layer, Words);
        _hides = true;
    }

    private void Show(GameMemory m)
    {
        if (!_hides) return;
        _hides = false;
        m.nmi_subroutine_index = 1;
        m.SetByte(278, Upload);
    }

    private const byte Upload = 34;                                                         // so nennt das Spiel seine Menuekarte beim Hochladen
    private static readonly int s_layer = (AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Triforge.Game")?.GetType("Triforge.ZeldaGame.Nmi")?.GetField("kNmiVramAddrs", Any)?.GetValue(null) as byte[])?[Upload] << 8 ?? 0x6800;

    // ---------------------------------------------------------------- nur die Klammern, im Inventar des SNES-Spiels

    /// <summary>Eigener Schalter: im Inventar des SNES-Spiels die gruenen Klammern statt des Kreises.</summary>
    public bool Brackets
    {
        get => Game.Launch.Has("GBA_KLAMMERN") ? Game.Launch.Get("GBA_KLAMMERN") != "0" : _ctx.Settings.Get("GbaBrackets", false);       // Testschalter
        set => _ctx.Settings.Set("GbaBrackets", value);
    }

    private const int Corner = 0x60, Edge = 0x61, Side = 0x70;                              // die Kacheln des Kreises (Hud_DrawFlashingCircle)
    private static readonly int[] s_left = { 0x9053, 0x9853 }, s_right = { 0x9453, 0x9C53 };
    private readonly List<Point> _marked = new();
    private readonly ushort[] _under = Enumerable.Repeat(Clear, Words).ToArray();
    private ModImage _brackets;

    // Wo das Spiel einen Kreis gemalt hat, und nur so lange: Takt, Seiten und Flaschenfeld bleiben seine Sache. Aus dem Bildspeicher kommt der Kreis heraus, an seine Stelle das, was vorher dort stand
    private void Mark(GameMemory m)
    {
        _marked.Clear();
        if (!Brackets || _words == null || Textbox.Screen is not { } screen) return;
        for (int i = 0; i < Words; i++)
        {
            int word = m.Word(Map + 2 * i), tile = word & 0x3FF;
            if (tile is not (Corner or Edge or Side)) { _under[i] = (ushort)word; continue; }
            if (tile == Corner && word >> 14 == 0 && (i & 31) < 29 && i < Words - 96 && (m.Word(Map + 2 * (i + 1)) & 0x3FF) == Edge && (m.Word(Map + 2 * (i + 32)) & 0x3FF) == Side) _marked.Add(new Point(i & 31, i >> 5));
        }
        foreach (var at in _marked)
            for (int n = 0; n < 16; n++)
            {
                int i = (at.Y + n / 4) * 32 + at.X + n % 4;
                if ((m.Word(Map + 2 * i) & 0x3FF) is Corner or Edge or Side) screen[s_layer + i] = _under[i];
            }
        _shift = -(short)m.BG3VOFS_copy2;
    }
    private int _shift;

    private void PaintBrackets(UiPainter p)
    {
        if (_marked.Count == 0) return;
        if (_brackets == null)
        {
            var to = new uint[32 * 16];
            for (int row = 0; row < 2; row++) { Tile(to, 32, 0, row, s_left[row]); Tile(to, 32, 3, row, s_right[row]); }
            _brackets = new ModImage(32, 16, to);
        }
        var view = p.GameView;
        p.Clip(view);
        foreach (var at in _marked)
        {
            // die Karte ist 256 Zeilen hoch und laeuft um
            var from = p.GamePoint(at.X * 8, at.Y * 8 + 8 + _shift - 256);
            var to = p.GamePoint(at.X * 8 + 32, at.Y * 8 + 24 + _shift - 256);
            p.Image(_brackets, 0, new Rectangle((int)MathF.Round(from.X), (int)MathF.Round(from.Y), (int)MathF.Round(to.X - from.X), (int)MathF.Round(to.Y - from.Y)));
        }
        p.Clip(null);
    }

    // ---------------------------------------------------------------- was darin steht

    private void Lay(GameMemory m)
    {
        Array.Copy(_words, _now, Words);
        void Put(int x, int y, int word) { if (word != 0) _now[y * 32 + x] = (ushort)word; }
        void Icon(int n, int x, int y) { for (int i = 0; i < 4; i++) Put(x + (i & 1), y + (i >> 1), _words[GbaRom.BoardIcons + 4 * n + i]); }
        void Line(int from, int count, int x, int y) { for (int i = 0; i < count; i++) Put(x + i, y, _words[from + i]); }
        int Saved(int at) => m.Byte(Save + at);

        Line(GbaRom.BoardItem, 9, 3, 9);
        Line(GbaRom.BoardAction, 9, 3, 22);
        Line(GbaRom.BoardGear, 8, 22, 22);
        for (int n = 0; n < s_places.Length; n++) Icon(s_places[n].Icon + Worth(m, n), 3 + n % 6 * 3, 10 + n / 6 * 3);

        // Aktionen: die ersten drei haben nur die zweite Zeile ihrer Woerter, die unteren beide
        int skills = GbaRom.BoardSkillTable, able = Saved(0x79), gloves = Math.Min(Saved(0x54), 2);
        for (int i = 0; i < 6; i++)
        {
            if ((able & _words[skills + i]) == 0) continue;
            int at = (_words[skills + 6 + i] & 0x7FF) / 2, text = GbaRom.BoardSkills + _words[skills + 12 + i];
            for (int row = i < 3 ? 1 : 0; row < 2; row++) Line(text + 5 * row, 5, at % 32, at / 32 + (i < 3 ? 0 : row));
        }
        if (gloves > 0) { int at = (_words[skills + 18] & 0x7FF) / 2; Put(at % 32, at / 32, 0x8144 + gloves); }
        Icon(Boots + Math.Min(Saved(0x55), 1), 4, 26);
        Icon(Gloves + gloves, 8, 26);
        Icon(Flippers + Math.Min(Saved(0x56), 1), 12, 26);
        Icon(Pearl + Math.Min(Saved(0x57), 1), 16, 26);

        // Ausruestung
        Icon(Blade + (Saved(0x59) is <= 4 and var sword ? sword : 0), 22, 23);
        Icon(Guard + Math.Min(Saved(0x5A), 3), 25, 23);
        Icon(Mail + Math.Min(Saved(0x5B), 2), 28, 23);
        bool palace = _inPalace();
        if (palace || m.cur_palace_index_x2 == 0xFF)
        {
            Icon(Hearts + (Saved(0x6B) & 3), 23, 26);
            int basket = Math.Clamp(_inBasket(), 0, 11);
            Icon(Field + basket, 27, 26);
            // Europa AA53C: der Rahmen kommt mit dem Korb
            if (basket > 0) for (int i = 0; i < 16; i++) Put(26 + i % 4, 25 + i / 4, GbaRom.BasketFrame[i]);
        }
        else
        {
            int dungeon = m.cur_palace_index_x2 >> 1, bit = 0x8000 >> dungeon;
            if ((m.Word(Save + 0x68) & bit) != 0) Icon(Chart + 1, 22, 26);
            if ((m.Word(Save + 0x64) & bit) != 0) Icon(Compass + 1, 25, 26);
            if ((m.Word(Save + 0x66) & bit) != 0 && !Game.Ui.Hud.HideGameMenuBigKey) Icon(BigKey + (Treasure(Saved, dungeon) ? 2 : 1), 28, 26);
        }

        // Amulette, Kristalle oder die vier Schwerter
        if (palace)
        {
            for (int i = 0; i < 18; i++) Put(22 + i % 9, 16 + i / 9, _words[GbaRom.BoardFour + i]);
            for (int i = 0; i < 4; i++) Icon(Four + 2 * i + (_swords() >> i & 1), 22 + 2 * i, 19);
        }
        else if (Saved(0xC7) <= 2)
        {
            Line(GbaRom.BoardPendants, 8, 22, 16);
            for (int i = 0; i < 3; i++) Icon(Pendants + 2 * i + (Saved(0x74) >> i & 1), i == 0 ? 25 : i == 1 ? 23 : 27, i == 0 ? 17 : 19);
        }
        else
        {
            Line(GbaRom.BoardCrystals, 8, 22, 15);
            for (int i = 0; i < 7; i++)
            {
                int x = i < 2 ? 24 + 2 * i : i < 5 ? 23 + 2 * (i - 2) : 24 + 2 * (i - 5), y = i < 2 ? 16 : i < 5 ? 18 : 20, got = 2 * (Saved(0x7A) >> i & 1);
                Put(x, y, 0x147 + got); Put(x + 1, y, 0x148 + got);
            }
        }

        // der gewaehlte Gegenstand: sein Bild, sein Name und die Klammern, im Takt des Spiels
        int chosen = Place(m, Slot(m));
        if (chosen >= 0 && Worth(m, chosen) > 0)
        {
            Icon(s_places[chosen].Icon + Worth(m, chosen), 25, 10);
            int name = chosen == Shovel ? 18 : Inventory.Name(m, m.Byte(Slot(m)));
            if (name >= 0) { Line(GbaRom.BoardNames + 16 * name, 8, 22, 12); Line(GbaRom.BoardNames + 16 * name + 8, 8, 22, 13); }
            if (m.overworld_map_state == Usual && (m.timer_for_flashing_circle & 16) != 0)
            {
                int x = 3 + chosen % 6 * 3, y = 10 + chosen / 6 * 3;
                Put(x - 1, y, 0x9053); Put(x - 1, y + 1, 0x9853); Put(x + 2, y, 0x9453); Put(x + 2, y + 1, 0x9C53);
            }
        }

        // Auf dem GBA stehen links A und R. Hier heissen die Knoepfe anders: die Buchstaben, die das Spiel an diese Stelle setzt (Y, X, L oder R und A)
        var screen = Textbox.Screen;
        for (int i = 0; i < 4; i++)
        {
            int word = m.Word(Map + ((i < 2 ? 6 : 20) * 32 + i * 32 + 2) * 2);
            _letters[9 * i] = screen == null || word == Clear ? (ushort)0 : (ushort)word;
            for (int row = 0; row < 8; row++) _letters[9 * i + 1 + row] = screen == null ? (ushort)0 : screen[Textbox.Letters + (word & 0x3FF) * 8 + row];
        }
    }

    // wie viel in einem Platz steckt, 0: nichts. Schaufel und Floete teilen sich im Spielstand eine Stelle: 1 ist die Schaufel. Neben der Floete hat sie die Mod
    private int Worth(GameMemory m, int place)
    {
        var (_, item) = s_places[place];
        int worth = m.Byte(item == 0 ? Save + 0x5C + place / 6 : Save + 0x40 + item - 1);
        return place switch { Flute => worth is 2 or 3 ? worth : 0, Shovel => worth == 1 || _shovel.There ? 1 : 0, Bomb => Math.Min(worth, 1), _ => Math.Min(worth, item == 0 ? 8 : item switch { 1 => 4, 2 or 5 => 2, 20 => 3, _ => 1 }) };
    }

    // ob Link den Schatz dieses Dungeons schon hat: dann ist der Schluessel benutzt (Europa 16D6C4)
    private static bool Treasure(Func<int, int> saved, int dungeon) => dungeon switch
    {
        2 => saved(0x40) != 0, 3 => saved(0x54) != 0, 5 => saved(0x42) != 0, 6 => saved(0x4B) != 0, 7 => saved(0x50) != 0, 8 => saved(0x45) != 0,
        9 => saved(0x5B) != 0, 10 => saved(0x57) != 0, 11 => saved(0x54) != 1, 12 => saved(0x5A) == 3, 13 => saved(0x5B) == 2, _ => false
    };

    private void Tile(uint[] to, int wide, int x, int y, int word)
    {
        int colors = (word >> 12) * 16;
        for (int i = 0; i < 64; i++)
        {
            int px = (word & 0x400) != 0 ? 7 - (i & 7) : i & 7, py = (word & 0x800) != 0 ? 7 - (i >> 3) : i >> 3;
            int color = _tiles[(word & 0x1FF) * 32 + py * 4 + (px >> 1)] >> (px & 1) * 4 & 15;
            if (color != 0) to[(y * 8 + (i >> 3)) * wide + x * 8 + (i & 7)] = _colors[colors + color];
        }
    }

    /// <summary>Ein Symbol der Tafel einzeln, 16 x 16; 190: ein Kristall.</summary>
    public ModImage Symbol(int n)
    {
        if (_words == null) return null;
        var to = new uint[16 * 16];
        if (n == 190) for (int i = 0; i < 2; i++) { var half = new uint[16 * 8]; Tile(half, 16, i, 0, 0x149 + i); for (int p = 0; p < 128; p++) if (half[p] != 0) to[p + 4 * 16] = half[p]; }
        else for (int i = 0; i < 4; i++) Tile(to, 16, i & 1, i >> 1, _words[GbaRom.BoardIcons + 4 * n + i]);
        return new ModImage(16, 16, to);
    }

    private ModImage Render()
    {
        var to = new uint[Wide * High];
        for (int y = 0; y < Rows; y++)
            for (int x = 0; x < Columns; x++) Tile(to, Wide, x, y, _now[(y + Top) * 32 + x + Left]);
        for (int n = 0; n < 4; n++)
        {
            int word = _letters[9 * n], top = (n < 2 ? n + 10 : n - 2 + 23) - Top;
            if (word == 0) continue;
            for (int i = 0; i < 64; i++)
            {
                int bits = _letters[9 * n + 1 + ((word & 0x8000) != 0 ? 7 - (i >> 3) : i >> 3)], at = (word & 0x4000) != 0 ? i & 7 : 7 - (i & 7), color = bits >> at & 1 | (bits >> at + 8 & 1) << 1;
                to[(top * 8 + (i >> 3)) * Wide + (i & 7)] = color == 0 ? 0xFF000000 : Textbox.Color(Game.Memory.Get_main_palette_buffer((word >> 10 & 7) * 4 + color));
            }
        }
        return new ModImage(Wide, High, to);
    }

    // Im Bild des GBA fuellt es den Schirm wie dort, sonst liegt es in der Groesse des Spiels in der Mitte. Es faehrt mit der Anzeige herein und hinaus
    private void Paint(UiPainter p)
    {
        if (_picture is not { } picture) { PaintBrackets(p); return; }
        var view = p.GameView;
        bool whole = _whole();
        float step = view.Height / (float)ScreenHigh, unit = whole ? view.Height / (float)High : step;
        int wide = (int)MathF.Round(Wide * unit), high = (int)MathF.Round(High * unit);
        int top = view.Y + (view.Height - high) / 2 - (int)MathF.Round((Closed - _down) * step);
        if (top + high <= view.Y) return;
        p.Clip(view);
        p.Image(picture, 0, new Rectangle(view.X + (view.Width - wide) / 2, top, wide, high));
        p.Clip(null);
    }

    // ---------------------------------------------------------------- die Auswahl

    // der Knopf, den man gerade belegt: Y, oder mit gehaltenem X, L oder R deren Gegenstand (Triforges eigene Einstellung)
    private static int Slot(GameMemory m)
    {
        int held = (m.Byte(Features) & 2) == 0 ? 0 : m.joypad1L_last;
        return (held & 8) != 0 || (held & 68) == 64 ? OnX : (held & 32) != 0 ? OnX + 1 : (held & 16) != 0 ? OnX + 2 : OnY;
    }

    private int Place(GameMemory m, int slot)
    {
        if (_shovel.IsOn(slot)) return Shovel;
        int item = m.Byte(slot);
        if (item is >= 21 and <= 24) return (item - 21) * 6 + 5;
        if (item == 16) return Math.Clamp(m.link_item_bottle_index - 1, 0, 3) * 6 + 5;
        if (item == 13) return m.Byte(Save + 0x4C) == 1 ? Shovel : Flute;
        return Array.FindIndex(s_places, p => p.Item != 0 && p.Item == item);
    }

    private void Read(InputArgs e)
    {
        var held = e.Held & Cross;
        var pressed = held & ~_before;
        _before = held;
        _turned &= held;                                        // wer weitergeblaettert hat, haelt die Taste noch: fuer die Seite der anderen Mods waere sie neu gedrueckt und blaetterte gleich zurueck
        e.Held &= ~_turned;
        var m = Game.Memory;
        if (_picture == null || m.main_module_index != Item || m.submodule_index != 1 || m.overworld_map_state != Usual) return;
        e.Held &= ~Cross;                                       // das Spiel ginge nach seinen eigenen Plaetzen
        if (pressed == 0) return;
        bool more = (m.Byte(Features) & 2) != 0;
        int slot = !more ? OnY : Slot(m);                       // dieselbe Regel, nach der das Menue den Buchstaben zeigt: auf einem leeren X ist X fuer Triforge noch die Kartentaste (MapButton), belegen laesst es sich trotzdem
        int from = Place(m, slot), place = from;
        for (int i = 0; i < s_places.Length; i++)
        {
            int next = place < 0 ? 0 : Next(place, pressed);
            // hinter dem letzten Platz und vor dem ersten liegen die Gegenstaende anderer Mods
            if (slot == OnY && place >= 0 && (pressed & (Buttons.Left | Buttons.Right)) != 0 && Math.Abs(next - place) > 1 && TurnToMods(next == 0)) { _turned = held; m.sound_effect_2 = MoveSound; m.timer_for_flashing_circle = 16; return; }
            place = next;
            if (Worth(m, place) > 0) break;
        }
        if (place == from || Worth(m, place) == 0) return;
        int bottle = place % 6 == 5 ? place / 6 : -1;
        bool own = place == Shovel && _shovel.There;
        if (own) _shovel.Put(slot); else _shovel.Remove(slot);
        // die Flasche ist fuer das Spiel ein Gegenstand, und welche der vier es ist, gilt fuer alle Knoepfe. Einzeln (21 bis 24) auf einem Knopf bringen sie sein Menue zum Stehen
        if (!own) m.SetByte(slot, (byte)(bottle < 0 ? s_places[place].Item : 16));
        if (bottle >= 0) m.link_item_bottle_index = (byte)(bottle + 1);
        m.timer_for_flashing_circle = 16;
        m.sound_effect_2 = MoveSound;
    }
    private const int MoveSound = 32;

    // Europa: am Rand geht es in der naechsten Spalte oder Reihe weiter
    private Buttons _turned;

    private static int Next(int place, Buttons way) => (way & Buttons.Up) != 0 ? place == 0 ? 23 : place < 6 ? place + 17 : place - 6 : (way & Buttons.Down) != 0 ? place == 23 ? 0 : place > 17 ? place - 17 : place + 6
        : (way & Buttons.Left) != 0 ? (place + 23) % 24 : (place + 1) % 24;

    // ---------------------------------------------------------------- Seiten anderer Mods
    // Kein Teil der Mod-Schnittstelle: fehlt es nach einem Update, gibt es diese Seiten fuer uns nicht

    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
    private static readonly Type s_hud = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Triforge.Game")?.GetType("Triforge.ZeldaGame.Hud");
    private static readonly FieldInfo s_modPage = s_hud?.GetField("s_modPage", Any), s_modCursor = s_hud?.GetField("s_modCursor", Any), s_page = Game.Items.Inventory.GetType().GetField("s_page", Any);
    private static readonly PropertyInfo s_mods = s_hud?.GetProperty("ModItemHost", Any), s_byShoulders = s_hud?.GetProperty("ModItems_PagesByLR", Any), s_own = s_hud?.GetProperty("PwMenu", Any);

    /// <summary>Offen ist eine Seite mit Gegenstaenden anderer Mods oder eine Seite, die eine Mod selbst zeichnet.</summary>
    private static bool OtherPage => s_modPage?.GetValue(null) is true || s_page?.GetValue(Game.Items.Inventory) is > 0;

    /// <summary>Ein Hack mit eigenem Inventar (Parallel Worlds): das bleibt.</summary>
    private static bool OwnMenu => s_own?.GetValue(null) is true;

    private bool TurnToMods(bool forward)
    {
        if (s_modPage == null || s_modCursor == null || s_byShoulders?.GetValue(null) is true || s_mods?.GetValue(null) is not { } host) return false;
        var type = s_mods.PropertyType;
        // die Schaufel liegt auf ihrem Platz hier: ihretwegen gibt es die Seite nicht
        int[] others = Enumerable.Range(0, Game.Items.Mods.Owned.Count).Where(i => Game.Items.Mods.Owned[i] != _shovel).ToArray();
        if (others.Length == 0 || type.GetProperty("OwnedCount")?.GetValue(host) is not int count || count != Game.Items.Mods.Owned.Count || type.GetProperty("Equipped") is not { CanWrite: true } equipped) return false;
        int cursor = forward ? others[0] : others[^1];
        s_modPage.SetValue(null, true);
        s_modCursor.SetValue(null, cursor);
        equipped.SetValue(host, cursor);
        return true;
    }
}
