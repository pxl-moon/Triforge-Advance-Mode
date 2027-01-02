using System.Reflection;
using Microsoft.Xna.Framework;
using Triforge.Api;
using Triforge.Presentation.Ui;
using Part = GbaContents.GbaRom.SelectPart;

namespace GbaContents;

/// <summary>
/// Die Spielstand-Auswahl des GBA (Startprogramm der ROM: Ablauf 4A30C4, Liste 4A3118, Kopieren 4A312C, Loeschen 4A313C, Name 4A314C; Bilder <see cref="GbaRom.Select"/>). Hier wird nur gezeichnet und
/// der Cursor gefuehrt: Oeffnen, Kopieren, Loeschen und das Schreiben des Namens macht weiter das Spiel mit seinen eigenen Routinen (SelectFile.Module01 bis Module04), das darunter laeuft.
/// Beim Loeschen und Kopieren steht der Cursor wie auf dem GBA zuerst auf Abbruch. Die rechte Haelfte eines Felds gehoert auf dem GBA zu Four Swords und bleibt leer; die Optionen stehen in FileSelect.Options.cs, Triforges eigene
/// oeffnet SELECT (auf dem GBA geht es damit zurueck zur Wahl des Spiels, die es hier nicht gibt).
/// </summary>
internal sealed partial class FileSelect(ModContext ctx, Func<bool> byHud, TextSpeed pace, GbaColors colors, GbaSounds sounds)
{
    private enum Page { None, List, Source, Target, CopySure, Erase, EraseSure, Name }
    private const int Wide = 240, High = 160, Cancel = 3, Letters = 6, Across = 13, Keys = 5, Empty = 169;       // Empty: so leert NameFile_EraseSave die sechs Buchstaben
    private const int Normal = 6, Lit = 4, Taken = 3;                                  // Farbreihen der Platten: blau, rot, gruen

    public bool On { get => ctx.Settings.Get("FileSelect", byHud()); set => ctx.Settings.Set("FileSelect", value); }
    /// <summary>Das Lied der Auswahl; es klingt nur mit der GBA-Musik (GbaSounds.Select), im SNES-Klang ist es dieselbe Melodie.</summary>
    public bool Music { get => ctx.Settings.Get("SelectMusic", byHud()); set => ctx.Settings.Set("SelectMusic", value); }

    private GbaPack _rom;
    private byte[][] _art;
    private string _artIn;
    private ushort[] _lights;
    private readonly Dictionary<string, ModImage> _pictures = new();
    private Page _page;
    private bool _mine;
    private const int Whole = 44;                                 // so weit klappt die Tafel in Viererschritten auf: bei 40 faellt das Fenster, und die ganze Tafel samt unterer Kante steht da
    private int _opened, _clock, _calm, _shine, _below = 3;
    private readonly int[] _down = new int[3];                                         // so viele Punkte steht eine Platte noch tiefer als geschlossen
    private Buttons _before;

    public void Set(GbaPack rom) { (_rom, _art, _lights) = (rom, null, rom.SelectLights()); _pictures.Clear(); _mine = false; }

    public void Start() { Game.Events.Input.Read.Subscribe(Read, HandlerOrder.Last); Game.Ui.Hud.AddFixed(Cover); (pace.Own, colors.Own) = (Mine(Text), Mine(Light)); }

    private static int Cursor { get => Game.Memory.g_ram[200]; set => Game.Memory.g_ram[200] = (byte)value; }

    private static readonly FieldInfo s_env = Game_("ZeldaRtl")?.GetField("Env", All);
    private const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static Type Game_(string type) => AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Triforge.Game")?.GetTypes().FirstOrDefault(t => t.Name == type);
    private static byte[] Saves => s_env?.GetValue(null) is { } env ? env.GetType().GetField("sram", All)?.GetValue(env) as byte[] : null;
    private static int Saved(int slot, int at) => Saves is { } all ? all[slot * 1280 + at] : 0;

