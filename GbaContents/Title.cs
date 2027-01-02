using System.Reflection;
using Triforge.Api;
using Triforge.Presentation.Ui;
using Rectangle = Microsoft.Xna.Framework.Rectangle;

namespace GbaContents;

/// <summary>
/// Das Titelbild des GBA in vier Teilen, jeder mit eigenem Schalter: die goldene Zeile "A Link to the Past", das blaue Schwert, die blinkende Startzeile und der Rest
/// (rote Schrift, Hintergrund). Die Jahreszeile kommt mit der goldenen Zeile oder dem Rest. Kacheln, Karten und Farben kommen aus der ROM des Spielers und gehen auf dem Weg des Spiels in seinen Bildspeicher
/// (vram_upload_data, wie beim Vogel), noch bevor etwas zu sehen ist. Ablauf, Blenden und Ebenen bleiben die des Spiels: das Triforce liegt weiter hinter der Schrift.
/// </summary>
internal sealed class Title(ModContext ctx)
{
    // der Ablauf des Titels im Spiel: 3 und 4 das Triforce, 5 die Schrift erscheint, 6 das Schwert faellt, 7 der Hintergrund erscheint, 8 er wartet
    // seine eigene Karte laedt es mit dem Beginn von 5, die des GBA kommt gleich danach darueber, solange noch alles schwarz ist
    private const int Built = 3, Seen = 5, Attract = 20;
    private const int Tiles = 0x2000, Logo = 0x1000, Back = 0;                                    // im Bildspeicher (Worte): Kacheln und Karten der beiden Ebenen
    private const int Row = 17, Column = 12, Wide = 16, GoldRow = 1;                              // wo die Zeile im SNES-Bild steht; ihre Farbreihe ist dort frei
    private const int Shift = 8;                                                                  // so weit rechts steht im Bild des SNES, was auf dem GBA an derselben Stelle steht
    private const int SwordColumn = 9;                                                            // zwei Kacheln breit, im Bild des GBA
    private const int Sword = 82, Blades = 10, SwordColors = 128;                                 // die zehn Stuecke des Schwerts in der Bilderliste
    private const int Glint = 80, Unused = 0xF0, Front = 0;                                   // die Zeile liegt wie im Spiel hinter den Sprites mit Vorrang 2

    private readonly Queue<(int At, byte[] Data)> _waiting = new();
    private GbaPack _rom;
    private int _stage, _blink;
    private bool _gold, _sword, _rest, _blade, _late;
    private ushort[] _colors;
    private ModImage _start;
    private string _startIn, _labelText;
    private readonly ModImage[] _labels = new ModImage[16];       // je Helligkeit
    private int _lit, _waited;

    public bool Gold { get => Forced("gold") ?? ctx.Settings.Get("TitleGold", true); set => ctx.Settings.Set("TitleGold", value); }
    public bool Blade { get => Forced("schwert") ?? ctx.Settings.Get("TitleSword", false); set => ctx.Settings.Set("TitleSword", value); }
    public bool Start { get => Forced("start") ?? ctx.Settings.Get("TitleStart", false); set => ctx.Settings.Set("TitleStart", value); }
    public bool Rest { get => Forced("rest") ?? ctx.Settings.Get("TitleRest", false); set => ctx.Settings.Set("TitleRest", value); }

    /// <summary>
    /// Das japanische Spiel hat einen anderen Ablauf (Ending.Module00_Intro_TitleCard: der Schriftzug, dann das blaue Schild, kein Schwert und kein Hintergrund). Bis die Mod das japanische Titelbild des GBA
    /// kann, bleibt dort alles, wie es ist; die Einstellungen selbst bleiben stehen.
    /// </summary>
    public static bool Kept => Test is null or "log" && Game.Edition.Language == "ja";

    /// <summary>Unten links klein der Name und die Fassung der Mod.</summary>
    public bool Label { get => Forced("name") ?? ctx.Settings.Get("TitleLabel", true); set => ctx.Settings.Set("TitleLabel", value); }

    private static readonly string Test = Game.Launch.Has("GBA_TITEL") ? Game.Launch.Get("GBA_TITEL") : null;       // Testschalter: nur diese Teile (gold,schwert,start,rest,name), "alles" oder "log"
    private static bool? Forced(string part) => Test is null or "log" ? null : Test == "alles" || Test.Split(',').Contains(part);

