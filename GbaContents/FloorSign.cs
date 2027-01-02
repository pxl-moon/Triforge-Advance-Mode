using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die Etage oben rechts, in den Woertern und Buchstaben des GBA: deutsch "EG", "E1", "KG1", englisch "GF", "1F", "B1F", in der amerikanischen und der japanischen Fassung "1F", "2F", "B1F",
/// franzoesisch "RDC", "1ET", "1SS", spanisch "B.", "1.º", "S.1", italienisch "PT", "1ºP", "PS1". So setzt sie das Programm 0AB8DC der ROM zusammen (USA 0AAC58, Japan 0AB834).
/// Im Palast immer, nach den beiden Treppentueren der Halle und nach einem Sturz, wie in der Aufnahme des Originals (1:16:08 und danach); in den anderen Dungeons mit dem Schalter.
/// Solange sie dort gilt, stehen in der Anzeige des Spiels leere Kacheln (<see cref="FloorTables"/>).
/// </summary>
internal sealed class FloorSign
{
    private const int Shown = 176, Wide = 24, High = 16, Left = 192, Top = 40;       // Bilder, gemessen; Ort im Bild des SNES-Spiels
    internal const string Place = "GbaContents.Floor:C106,T39";                      // im Bild des GBA: ab Spalte 184, Zeile 28
    internal const string Letters = "KGEBF12345678gSRDCeT.sboipqr";             // so liegen sie im Paket, je 8 x 16; klein: derselbe Buchstabe aus dem Blatt einer anderen Sprache

    private readonly ModContext _ctx;
    private readonly ModHudPart _part;
    private readonly Dictionary<string, ModImage> _words = new();
    private readonly FloorTables _tables;
    private byte[] _letters;
    private string _last, _region;
    private int _time, _floor;
    private static readonly string[] s_test = Game.Launch.Get("GBA_ETAGE")?.Split(',');
    private int _tested;

    public FloorSign(ModContext ctx)
    {
        _ctx = ctx;
        _tables = new FloorTables(ctx);
        _part = Game.Ui.Hud.AddPart("GbaContents.Floor", Say.Two("Stockwerk vom GBA", "GBA floor sign"), Left, Top, Wide, High);
    }

    /// <summary>Auch in den Dungeons des SNES-Spiels.</summary>
    public bool On { get => _ctx.Settings.Get("GbaFloors", false); set => _ctx.Settings.Set("GbaFloors", value); }

    /// <summary>Triforge nimmt fuer das deutsche Spiel die Tabellen des franzoesischen ("SK" statt "1S"): richtigstellen, solange es das tut.</summary>
    public bool Right { get => _ctx.Settings.Get("GermanFloorFix", true); set => _ctx.Settings.Set("GermanFloorFix", value); }
    public bool Wrong => _tables.Wrong;

    public void Set(byte[] letters, string region) { (_letters, _region) = (letters, region); _words.Clear(); }

    /// <summary>Link ist in einem anderen Teil; null: nicht mehr im Palast.</summary>
    public void Enter(string part)
    {
        if (part != null && _last != null && (part == Palace.Hall && _last[..2] == "E9" || _last == Palace.Hall && part[..2] == "E9")) Show(part);
        else if (part == null) _time = 0;
        _last = part;
    }

    public void Show(string part) => (_floor, _time) = (Palace.Floor(part), Shown);

    /// <summary>Jedes Bild. palace: Link ist im Palast, dort zeigt sich die Etage nach ihrer eigenen Zeit.</summary>
    public void Frame(bool palace)
    {
        var m = Game.Memory;
        if (s_test != null && !palace && Game.World.IsPlaying && ++_tested % 240 == 1)       // Testschalter: der Reihe nach diese Stockwerke; A/a davor: Schild vom GBA an/aus, F/f: German Floor Fix
        {
            string next = s_test[_tested / 240 % s_test.Length];
            if (next[0] is 'A' or 'a') On = next[0] == 'A';
            if (next[0] is 'F' or 'f') Right = next[0] == 'F';
            m.dung_cur_floor = (byte)sbyte.Parse(next.TrimStart('A', 'a', 'F', 'f'));
            m.hud_floor_changed_timer = 1;
            _ctx.Log($"ETAGE {(sbyte)m.dung_cur_floor} {Word((sbyte)m.dung_cur_floor)}");
        }
        bool game = On && !palace && _letters != null && Game.World.IsIndoors && !Abroad.Now;
        _tables.Frame(Right, game);
        if (game && _tables.Empty)
        {
            // die Zeit zaehlt das Spiel, dieselben 192 Bilder wie auf dem GBA; im Menue verschwindet das Schild
            bool now = m.hud_floor_changed_timer != 0 && m.main_module_index is 7 or 14 && m.BG3VOFS_copy2 == 0 && Game.Graphics.IsHudShown;
            _part.Shown = m.hud_floor_changed_timer != 0;
            if (now && m.hud_floor_changed_timer != 0 && Word((sbyte)m.dung_cur_floor) is { } name) Draw(name);
            return;
        }
        _part.Shown = _time > 0 && _letters != null;
        if (_time == 0) return;
        _time--;
        if (_letters != null && Word(_floor) is { } word) Draw(word);
    }

    private void Draw(string word)
    {
        if (!_words.TryGetValue(word, out var picture)) picture = _words[word] = Picture(word);
        Game.Graphics.DrawHud(picture, 0, Left, Top);
    }

    // 0AB8DC: vom Erdgeschoss 0 nach oben, darunter ab -1; hoechstens acht Etagen
    private string Word(int floor)
    {
        int n = floor < 0 ? ~floor : floor;
        if (n > 7) return null;
        string low = ((char)('1' + n)).ToString(), up = n > 0 ? ((char)('0' + n)).ToString() : null, language = GbaContentsMod.Language;
        if (language.StartsWith("de")) return floor < 0 ? "KG" + low : up == null ? "EG" : "E" + up;
        if (language.StartsWith("fr")) return floor < 0 ? low + "SS" : up == null ? "RDC" : up + "eT";
        if (language.StartsWith("es")) return floor < 0 ? "s." + low : up == null ? "b." : up + ".o";
        if (language.StartsWith("it")) return floor < 0 ? "pi" + low : up == null ? "pq" : up + "rp";
        return floor < 0 ? "B" + low + "F" : _region != "Europa" ? low + "F" : up == null ? "gF" : up + "F";
    }

    private ModImage Picture(string word)
    {
        var to = new uint[Wide * High];
        for (int i = 0; i < word.Length * 128; i++)
        {
            int letter = i / 128, x = i & 7, y = i >> 3 & 15;
            to[y * Wide + letter * 8 + x] = _letters[Letters.IndexOf(word[letter]) * 128 + y * 8 + x] switch { 6 => 0xFFFFFFFF, 7 => 0xFF000000, _ => 0 };
        }
        return new ModImage(Wide, High, to);
    }
}