    private static Page Now()
    {
        var m = Game.Memory;
        return (m.main_module_index, m.submodule_index) switch
        {
            (1, _) => Page.List, (2, < 4) => Page.Source, (2, 4) => Page.Target, (2, _) => Page.CopySure, (3, < 4) => Page.Erase, (3, _) => Page.EraseSure, (4, _) => Page.Name, _ => Page.None
        };
    }

    /// <summary>Jedes Bild, nachdem das Spiel gerechnet hat.</summary>
    public void Frame()
    {
        var page = On && _rom != null && !Abroad.Now && Game.Ui.FileSelect.IsAnyShown && Names.Ready ? Now() : Page.None;
        if (page != Page.None && (_art == null || _artIn != GbaContentsMod.Language))
        {
            _pictures.Clear();
            (_art, _artIn) = (_rom.Select(_artIn = GbaContentsMod.Language), GbaContentsMod.Language);
        }
        _cover = _mine && page == Page.None && Game.Memory.main_module_index == 5;
        if (page != Page.None != _mine) { _mine = page != Page.None; Game.Ui.FileSelect.Replace(_mine ? Paint : null); if (!_mine) { _pictures.Clear(); _page = Page.None; } }
        if (!_mine) { Follow(); return; }
        var m = Game.Memory;
        bool ready = page switch { Page.List => true, Page.Source or Page.Erase => m.submodule_index == 3, Page.Name => m.submodule_index == 3, _ => true };
        if (page != _page && ready)
        {
            if (KlangTest.On) ctx.Log($"AUSWAHLBILD {page}, Cursor {Cursor}");
            (_page, _opened, _asked) = (page, 0, (-1, 0));
            if (page is Page.Source or Page.Erase) Cursor = Cancel;
            else if (page == Page.Target) Cursor = 2;
            else if (page is Page.CopySure or Page.EraseSure) Cursor = 1;
            else if (page == Page.Name)
            {
                Names.Begin();
                for (int row = 0; row < 2; row++) Keep(row, Math.Min(Cursor, 2), -1);          // ein neuer Spielstand faengt ohne eigene Werte an
                for (int i = 0; i < Letters; i++) if ((Saved(Math.Min(Cursor, 2), 985 + 2 * i) | Saved(Math.Min(Cursor, 2), 986 + 2 * i) << 8) != Empty) Names.Wipe(i);
            }
        }
        if (_page == Page.List && Cursor > 4) Cursor = 0;                                // Triforges sechster Punkt (Optionen) liegt hier auf SELECT
        if (_page == Page.List && Cursor is 3 or 4) _below = Cursor;
        _clock++;
        Follow();
        int open = Opened;
        if (open != _slotOpen) (_slotOpen, _opened) = (open, 0);
        _opened = Math.Min(_opened + 4, Whole);
        for (int i = 0; i < 3; i++) { int to = open >= 0 && i > open ? 32 : 0; _down[i] += Math.Clamp(to - _down[i], i == open || to == 0 ? -4 : -32, 32); }
        // das Eis glitzert: eine Welle durch sieben Farbsaetze, danach eine Pause von wechselnder Laenge (auf dem GBA 120 bis 250 Bilder)
        if (--_calm < 0) { _shine = (_shine + 1) % 12; _calm = _shine == 0 ? 112 + 8 * Random.Shared.Next(18) : 7; }
    }
    private int _slotOpen = -1;

    // ---------------------------------------------------------------- wer wo steht

    private static int Source => Game.Memory.g_ram[204] >> 1;
    private static int TargetAt(int n) => Game.Memory.g_ram[202 + n] >> 1;
    private static int Copied => Game.Memory.g_ram[202] >> 1;
    private static int Doomed => Game.Memory.subsubmodule_index;

    private int Opened => _page switch
    {
        Page.List or Page.Source or Page.Erase when Cursor < 3 => Cursor,
        Page.Target or Page.CopySure => Source,
        Page.EraseSure => Doomed,
        _ => -1
    };

    private int Colors(int slot) => _page switch
    {
        Page.Target => slot == Source ? Taken : Cursor < 2 && slot == TargetAt(Cursor) ? Lit : Normal,
        Page.CopySure => slot == Source ? Taken : slot == Copied ? Lit : Normal,
        Page.EraseSure => slot == Doomed ? Taken : Normal,
        _ => Cursor < 3 && slot == Cursor ? Lit : Normal
    };