    /// <summary>Ein geladener Spielstand bringt seine eigenen Bilder mit.</summary>
    public void Forget() => _stage = 0;

    /// <summary>Alles fuer das Titelbild gleich mit ins Paket (<see cref="GbaPack.Save"/>): sonst oeffnet jeder Start dafuer die ganze ROM.</summary>
    public void Read(GbaPack rom) { rom.TitleColors(); rom.TitleGraphics(); rom.TitleMaps(GbaContentsMod.Language is "en" or "ja"); rom.TitleYears(); rom.MenuLetters(); rom.TitleSword(); rom.TitleStart(GbaContentsMod.Language); }

    public void Set(GbaPack rom) { (_rom, _stage) = (rom, 0); (_start, _startIn, _labelText, _lit) = (null, null, null, 0); }

    /// <summary>Jedes Bild, nachdem das Spiel gerechnet hat.</summary>
    public void Frame()
    {
        var m = Game.Memory;
        _lit = 0;
        // beim Uebergang zur Vorgeschichte blendet dasselbe Bild noch aus
        bool leaving = m.main_module_index == Attract && m.attract_state == 0 && _stage > 0;
        // Wer aus dem Spiel oder aus der Vorgeschichte zum Titel kommt, sieht ihn ohne den Schriftzug des Herstellers: dann heissen die Schritte 2 und 3 im Spiel 10 und 11 (und 9 ist wieder 3)
        int step = leaving ? 8 : m.submodule_index switch { 9 or 11 => Built, 10 => Built - 1, var n => n };
        if (Test != null) Log(m, step);
        if (Game.Launch.Has("GBA_AUSWAHL") && Game.Ui.Title.IsWaiting && ++_waited == 90) ctx.Log($"AUSWAHL {Game.Ui.Title.ToFileSelect()}");       // Testschalter: weiter zur Auswahl der Spielstaende
        if (_rom == null || !Game.Ui.Title.IsShown && !leaving || step < Built) { _stage = _blink = 0; return; }
        if (_stage == 0) { Prepare(); _late = step > Seen; }       // spaet: ein Spielstand mitten im Titel, oder die ROM wurde gerade erst gewaehlt
        Send(m, step);
        Color(m, step);
        if (step > Seen) Hilt(m);
        if (_gold || _rest) Years(m);
        if (Label) Sign(m);
        if (Start && !Kept && !leaving && Game.Ui.Title.IsWaiting) Prompt(m); else _blink = 0;
    }

    // ---------------------------------------------------------------- was in den Bildspeicher kommt

    private void Prepare()
    {
        _stage = 1;
        _waiting.Clear();
        (_gold, _sword, _rest, _blade) = (Gold && !Kept, Blade && !Kept, Rest && !Kept, false);
        if (!_gold && !_sword && !_rest) return;
        _colors = _rom.TitleColors();
        byte[] tiles = _rom.TitleGraphics();
        bool english = GbaContentsMod.Language is "en" or "ja";
        if (_gold || _rest) Letter();                                  // auch mit der goldenen Zeile allein (Wunsch des Nutzers): in beiden Faellen sind Inhalte von 2003 dabei
        if (_rest)
        {
            for (int at = 0; at < GbaRom.TitleTiles; at += 32) Put(Tiles + at * 16, Planes(tiles, at, 32));
            var maps = _rom.TitleMaps(english);
            for (int n = 0; n < maps.Length; n++) maps[n] = Own(maps[n]);
            // Das Schwert steckt im Z: der Schriftzug liegt dort, wo es haengt, ueber Sprites mit Vorrang 2 (siehe Hilt). Ohne die Bilderliste gilt das nur auf Hoehe des schraegen Strichs
            var (from, to) = Drawn() != null ? (4, 22) : (11, 17);
            for (int row = from; row < to; row++) for (int c = 0; c < 2; c++) maps[row * 32 + SwordColumn + c] |= 0x2000;
            if (!_gold) for (int n = 0; n < 2 * Wide; n++) maps[(Row + n / Wide) * 32 + Column + 1 + n % Wide] = (ushort)(0x1D60 + n);       // die weisse Zeile des Spiels bleibt
            ushort empty = (ushort)Enumerable.Range(0, GbaRom.TitleTiles).FirstOrDefault(t => tiles.AsSpan(t * 32, 32).IndexOfAnyExcept((byte)0) < 0);
            for (int row = 4; row < 22; row++)
            {
                Put(Logo + row * 32, Words(maps.AsSpan(row * 32, 32)));
                // Im Original ist der Hintergrund um 16 Punkte verschoben, die Schrift nur um 8 (12E558): er sitzt hier eine Kachel weiter links als in der Karte.
                // Seine Zeichnung reicht genau bis zum Bildrand des GBA; die Spalten daneben bleiben links wie rechts schwarz
                Put(Back + row * 32, Words(Enumerable.Range(1, 32).Select(c => c is >= 2 and < 32 ? maps[1024 + row * 32 + c] : empty).ToArray()));
            }
        }
        else if (_gold)
        {
            // nur die Zeile: ihre 32 Kacheln auf freie Plaetze, denn das Spiel nimmt einzelne der seinen auch fuer "The Legend of"
            Put(Tiles, Planes(tiles, GbaRom.TitleWest, 32));
            for (int row = 0; row < 2; row++) Put(Logo + (Row + row) * 32 + Column, Words(Enumerable.Range(0, Wide).Select(i => (ushort)(Front | GoldRow << 10 | row * Wide + i)).ToArray()));
        }
    }