    // ---------------------------------------------------------------- die Tasten

    private void Read(InputArgs e)
    {
        var held = e.Held;
        var (fresh, before) = (held & ~_before, _before);
        _before = held;
        if (!_mine || _page == Page.None || Now() != _page) { if (_mine) e.Held = Buttons.None; return; }
        if (_page == Page.Name) { Names.Read(e, held, fresh); return; }
        bool go = (fresh & (Buttons.A | Buttons.Start)) != 0, back = (fresh & Buttons.B) != 0, up = (fresh & Buttons.Up) != 0, down = (fresh & Buttons.Down) != 0, left = (fresh & Buttons.Left) != 0, right = (fresh & Buttons.Right) != 0;
        e.Held = Buttons.None;
        if (_page == Page.List && Choosing) { Choose(fresh); return; }
        int from = Cursor;
        switch (_page)
        {
            case Page.List:
                if (up) Cursor = from == 0 ? _below : from > 2 ? 2 : from - 1;
                else if (down) Cursor = from > 2 ? 0 : from == 2 ? _below : from + 1;
                else if (from > 2 && (left || right)) Cursor = 7 - from;
                else if (right && Game.Ui.FileSelect.FileExists(from + 1)) { Open(from); return; }
                else if ((fresh & Buttons.Select) != 0) { Game.Memory.sound_effect_1 = 0x2C; Game.Ui.OpenOptions(); }      // wie Triforges eigener Punkt OPTIONS
                break;
            case Page.Source or Page.Erase:
                if (up || down) for (int i = 0, n = from; i < 4; i++) { n = n + (down ? 1 : 3) & 3; if (n == Cancel || Game.Ui.FileSelect.FileExists(n + 1)) { Cursor = n; break; } }
                if (back) Cursor = Cancel;
                break;
            case Page.Target:
                if (up || down) Cursor = (from + (down ? 1 : 2)) % 3;
                if (back) Cursor = 2;
                break;
            default:
                if (left || right) Cursor = from ^ 1;
                if (back) Cursor = 1;
                break;
        }
        if (Cursor != from && !back) Game.Memory.sound_effect_2 = 0x20;
        // die Optionen gehoeren zum Spielstand: sie werden mitkopiert und mitgeloescht
        if (go && from == 0 && _page is Page.CopySure or Page.EraseSure)
            for (int row = 0; row < 2; row++) if (_page == Page.CopySure) Keep(row, Copied, Kept(row, Source)); else Keep(row, Doomed, -1);
        if (go || back && _page != Page.List) e.Held = Buttons.A;
    }

    // ---------------------------------------------------------------- der Name

    private NameEntry Names => _names ??= new NameEntry(ctx) { Board = At };
    private NameEntry _names;

    // ---------------------------------------------------------------- das Bild

    private float _scale;
    private Rectangle _view;
    private UiPainter _p;

    // Beim Laden des Spielstands (Modul 5) macht das SNES den Schirm sofort schwarz, in Triforge erst ein Bild spaeter. So lange stuende dort die Auswahl des Spiels mit den Kacheln der naechsten Schrift
    private bool _cover;
    private void Cover(UiPainter p) { if (_cover) p.Fill(p.GameView, Color.Black); }

    private void Paint(UiPainter p)
    {
        if (_art == null || _page == Page.None) return;
        (_p, _view) = (p, p.GameView);
        // in ganzen Stufen: Triforge zeichnet jedes Bild in ganzen Stufen, Teile nebeneinander haetten sonst Luecken. Was dadurch frei bleibt, fuellt das Eis
        _scale = Math.Min(_view.Width / (float)Wide, _view.Height / (float)High);
        if (_scale > 1) _scale = MathF.Floor(_scale);
        int wide = (int)MathF.Ceiling(_view.Width / _scale), high = (int)MathF.Ceiling(_view.Height / _scale), x = (wide - Wide) / 2, y = (high - High) / 2, foot = high - High;
        p.Clip(_view);
        Put(Ice(wide, high), 0, 0);
        if (_page == Page.Name) PaintName(x, y); else PaintFiles(x, y, foot, wide, high);
        int banner = _page switch { Page.Source => 1, Page.Target or Page.CopySure => 2, Page.Erase => 3, Page.EraseSure => 4, Page.Name => 5, _ => 0 };
        Put(Cached($"Titel{banner}", () => Map(_art[(int)Part.Banner + banner], Wide, 24)), wide - Wide, 0);
        int light = Game.Memory.INIDISP_copy & 15;
        if ((Game.Memory.INIDISP_copy & 0x80) != 0) light = 0;
        if (light < 15) p.Fill(_view, Color.Black * (1 - light / 15f));
        p.Clip(null);
    }