    // Kachel und Farbreihe einer Zelle: die Schrift hat auf dem GBA die Reihen 8 und 9, die gibt es hier nicht. 8 wird 6, 9 die goldene
    private static ushort Own(ushort cell) => (ushort)(cell & 0x3FF | (cell & 0xC00) << 4 | ((cell >> 12) switch { 8 => 6, 9 => GoldRow, var n => n }) << 10);

    private void Put(int at, byte[] data) => _waiting.Enqueue((at, data));
    private static byte[] Words(ReadOnlySpan<ushort> cells)
    {
        var to = new byte[cells.Length * 2];
        for (int i = 0; i < cells.Length; i++) (to[2 * i], to[2 * i + 1]) = ((byte)cells[i], (byte)(cells[i] >> 8));
        return to;
    }

    // Kacheln des GBA (4 Bit je Punkt) in der Schreibweise des SNES: vier Ebenen
    private static byte[] Planes(byte[] tiles, int first, int count) => Planes(count * 8, (row, x) => tiles[(first * 8 + row) * 4 + x / 2] >> (x & 1) * 4 & 15);
    private static byte[] Planes(int rows, Func<int, int, int> color)
    {
        var to = new byte[rows * 4];
        for (int row = 0; row < rows; row++)
            for (int x = 0; x < 8; x++)
                for (int c = color(row, x), plane = 0; plane < 4; plane++)
                    if ((c >> plane & 1) != 0) to[row / 8 * 32 + row % 8 * 2 + plane / 2 * 16 + plane % 2] |= (byte)(0x80 >> x);
        return to;
    }

    // der Weg des Spiels: hoechstens ein Stueck von 1 KB je Bild
    private void Send(GameMemory m, int step)
    {
        if (_waiting.Count == 0 || m.nmi_load_bg_from_vram != 0) return;
        int to = m.vram_upload_offset >> 1, room = 0x480;
        while (_waiting.TryPeek(out var next) && next.Data.Length + 4 <= room && (next.At >= Tiles || step >= Seen))
        {
            _waiting.Dequeue();
            m.Set_vram_upload_data(to++, Turn(next.At));
            m.Set_vram_upload_data(to++, Turn(next.Data.Length - 1));
            for (int i = 0; i < next.Data.Length; i += 2) m.Set_vram_upload_data(to++, (ushort)(next.Data[i] | next.Data[i + 1] << 8));
            room -= next.Data.Length + 4;
        }
        if (room == 0x480) return;
        m.Set_vram_upload_data(to, 0xFFFF);
        m.vram_upload_offset = (ushort)(2 * to);
        m.nmi_load_bg_from_vram = 1;
        if (Test != null && _waiting.Count == 0) ctx.Log($"TITEL eingesetzt in Schritt {m.submodule_index}");
    }
    private static ushort Turn(int word) => (ushort)(word << 8 | word >> 8 & 255);

    // ---------------------------------------------------------------- die Farben