    private void PaintFiles(int x, int y, int foot, int wide, int high)
    {
        int open = Opened;
        for (int i = 0; i < 3; i++)
            if (i != open) { int top = Top(i); Put(Cached("Linie", Line), x + Left(i) + 68, y + top + 17); }
        if (open >= 0)
        {
            int top = 32 * open + 32;
            _p.Clip(Place(x + 20, y + top, 200, _opened < Whole ? _opened : 48));
                Put(Panel(wide, high, x + 20, y + top), x + 20, y + top);
                if (Game.Ui.FileSelect.FileExists(open + 1))
                {
                    // wie weit dieser Spielstand ist (11358): die Pyramide, wenn Ganon besiegt ist und der Palast offen steht (im Original gehoert dazu auch Four Swords), daneben, wie oft Link gestorben ist,
                    // und das Fragezeichen fuer die Raetsel des Holzfaellers. Dann ruecken die Herzen eine Reihe tiefer
                    int full = Saved(open, 876) >> 3, now = Saved(open, 877), deaths = Saved(open, 1029) | Saved(open, 1030) << 8;
                    int riddle = Riddle(open);
                    bool won = deaths != 0xFFFF, riddles = riddle > 0;
                    Put(Cached($"Herzen{full}-{now}", () => Hearts(full, now)), x + 52, y + top + (won || riddles ? 24 : 16));
                    Person(open, x, y + top);
                    if (won)
                    {
                        Put(Cached("Pyramide", () => Cells(2, 0x90A1, 0x90A2, 0x90A3, 0x90A4)), x + 76, y + top + 8);
                        int most = Math.Min(deaths, 999);
                        Put(Cached($"Tode{most}", () => Cells(3, 0x5096 + most / 100, 0x5096 + most / 10 % 10, 0x5096 + most % 10)), x + 108, y + top + 16);
                    }
                    // Im Original steht das Fragezeichen schon da, sobald die Raetsel moeglich sind, und bleibt fuer immer; die Wirbelattacke erscheint rechts bei Four Swords. Auf Wunsch des Nutzers
                    // kommt es hier mit dem ersten Raetsel, und ist das letzte geloest, tritt das Zeichen der Wirbelattacke an seine Stelle
                    if (riddles) Put(riddle >= Lumberjack.Learned ? Cached("Wirbel", () => Cells(2, 0x10A9, 0x10AA, 0x10AB, 0x10AC)) : Cached("Raetsel", () => Cells(2, 0x90A5, 0x90A6, 0x90A7, 0x90A8)), x + 92, y + top + 8);
                    // rechts vom Strich steht auf dem GBA, wie weit Four Swords ist. Der Platz bleibt hier frei
                    Put(Cached("Strich", () => Cells(1, 0x8047, 0x8067, 0x8067, 0x8087)), x + 132, y + top + 8);
                }
            _p.Clip(_view);
        }
        // unten die Knoepfe
        if (_page is Page.List) { Knob(x + 40, foot, 266, 256, Cursor == 3); Knob(x + 136, foot, 298, 288, Cursor == 4); }
        else if (_page is Page.CopySure or Page.EraseSure) { var (a, b) = _page == Page.CopySure ? (266, 256) : (298, 288); Knob(x + 40, foot, a, b, Cursor == 0); Knob(x + 136, foot, 308, 276, Cursor == 1); }
        else Knob(x + 88, foot, 308, 276, Cursor == (_page == Page.Target ? 2 : Cancel));
        // beim dritten Spielstand ragt das Schild ueber den Knopf zum Loeschen
        if (open >= 0 && _page == Page.List && _opened >= 40 && !Choosing && Game.Ui.FileSelect.FileExists(open + 1))
        {
            int top = 32 * open + 32;
            Put(Piece(360, 32, 16, 8), x + 165, y + top + 40); Put(Piece(368, 16, 16, 8), x + 197, y + top + 40);
            Put(Piece((_clock & 32) != 0 ? 196 : 192, 16, 16, 8), x + 213, y + top + 40);
        }
        // der Kasten der Optionen liegt ueber allem ausser der Platte seines Spielstands
        bool box = _stage != Stage.Shut;
        for (int i = 2; i >= 0; i--) if (!box || i != _of) One(i);
        if (box) { PaintOptions(x, y, wide); One(_of); }
        void One(int i) => Plate(i, x + Left(i), y + Top(i), Colors(i), Game.Ui.FileSelect.FileName(i + 1), Colors(i) == Lit);
    }

    // Die Raetsel stehen in der Datei, die Triforge je Spielstand fuer die Mod fuehrt; sie wird nur gelesen, wenn eine andere Tafel aufgeht oder die Seite wechselt
    private (int Slot, int Riddle) _asked = (-1, 0);
    private int Riddle(int slot)
    {
        if (_asked.Slot != slot) _asked = (slot, ctx.FileData.GetOf(slot + 1, Lumberjack.Key, 0));
        return _asked.Riddle;
    }

    private int Top(int slot) => 18 + 32 * slot + _down[slot];
    private int Left(int slot) => 14 + (_down[slot] + 15) / 16;

    private void Plate(int slot, int x, int y, int colors, string name, bool marked)
    {
        if (marked) Diamond(x - 8, y + 4);
        Put(Piece(64, 64, 32, colors), x, y); Put(Piece(96, 8, 32, colors), x + 64, y);
        Put(Piece(61 + slot, 8, 8, colors), x - 4, y + 8);
        if (!string.IsNullOrEmpty(name)) Put(Cached($"Name{colors}{name}", () => Words(name, colors)), x + 16, y + 4);
    }

    private void Diamond(int x, int y) => Put(Piece(100 + 4 * (_clock / 8 % 7), 16, 16, 10), x, y);

    private void Knob(int x, int foot, int words, int litWords, bool lit)
    {
        int y = foot + (lit ? 139 : 144);
        if (lit) Diamond(x - 9, foot + 142);
        Put(Cached($"Knopf{words}{lit}", () =>
        {
            var to = new uint[64 * 24];
            if (!lit) { Lay(to, 64, 0, 0, 141, 16, 16, 6); Lay(to, 64, 16, 0, words, 32, 16, 6); Lay(to, 64, 48, 0, words + 8, 8, 16, 6); Lay(to, 64, 56, 0, 145, 8, 16, 6); }
            else
            {
                Lay(to, 64, 0, 0, 128, 16, 16, 0); Lay(to, 64, 16, 0, 132, 16, 8, 0); Lay(to, 64, 32, 0, 132, 16, 8, 0); Lay(to, 64, 48, 0, 133, 16, 8, 0);
                Lay(to, 64, 0, 16, 135, 32, 8, 0); Lay(to, 64, 32, 16, 137, 16, 8, 0); Lay(to, 64, 56, 8, 139, 8, 16, 0); Lay(to, 64, 48, 16, 138, 8, 8, 0);
                Lay(to, 64, 16, 2, litWords, 32, 16, 0); Lay(to, 64, 48, 2, litWords + 8, 8, 16, 0);
            }
            return new ModImage(64, 24, to);
        }), x, y);
    }