    // Das Spiel blendet auf, indem es seine Farben Stufe um Stufe zu den Zielfarben zaehlt: fuer die Reihen 2 bis 7 reicht es, die Ziele auszutauschen.
    private void Color(GameMemory m, int step)
    {
        bool changed = false;
        void Main(int at, ushort c) { if (m.Get_main_palette_buffer(at) != c) { m.Set_main_palette_buffer(at, c); changed = true; } }
        if (_rest && (step < Seen || _late))
            for (int i = 0; i < 5 * 16; i++)
            {
                ushort c = _colors[i < 64 ? i : 32 + i];       // Reihe 8 des GBA liegt hier auf 6
                m.Set_aux_palette_buffer(32 + i, c);
                if (_late) Main(32 + i, c);
            }
        if (_gold && step >= Seen)
        {
            // die goldene Zeile hat ihre eigene Reihe und geht mit der weissen des Spiels (Reihe 7) mit
            int now = 0, full = 0;
            for (int i = 7 * 16 + 1; i < 8 * 16; i++) { now = Math.Max(now, Most(m.Get_main_palette_buffer(i))); full = Math.Max(full, Most(m.Get_aux_palette_buffer(i))); }
            if (now >= full) now = 31;
            for (int i = 1; i < 16; i++)
            {
                int c = _colors[7 * 16 + i];
                Main(GoldRow * 16 + i, (ushort)(Math.Min(c & 31, now) | Math.Min(c >> 5 & 31, now) << 5 | Math.Min(c >> 10 & 31, now) << 10));
            }
        }
        if (_sword && _blade) for (int i = 1; i < 16; i++) Main(SwordColors + i, _colors[(8 + 6) * 16 + i]);
        if (changed) m.flag_update_cgram_in_nmi = 1;
    }
    private static int Most(ushort c) => Math.Max(c & 31, Math.Max(c >> 5 & 31, c >> 10 & 31));

    // ---------------------------------------------------------------- das Schwert

    // Es sind dieselben zehn Stuecke wie im Spiel: acht untereinander und zwei fuer den Griff. Nur die Kacheln wechseln, und die Fluegel des Griffs sitzen etwas hoeher.
    private void Hilt(GameMemory m)
    {
        if (!_sword && !_rest) return;
        int middle = Enumerable.Range(0, Blades).Select(n => Piece(m, Sword + n, 0)).GroupBy(x => x).OrderByDescending(g => g.Count()).First().Key;
        if (_sword && !_blade)
        {
            _blade = true;
            var shapes = _rom.TitleSword();
            int down = 0;
            for (int n = 0; n < Blades; n++)
            {
                int x = Piece(m, Sword + n, 0), shape = x == middle ? down++ : x < middle ? 8 : 9;
                if (shape > 9) continue;
                int tile = 0x4000 + ((Piece(m, Sword + n, 3) & 1) != 0 ? 0x1000 : 0) + Piece(m, Sword + n, 2) * 16;
                for (int half = 0; half < 2; half++) { int h = half; Put(tile + half * 0x100, Planes(16, (row, px) => shapes[shape * 256 + (h * 8 + row % 8) * 16 + row / 8 * 8 + px])); }
            }
            if (Test != null) ctx.Log($"TITEL Schwert: Mitte {middle}, {down} Stuecke untereinander");
        }
        int part = 0;
        for (int n = Glint; n < Sword + Blades; n++)                  // auch das Funkeln, das am Schwert entlanglaeuft
        {
            int x = Piece(m, n, 0), y = Piece(m, n, 1);
            // wie im Original (12F396): das dritte bis fuenfte Stueck der Klinge liegt hinter dem Schriftzug, die anderen davor
            if (_rest && n >= Sword && x == middle && part++ is not (>= 3 and <= 5) && Drawn() is { Length: >= 256 } list) list[2 * n + 1] |= 0x3000;
            if (y >= 0xE0) continue;
            Move(n, _rest ? x + Shift : x, y - (_sword && n >= Sword && x != middle ? GbaRom.WingUp : 0) + (_sword && _rest ? 1 : 0));
        }
    }

    private static int Piece(GameMemory m, int n, int part) => m.Byte(0x800 + 4 * n + part);