    // Link, wie er auf dem GBA im Feld laeuft: vier Schritte zu vier Bildern, mit Schwert und Schild dieses Spielstands und der Farbe seiner Kleidung
    private static readonly int[] s_bare = { 49, 50, 51, 51 }, s_armed = { 49, 50, 51, 50 }, s_swordX = { 43, 43, 42, 42 }, s_swordY = { 46, 49, 52, 53 }, s_shieldY = { 56, 56, 58, 57 };
    private void Person(int slot, int x, int y)
    {
        int step = _clock / 4 % 8, n = step & 3, sword = Saved(slot, 857), shield = Saved(slot, 858), colors = 12 + Math.Min(Saved(slot, 859), 2);
        if (sword is > 4 or < 0) sword = 0;
        bool armed = sword > 0;
        y -= 32;
        Put(armed ? Piece(786 + 4 * step, 16, 16, colors) : Piece(770 + 4 * n, 16, 16, colors, step > 3), x + 30, y + 57);
        Put(Piece(768, 16, 8, colors), x + 30, y + (armed ? s_armed : s_bare)[n]);
        if (shield is > 0 and < 4) Put(Piece(822 + 4 * shield, 16, 16, 15), x + 25, y + s_shieldY[n]);
        if (armed) Put(Piece(816 + 2 * sword, 8, 16, 15), x + s_swordX[n], y + s_swordY[n]);
    }

    private void PaintName(int x, int y)
    {
        int wide = (int)MathF.Ceiling(_view.Width / _scale), high = (int)MathF.Ceiling(_view.Height / _scale);
        Put(Cached($"Namensfeld{wide}.{high}.{Phase}", () => Blend(_art[(int)Part.NameFrame], Wide, 156, wide, high, x - 4, y - 4)), x - 4, y - 4);
        int[] tiles = { 320, 330, 340, 350 }, left = { 20, 73, 126, 179 };
        for (int i = 0; i < 4; i++) { int c = Names.Row == Keys && Names.Key == i ? 5 : 6; Put(Piece(tiles[i], 32, 16, c), x + left[i], y + 128); Put(Piece(tiles[i] + 8, 8, 16, c), x + left[i] + 32, y + 128); }
        if (Names.Row < Keys) Put(Piece(48, 16, 16, 5), x + 16 + 16 * Names.Column, y + 45 + 16 * Names.Row);
        Put(Cached("Buchstaben" + Names.Small, Board), x + 16, y + 44);
        int slot = Math.Min(Cursor, 2), at = _clock & 31;
        Plate(slot, x + 14, y + 14, Lit, Names.Written, true);
        Put(Piece(at is >= 0 and < 8 ? 52 : at is >= 16 and < 24 ? 54 : 53, 8, 8, 0), x + 32 + 8 * Math.Min(Names.Written.Length, Letters), y + 10 + Math.Min(3, Math.Abs(((_clock + 24 & 31) - 16) / 4)));
    }

    /// <summary>Was in einem Feld des Buchstabenfelds steht: die Karte der ROM nennt je Feld eine Kachel der Schrift, zwei je Zeichen.</summary>
    private char At(bool small, int column, int row)
    {
        var map = _art[(int)(small ? Part.Lower : Part.Upper)];
        int i = ((6 + 2 * row) * 32 + 3 + 2 * column) * 2, c = (map[i] | map[i + 1] << 8) >> 1 & 255;
        return c switch { 0x8C => 'Œ', 0x9C => 'œ', < 0x20 => ' ', _ => (char)c };
    }
    // Das Blatt der ROM hat zwei Haelften: bis FF die japanische Schrift mit den einfachen Buchstaben, ab 100 die westliche; die Karten nennen westliche Zeichen
    private static int Code(char c) => c switch { 'Œ' => 0x18C, 'œ' => 0x19C, < (char)0x80 => c, < (char)0x100 => c + 0x100, _ => -1 };

    // Zeichen, die Triforges Spielstaende nicht kennen, stehen blasser da und lassen sich nicht waehlen
    private ModImage Board()
    {
        const int wide = 16 * Across;
        var to = new uint[wide * 16 * Keys];
        for (int row = 0; row < Keys; row++)
            for (int column = 0; column < Across; column++)
            {
                char c = At(Names.Small, column, row);
                Letter(to, wide, 16 * column + 4, 16 * row, Code(c), Shade(Part.Colors, 3, Names.Knows(c) ? 4 : 2));
            }
        return new ModImage(wide, 16 * Keys, to);
    }

    private ModImage Words(string name, int colors)
    {
        var to = new uint[8 * Letters * 16];
        for (int i = 0; i < name.Length && i < Letters; i++) Letter(to, 8 * Letters, 8 * i, 0, Code(name[i]), Shade(Part.PieceColors, colors, 4));
        return new ModImage(8 * Letters, 16, to);
    }

    private void Letter(uint[] to, int wide, int x, int y, int code, uint color)
    {
        if (code < 0) return;
        var font = _art[(int)Part.Font];
        for (int i = 0; i < 128; i++) if ((font[code * 64 + i / 2] >> (i & 1) * 4 & 15) == 4) to[(y + i / 8) * wide + x + i % 8] = color;
    }

    // ---------------------------------------------------------------- Bausteine

    private int Phase => _shine == 0 ? 0 : _shine < 7 ? _shine + 1 : 13 - _shine;
    private uint Shade(Part palette, int row, int color) { var all = _art[(int)palette]; int i = (row * 16 + color) * 2; int v = all[i] | all[i + 1] << 8; uint Up(int n) { n = Lit5(n); return (uint)(n << 3 | n >> 2); } return 0xFF000000 | Up(v >> 10) << 16 | Up(v >> 5) << 8 | Up(v); }

    private ModImage Cached(string key, Func<ModImage> build) => _pictures.TryGetValue(key = _bright + key, out var made) ? made : _pictures[key] = build();

    private ModImage Piece(int tile, int wide, int high, int colors, bool turned = false) => Cached($"{tile}.{wide}.{high}.{colors}{turned}", () =>
    {
        var to = new uint[wide * high];
        Lay(to, wide, 0, 0, tile, wide, high, colors);
        if (turned) for (int y = 0; y < high; y++) Array.Reverse(to, y * wide, wide);
        return new ModImage(wide, high, to);
    });

    private void Lay(uint[] to, int across, int left, int top, int tile, int wide, int high, int colors, bool turned = false, bool upside = false)
    {
        var all = _art[(int)Part.Pieces];
        for (int y = 0; y < high; y++)
            for (int x = 0; x < wide; x++)
            {
                int i = (tile + y / 8 * (wide / 8) + x / 8) * 64 + y % 8 * 8 + x % 8, c = all[i >> 1] >> (i & 1) * 4 & 15;
                if (c != 0) to[(top + (upside ? high - 1 - y : y)) * across + left + (turned ? wide - 1 - x : x)] = Shade(Part.PieceColors, colors, c);
            }
    }

    private uint Dot(int cell, int x, int y, Part tiles, Func<int, int, uint> color)
    {
        int px = (cell & 0x400) != 0 ? 7 - x : x, py = (cell & 0x800) != 0 ? 7 - y : y, i = (cell & 1023) * 64 + py * 8 + px;
        var all = _art[(int)tiles];
        int c = i >> 1 < all.Length ? all[i >> 1] >> (i & 1) * 4 & 15 : 0;
        return c == 0 ? 0 : color(cell >> 12, c);
    }
    private static int Cell(byte[] map, int column, int row) { int i = (row * 32 + column) * 2; return i + 1 < map.Length ? map[i] | map[i + 1] << 8 : 0; }

    private ModImage Map(byte[] map, int wide, int high)
    {
        var to = new uint[wide * high];
        for (int y = 0; y < high; y++) for (int x = 0; x < wide; x++) to[y * wide + x] = Dot(Cell(map, x / 8, y / 8), x & 7, y & 7, Part.Tiles, (row, c) => Shade(Part.Colors, row, c));
        return new ModImage(wide, high, to);
    }