    // Die Bilderliste, aus der gerade gezeichnet wird: das Spiel hat seine eigene schon dorthin geschrieben, wenn die Mods an der Reihe sind. Der Zugriff ist nicht Teil der
    // Mod-Schnittstelle: fehlt er nach einem Update, bleiben Schwert und Jahreszeile an ihrem Platz aus dem SNES-Spiel.
    internal static ushort[] Drawn()
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        s_env ??= AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Triforge.Game")?.GetType("Triforge.ZeldaGame.ZeldaRtl")?.GetField("Env", all);
        object env = s_env?.GetValue(null), ppu = env?.GetType().GetField("ppu", all)?.GetValue(env);
        return ppu?.GetType().GetField("oam", all)?.GetValue(ppu) as ushort[];
    }
    private static FieldInfo s_env;

    private static void Move(int n, int x, int y) { if (Drawn() is { } list && list.Length >= 256) list[2 * n] = (ushort)(x & 255 | y << 8); }

    // ---------------------------------------------------------------- die Zeilen darunter

    // wie im Original (12EB3E): von 64 Bildern sind es die ersten 16 aus
    private void Prompt(GameMemory m)
    {
        if ((++_blink & 0x30) == 0) return;
        string language = GbaContentsMod.Language;
        if (_start == null || _startIn != language) (_start, _startIn) = (_rom.TitleStart(language), language);
        Show(m, _start, 128);
    }

    // Die Jahreszeile des GBA steht schon beim Triforce (Wunsch des Nutzers): das GBA selbst zeigt sie erst mit der Schrift, aber sonst stuende dort noch die des Spiels.
    // Ein Bild der Mod ginge da nicht, Triforge blendet solche mit den Farben aus. Deshalb wird sie aus Sprites gemacht wie im Original (12EB64): 14 Stuecke, 8 x 8, Farbreihe 5.
    // Ihre Kacheln kommen auf die Plaetze der alten Zeile und auf drei, die im Titel leer sind.
    private static readonly int[] YearsTiles = { 0x40, 0x41, 0x42, 0x43, 0x44, 0x50, 0x51, 0x52, 0x53, 0x54, 0x68, 0x13D, 0x13E, 0x13F };
    private const int White = 9, Shade = 11, YearsColors = 5, OnTop = 0x30, YearsGap = 8;       // die zwei Farben stehen in der Reihe des Spiels; nach dem achten Stueck ist eine Luecke
    private const int YearsLeft = 64 + Shift, YearsTop = 144 + 24 - 1, Middle = 68;       // im Bild des SNES dagegen dort, wo die alte Zeile stand: mitten im schwarzen Rand
    private void Letter()
    {
        if (Drawn() is not { Length: >= 0x110 }) return;
        var line = _rom.TitleYears();
        for (int n = 0; n < YearsTiles.Length; n++)
        {
            int left = 64 + 8 * (n < YearsGap ? n : n + 1);
            Put(0x4000 + YearsTiles[n] * 16, Planes(8, (row, x) => line.GetPixel(left + x, row) switch { 0 => 0, 0xFFFFFFFF => White, _ => Shade }));
        }
        _lettered = false;
    }
    private void Years(GameMemory m)
    {
        if (Drawn() is not { Length: >= 0x110 } list) return;
        var old = Enumerable.Range(0, 128).Where(n => Piece(m, n, 1) == YearsLine).ToArray();
        foreach (int n in old) Move(n, 0, Unused);
        if (!_lettered) { _lettered = _waiting.All(w => w.At < 0x4000) && m.nmi_load_bg_from_vram == 0; if (!_lettered) return; }       // erst wenn die Kacheln da sind
        if (old.Length == 0) return;
        var places = old.Concat(Enumerable.Range(0, 128).Reverse().Where(n => Piece(m, n, 1) == Unused)).Take(YearsTiles.Length).ToArray();
        for (int i = 0; i < places.Length; i++)
        {
            int n = places[i], tile = YearsTiles[i], eight = 0x100 + n / 8, bit = n % 8 * 2;
            Move(n, (_rest ? YearsLeft : Middle) + 8 * (i < YearsGap ? i : i + 1), _rest ? YearsTop : YearsLine);
            list[2 * n + 1] = (ushort)(tile & 255 | (OnTop | YearsColors << 1 | tile >> 8) << 8);
            list[eight] = (ushort)(list[eight] & ~(3 << bit));
        }
    }
    private bool _lettered;
    private const int YearsLine = 184;

    // Name und Fassung der Mod in der breiten Schrift des GBA-Menues und den Farben der Jahreszeile, mit der sie kommt und geht. Nur auf breiten Bildern ist Platz fuer den Macher
    private const int Corner = 6, Foot = 5, Roomy = 60;       // Abstand vom Rand in Spielpixeln
    private void Sign(GameMemory m)
    {
        if (!Enumerable.Range(0, 128).Any(n => Piece(m, n, 1) == YearsLine)) return;
        string text = $"ADVANCE MODE {typeof(Title).Assembly.GetName().Version?.ToString(3)}{(Game.Graphics.View.Current.Sides >= Roomy ? " BY PXL_MOON" : "")}";
        if (_labelText != text) { Array.Clear(_labels); _labelText = text; }
        _lit = m.INIDISP_copy & 15;
        if (_lit > 0) _labels[_lit] ??= Line(text, _lit);
    }

    // In Spielpixeln waere die Zeile zu gross und halb so gross nicht mehr zu lesen: hier zeichnet sie im Raster des Fensters, jeder Punkt der Schrift gut halb so gross wie einer des Spiels
    public void Paint(UiPainter p)
    {
        if (_lit == 0 || _labels[_lit] is not { } line) return;
        var view = p.GameView;
        float unit = view.Height / 224f;
        int dot = Math.Max(1, (int)MathF.Round(unit / 2));
        p.Image(line, 0, new Rectangle(view.X + (int)(Corner * unit), view.Bottom - (int)(Foot * unit) - line.Height * dot, line.Width * dot, line.Height * dot));
    }

    // Punkt und Unterstrich hat die Schrift nicht (nur einen Punkt auf halber Hoehe): sie sind im selben Strich dazugesetzt
    private ModImage Line(string text, int lit)
    {
        uint gray = (uint)(lit * 17 * 3 / 5), white = 0xFF000000 | gray << 16 | gray << 8 | gray, shade = 0xFF000000 | 0x7B * gray / 255;       // die zwei Farben der Jahreszeile, zurueckhaltend: drei Fuenftel so hell
        var letters = _rom.MenuLetters();
        static int Step(char c) => c switch { ' ' => 5, '.' => 4, _ => 8 };
        int wide = text.Sum(Step), left = 0;
        var to = new uint[wide * 9];
        foreach (char c in text)
        {
            int n = c is >= 'A' and <= 'Z' ? c - 'A' : c is >= '0' and <= '9' ? 26 + c - '0' : -1;
            for (int i = 0; i < 64; i++)
            {
                var (x, y) = (i & 7, i >> 3);
                if (!(n >= 0 ? letters[n * 64 + i] != 0 : c == '.' ? x is 1 or 2 && y is 5 or 6 && x < 3 : c == '_' && y == 7 && x is >= 1 and <= 6)) continue;
                to[y * wide + left + x] = white;
                if (to[(y + 1) * wide + left + x] == 0) to[(y + 1) * wide + left + x] = shade;
            }
            left += Step(c);
        }
        return new ModImage(wide, 9, to);
    }

    // auf dem GBA steht die Karte 8 Punkte weiter links und 24 weiter oben im Bild
    private static void Show(GameMemory m, ModImage line, int y)
    {
        uint light = (uint)((m.INIDISP_copy & 15) * 17);
        Game.Graphics.DrawScreen(line, 0, Shift, y + 24 - 1, new PictureStyle { InFront = true, Priority = 3, Tint = 0xFF000000 | light << 16 | light << 8 | light });
    }

    // ---------------------------------------------------------------- nur fuer Testlaeufe

    private int _last = -1, _light = -1;
    private void Log(GameMemory m, int step)
    {
        if (_light != (step << 8 | m.INIDISP_copy)) ctx.Log($"TITEL Schritt {step}, Helligkeit {m.INIDISP_copy:X2}, Schirm {Game.Ui.Title.IsShown}");
        _light = step << 8 | m.INIDISP_copy;
        if (!Game.Ui.Title.IsShown || step == _last && !(step == 8 && _blink == 40)) return;
        _last = step;
        ctx.Log($"TITEL Schritt {step}, Bildspeicher {m.nmi_load_bg_from_vram}, Farben 1: {string.Join(" ", Enumerable.Range(16, 16).Select(i => m.Get_main_palette_buffer(i).ToString("x4")))}");
        if (step >= 5) ctx.Log("TITEL Bilder " + string.Join(" ", Enumerable.Range(0, 128).Where(n => Piece(m, n, 1) < 0xE0 || n is >= Sword and < Sword + Blades)
            .Select(n => $"{n}:{Piece(m, n, 0)},{Piece(m, n, 1)},{Piece(m, n, 2):X2}/{Piece(m, n, 3):X2}")) + $" gezeichnet: {(Drawn() == null ? "kein Zugriff" : "ja")}");
    }
}