    // Das Eisbild ist 256 hoch, das GBA zeigt davon die unteren 160. Auf hoeheren Bildern kommt der Rest dazu, auf breiteren steht es an den Seiten gespiegelt
    private uint IceDot(int x, int y, int wide, int high)
    {
        x -= (wide - Wide) / 2; y += 256 - high;
        if (x < 0) x = -1 - x;
        x %= 2 * Wide;
        if (x >= Wide) x = 2 * Wide - 1 - x;
        y = Math.Clamp(y, 0, 255);
        return Dot(Cell(_art[(int)Part.IceMap], x / 8, y / 8), x & 7, y & 7, Part.Ice, (row, c) => row < 12 ? Shade(Part.Colors, row, c) : Shade(Part.IceColors, (row - 12) * 8 + Phase, c));
    }
    private ModImage Ice(int wide, int high) => Cached($"Eis{wide}.{high}.{Phase}", () =>
    {
        var to = new uint[wide * high];
        for (int y = 0; y < high; y++) for (int x = 0; x < wide; x++) to[y * wide + x] = IceDot(x, y, wide, high) | 0xFF000000;
        return new ModImage(wide, high, to);
    });

    private ModImage Panel(int wide, int high, int x, int y) => Cached($"Feld{wide}.{high}.{x}.{y}.{Phase}", () => Blend(_art[(int)Part.Frame], 200, 48, wide, high, x, y));

    // der Rahmen liegt halb durchsichtig auf dem Eis: 12 Sechzehntel von ihm und 8 vom Eis (BLDALPHA 80C)
    private ModImage Blend(byte[] map, int w, int h, int wide, int high, int left, int top)
    {
        var to = new uint[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                uint over = Dot(Cell(map, x / 8, y / 8), x & 7, y & 7, Part.Tiles, (row, c) => Shade(Part.Colors, row, c));
                if (over == 0 || left + x < 0 || left + x >= wide || top + y >= high) continue;
                uint under = IceDot(left + x, top + y, wide, high);
                uint One(int shift) { uint v = Math.Min(31, ((over >> shift + 3 & 31) * 12 + (under >> shift + 3 & 31) * 8) >> 4); return (v << 3 | v >> 2) << shift; }
                to[y * w + x] = 0xFF000000 | One(16) | One(8) | One(0);
            }
        return new ModImage(w, h, to);
    }

    private ModImage Line()
    {
        var to = new uint[136 * 11];
        Lay(to, 136, 0, 3, 59, 8, 8, 6);
        for (int x = 4, w = 32; x < 126; x += w, w = 48 - w) Lay(to, 136, x, 3, 55, w, 8, 6);
        Lay(to, 136, 126, 0, 60, 8, 8, 6);
        return new ModImage(136, 11, to);
    }

    private ModImage Hearts(int full, int now)
    {
        var to = new uint[80 * 16];
        for (int i = 0; i < full && i < 20; i++)
        {
            int left = now - 8 * i, tile = left >= 8 ? 1 : left > 0 ? 0x20 : 0x21;
            for (int p = 0; p < 64; p++) { uint c = Dot(tile, p & 7, p >> 3, Part.Tiles, (row, n) => Shade(Part.Colors, row, n)); if (c != 0) to[(i / 10 * 8 + p / 8) * 80 + i % 10 * 8 + p % 8] = c; }
        }
        return new ModImage(80, 16, to);
    }

    // Zellen, wie sie in der Karte der Tafel stehen: Kachel und Farbreihe, so viele nebeneinander
    private ModImage Cells(int across, params int[] cells)
    {
        int wide = 8 * across;
        var to = new uint[64 * cells.Length];
        for (int i = 0; i < cells.Length; i++)
            for (int p = 0; p < 64; p++) { uint c = Dot(cells[i], p & 7, p >> 3, Part.Tiles, (row, n) => Shade(Part.Colors, row, n)); if (c != 0) to[(i / across * 8 + p / 8) * wide + i % across * 8 + p % 8] = c; }
        return new ModImage(wide, 64 * cells.Length / wide, to);
    }

    private Rectangle Place(int x, int y, int w, int h)
    {
        int l = (int)MathF.Round(x * _scale), t = (int)MathF.Round(y * _scale);
        return new Rectangle(_view.X + l, _view.Y + t, (int)MathF.Round((x + w) * _scale) - l, (int)MathF.Round((y + h) * _scale) - t);
    }
    private void Put(ModImage picture, int x, int y) => _p.Image(picture, 0, Place(x, y, picture.Width, picture.Height));
}
