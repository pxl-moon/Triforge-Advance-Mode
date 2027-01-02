using System.Reflection;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die Farben des GBA im ganzen Spiel. Die Farbtafeln der ROM sind bis auf zwei Reihen dieselben wie im SNES-Spiel (Ostpalast und eine der Oberwelt,
/// <see cref="GbaRom.RoomColors"/>, <see cref="GbaRom.AreaColors"/>). Heller ist das Bild, weil jede Farbe beim Laden durch eine Kurve geht
/// (<see cref="GbaRom.Curves"/>). Hier genauso: aufgehellt werden die Tafeln, nicht das fertige Bild, darum bleiben Blenden und Schatten wie im Spiel.
/// </summary>
internal sealed class GbaColors(ModContext ctx, Action again)
{
    internal enum Level { Snes, Gba, Strong }

    private const int Rows = 60, Hand = 12, HandOnScreen = 0xFD;
    private ushort[] _curves, _rooms, _areas, _ice;
    private Dictionary<PaletteId, uint[]> _own;             // die Farben, bevor die Mod etwas aendert
    private Level _shown;
    private bool _dark, _hands, _ground;

    /// <summary>Die Helligkeit des laufenden Spielstands, in der Auswahl eingestellt; sie geht der allgemeinen vor. Dunkel ist die Kurve, die nichts aendert, hell die dritte (2A75D6).</summary>
    public PerFile Own { private get; set; }
    private int Mine => Own?.Get() ?? -1;
    /// <summary>Die Einstellung aus dem Menue allein, fuer die Voreinstellungen: was ein Spielstand fuer sich hat, lassen sie stehen.</summary>
    public Level Base
    {
        get => (Level)Math.Clamp(ctx.Settings.Get("GbaColors", (int)Level.Snes), 0, 2);
        set { if (value == Base) return; ctx.Settings.Set("GbaColors", (int)value); if (Mine < 0) again(); }
    }
    /// <summary>
    /// Beginnt ein Spielstand mit einer anderen Helligkeit als der, mit der die Bilder geladen sind? Beim Laden ist der Schirm schwarz, da faellt es nicht auf. Im Titel und in der Auswahl bleibt alles,
    /// wie es ist: dort waere der Ruck mitten im Aufbau zu sehen.
    /// </summary>
    public bool Stale => _curves != null && _loaded != Chosen && Game.Memory.main_module_index is >= 5 and not StoryModule;
    private Level _loaded;

    /// <summary>Welche Kurve gilt; ab Werk ist auf dem GBA die mittlere eingestellt.</summary>
    public Level Chosen
    {
        get => Game.Launch.Has("GBA_FARBSTUFE") ? (Level)int.Parse(Game.Launch.Get("GBA_FARBSTUFE")) : Mine is >= 0 and var mine ? (Level)mine : Base;       // Testschalter
        set { if (value == Chosen) return; if (Mine < 0) { Base = value; return; } Own.Set((int)value); again(); }
    }

    /// <summary>Das SNES-Spiel vergisst am Eingang, aus welcher Welt Link kommt, und nimmt drinnen immer die Figurenfarben der Lichtwelt. Das GBA merkt es sich.</summary>
    public bool Dungeons { get => ctx.Settings.Get("GbaDungeonColors", false) || Test('D'); set => ctx.Settings.Set("GbaDungeonColors", value); }

    /// <summary>Das GBA schreibt die Farbe der Handschuhe an die falsche Stelle (134540: 0200 09FA statt 0BFA): Links Haende bleiben, wie sie sind.</summary>
    public bool Hands { get => ctx.Settings.Get("GbaHands", false) || Test('H'); set => ctx.Settings.Set("GbaHands", value); }

    /// <summary>Getroffene Gegner sind im ganzen Spiel kurz hellgrau (<see cref="BossLooks"/>).</summary>
    public bool Hits { get => ctx.Settings.Get("GbaHits", false) || Test('T'); set => ctx.Settings.Set("GbaHits", value); }

    /// <summary>Funken behalten im ganzen Spiel ihre Farbe.</summary>
    public bool Sparks { get => ctx.Settings.Get("GbaSparks", false) || Test('F'); set => ctx.Settings.Set("GbaSparks", value); }

    private static bool Test(char what) => Game.Launch.Has("GBA_FARBWAHL") && Game.Launch.Get("GBA_FARBWAHL").Contains(what);       // Testschalter

    /// <summary>Zuerst, vor allen Bildern der ROM: sie gehen durch dieselbe Kurve.</summary>
    public void Set(GbaPack rom)
    {
        (_curves, _rooms, _areas, _ice) = (rom.Curves(), rom.RoomColors(), rom.AreaColors(), rom.IceColors());
        _loaded = Chosen;
        GbaPack.Bright = _loaded == Level.Snes ? null : Curve(_loaded);
        Paint();
    }

    public void Frame()
    {
        if (_curves == null) return;
        ByHand();
        if (_dark != Dark() || _hands != Hands) Paint();
        Woods(_loaded != Level.Snes);
        if (Game.Launch.Has("GBA_FARBWAHL") && Game.Memory.frame_counter % 128 == 0 && Game.World.IsPlaying)       // Testschalter: was gerade gilt
            ctx.Log($"FARBEN {Chosen} dunkel {_dark} {(Game.World.IsIndoors ? "drinnen" : "draussen")} Hand {Game.Memory.main_palette_buffer[HandOnScreen]:X4} Reihe 2: {string.Join(" ", Enumerable.Range(161, 15).Select(i => $"{Game.Memory.main_palette_buffer[i]:X4}"))}");
    }

    // ---------------------------------------------------------------- was das Spiel im Vorspann von Hand schreibt, statt es aus einer Tafel zu nehmen

    private const int TitleModule = 0, StoryModule = 20, Triforce = 209, TextEdge = 29, Paper = 33;       // je sieben Farben des Triforce und der Tapete; der blaue Rand der Schrift
    private readonly Dictionary<int, ushort> _put = new();
    private bool _papered;

    private void ByHand()
    {
        var m = Game.Memory;
        var level = _loaded;
        int now = m.main_module_index;
        bool story = level != Level.Snes && now == StoryModule && Wall(m);
        if (!story) Bare(m);
        if (level != Level.Snes && now is >= Files and <= FilesEnd && _own != null) { Choice(m, Curve(level)); return; }
        if (level == Level.Snes || now is not (TitleModule or StoryModule)) { _put.Clear(); return; }
        var curve = Curve(level);
        if (now == TitleModule) for (int i = 0; i < 7; i++) Once(m, Triforce + i, c => Lift(c, curve));       // in der ROM stehen dieselben Rohfarben wie im SNES (12EB64, 5. Reihe)
        else if (m.Get_main_palette_buffer(TextEdge) is 0x3800 or 0 || _put.ContainsKey(TextEdge)) Once(m, TextEdge, c => Lift(c, curve));
        // Die Tapete liegt schon aufgehellt da. Innen mischt das GBA sie zu 15/16 (128226), aussen sind es in der Aufnahme rund 9/16
        if (story) for (int i = 0; i < 7; i++) Once(m, Paper + i, c => (ushort)((c & 31) * 15 >> 4 | ((c >> 5 & 31) * 15 >> 4) << 5 | ((c >> 10 & 31) * 15 >> 4) << 10));
    }

    // Die Auswahl der Spielstaende (auch Kopieren, Loeschen, Name) gibt es so auf dem GBA nicht. Sie leiht sich die Farben eines Dungeons, und dort hat die ROM zwei Holztoene
    // durch Blaugrau ersetzt. Deshalb hier das Holz des Spiels durch die Kurve, und als Hintergrund das Eisblau, vor dem das GBA selbst waehlen laesst
    private const int Credits = 0x19, Files = 1, FilesEnd = 4, Stone = 81, FileSet = 6;       // (zaehlt in Zweierschritten) die Farbreihe: Umriss, drei fuer den Hintergrund, drei fuers Holz
    // auf der ganzen Flaeche ist das Eisblau zu grell (Rueckmeldung des Nutzers): ein Drittel grauer und ein Siebtel dunkler
    private static ushort Calm(ushort c)
    {
        int r = c & 31, g = c >> 5 & 31, b = c >> 10 & 31, gray = (3 * r + 6 * g + b) / 10;
        int Mix(int v) => (2 * v + gray) * 6 / 21;
        return (ushort)(Mix(r) | Mix(g) << 5 | Mix(b) << 10);
    }

    private void Choice(GameMemory m, ushort[] curve)
    {
        uint[] own = _own[PaletteId.DungeonBackground];
        ushort Wood(int i) => Lift(Word(own[FileSet / 2 * 90 + 3 * 15 + i]), curve);
        // nur solange dort die Farben dieses Bildschirms liegen
        if (m.palette_main_indoors != FileSet) return;
        for (int i = 1; i < 7; i++)       // der Umriss bleibt der aus der ROM, ein neutrales Grau
        {
            ushort c = i switch { 1 => Calm(_ice[9]), 2 => Calm(_ice[11]), 3 => Calm(_ice[12]), _ => Wood(i) };
            if (m.Get_main_palette_buffer(Stone + i) == c) continue;
            m.Set_main_palette_buffer(Stone + i, c);
            m.flag_update_cgram_in_nmi = 1;
        }
    }

    // eine Farbe umrechnen, sobald das Spiel sie neu geschrieben hat
    private void Once(GameMemory m, int at, Func<ushort, ushort> to)
    {
        ushort c = m.Get_main_palette_buffer(at);
        if (_put.TryGetValue(at, out ushort done) && done == c) return;
        _put[at] = to(c);
        if (_put[at] == c) return;
        m.Set_main_palette_buffer(at, _put[at]);
        m.flag_update_cgram_in_nmi = 1;
    }

    // Aussen zieht das SNES von jeder Farbe 5 ab, das Muster ist dort fast schwarz. Halb so hell und eine Stufe dazu kommt dem GBA in jeder Farbe auf ein bis zwei Stufen nahe
    private bool Wall(GameMemory m)
    {
        if (m.CGWSEL_copy != 0x10) return false;
        if ((m.CGADSUB_copy, m.COLDATA_copy0, m.COLDATA_copy1, m.COLDATA_copy2) is (0xA3, 0x25, 0x45, 0x85)) (m.CGADSUB_copy, m.COLDATA_copy0, m.COLDATA_copy1, m.COLDATA_copy2) = (0x63, 0x22, 0x42, 0x80);
        return _papered = (m.CGADSUB_copy, m.COLDATA_copy0, m.COLDATA_copy1, m.COLDATA_copy2) is (0x63, 0x22, 0x42, 0x80);
    }

    // danach wieder die Werte des Spiels: die naechsten Szenen rechnen mit ihnen weiter
    private void Bare(GameMemory m)
    {
        if (!_papered) return;
        _papered = false;
        for (int i = 0; i < 7; i++) _put.Remove(Paper + i);
        if (m.CGADSUB_copy == 0x63) m.CGADSUB_copy = 0xA3;
        if ((m.COLDATA_copy0, m.COLDATA_copy1, m.COLDATA_copy2) is (0x22, 0x42, 0x80)) (m.COLDATA_copy0, m.COLDATA_copy1, m.COLDATA_copy2) = (0x25, 0x45, 0x85);
    }

    // ---------------------------------------------------------------- der Nebel im Verlorenen Wald und im Skelettwald

    private const int Half = 0x72, Full = 0x32, Eye = 0x40;
    private readonly (ushort Own, ushort Thin)[] _thin = new (ushort, ushort)[256];
    private int _part;

    // Das SNES mischt Wald und Nebel zu je 8/16. Das GBA nimmt im Skelettwald je 13/16, im Verlorenen Wald je 10/16 (7395C), alles ist dort heller. Mehr als die Haelfte
    // kann das Spiel nicht: hier rechnet es Wald und Nebel ganz zusammen, und die Farben beider sind vorher um diesen Teil dunkler. Steht das Master-Schwert nicht
    // mehr im Hain, liegt statt des Nebels nur der Schatten der Baeume ueber dem Verlorenen Wald: der bleibt, wie er ist.
    // Nur wo die Gebiete wie auf dem GBA getrennt sind, und im Abspann: in der offenen Welt ist am Waldrand das Nachbargebiet mit im Bild, und von dort aus rechnet
    // Triforge selbst immer mit der Haelfte. An der Grenze spraenge die Helligkeit, und ein weicher Uebergang laesst den Boden sichtbar die Farbe wechseln (beides probiert)
    private void Woods(bool on)
    {
        var m = Game.Memory;
        bool woods = on && m.player_is_indoors == 0 && (m.overworld_screen_index & 0xBF) == 0 && (m.TS_copy & 1) != 0 && m.CGADSUB_copy is Half or Full
            && ((int)m.main_module_index >= Credits || !Game.World.IsOpenWorld);
        int part = !woods ? 0 : m.overworld_screen_index == 0x40 ? 13 : (m.Get_save_ow_event_info(0x80) & Eye) == 0 ? 10 : 0;
        if (part != _part && _part != 0) Plain(m);
        if (part == 0) return;
        _part = part;
        m.CGADSUB_copy = Full;
        for (int i = 0; i < 256; i = i == 0 ? 32 : i + 1)          // die Grundfarbe und alles ausser der Anzeige
        {
            ushort aim = m.aux_palette_buffer[i], now = m.main_palette_buffer[i];
            if (aim == _thin[i].Thin) continue;                    // so kommt es auch von der Karte zurueck
            ushort thin = (ushort)((aim & 31) * part >> 4 | ((aim >> 5 & 31) * part >> 4) << 5 | ((aim >> 10 & 31) * part >> 4) << 10);
            _thin[i] = (aim, thin);
            if (thin == aim) continue;
            m.aux_palette_buffer[i] = thin;
            if (now == aim) m.main_palette_buffer[i] = thin;       // sonst blendet das Spiel gerade: es laeuft von allein dorthin
            m.flag_update_cgram_in_nmi = 1;
        }
    }

    // wieder hinaus: was das Spiel dabei nicht selbst neu geladen hat (Link), bekommt seine Farben zurueck
    private void Plain(GameMemory m)
    {
        _part = 0;
        if (m.player_is_indoors == 0 && (m.overworld_screen_index & 0xBF) == 0 && m.CGADSUB_copy == Full) m.CGADSUB_copy = Half;
        for (int i = 0; i < 256; i = i == 0 ? 32 : i + 1)
        {
            var (own, thin) = _thin[i];
            if (own == thin) continue;
            if (m.aux_palette_buffer[i] == thin) m.aux_palette_buffer[i] = own;
            if (m.main_palette_buffer[i] == thin) m.main_palette_buffer[i] = own;
        }
        m.flag_update_cgram_in_nmi = 1;
    }

    private ushort[] Curve(Level level) => _curves[((int)level * 32)..((int)level * 32 + 32)];

    private bool Dark()
    {
        var m = Game.Memory;
        if (!Dungeons || (int)m.main_module_index < 5) return false;
        if (m.main_module_index == 0x1A && Ending.DarkRoom) return true;
        return ((Game.World.IsIndoors ? m.overworld_screen_index_exit : m.overworld_screen_index) & 0x40) != 0;
    }

    private void Paint()
    {
        var level = _loaded;
        bool dark = Dark(), hands = Hands;
        if (_own == null && level == Level.Snes && !dark && !hands) return;
        Woods(false);
        var all = Game.Graphics.Palettes;
        _own ??= Enum.GetValues<PaletteId>().ToDictionary(id => id, id => all[id].All.ToArray());
        _looks ??= new[] { Look.Of("LinkColors", 15), Look.Of("LinkGear", 9) }.Where(l => l != null).ToArray();
        var curve = Curve(level);
        foreach (var (id, own) in _own)
        {
            var next = own.ToArray();
            if (level != Level.Snes && id == PaletteId.DungeonBackground) for (int i = 0; i < _rooms.Length && i < next.Length; i++) next[i] = Color(_rooms[i]);
            if (level != Level.Snes && id == PaletteId.OverworldBackgroundAux3) for (int i = 0; i < _areas.Length && i + 7 < next.Length; i++) next[i + 7] = Color(_areas[i]);
            if (dark && id == PaletteId.MainSprites) Array.Copy(next, Rows, next, 0, Rows);
            if (level != Level.Snes) for (int i = 0; i < next.Length; i++) next[i] = Color(Lift(Word(next[i]), curve));
            if (!next.SequenceEqual(all[id].All)) all[id].Set(0, next);
        }
        foreach (var look in _looks) look.Same();
        if (level != Level.Snes || _ground)          // steht im Spiel nicht in einer Tafel
        {
            all.GroundColor = level == Level.Snes ? null : c => Color(Lift(Word(c), curve));
            _ground = level != Level.Snes;
        }
        uint[] mail = all[PaletteId.ArmorAndGloves].All.ToArray();
        uint? Glove(int kind) => hands ? Rgb(mail[Hand]) : level == Level.Snes ? null : Rgb(Color(Lift(Mitts[kind], curve)));
        if (hands || _hands || level != Level.Snes || _shown != Level.Snes) Game.Graphics.Link.SetGloveColors(Glove(0), Glove(1));
        Now(level, dark, hands);
        (_shown, _dark, _hands) = (level, dark, hands);
    }

    private Look[] _looks;

    /// <summary>Triforges "Link's look": die Farben, die der Spieler Link, den Schwertern und Schilden gibt, gelten nur, solange die Farbtafel die des Spiels ist. Die GBA-Farben zaehlen hier als die des Spiels, fremdes Aussehen (eine .zspr) nicht.</summary>
    private sealed class Look
    {
        private MethodInfo _now; private ushort[] _known, _first; private bool[] _game; private int _each, _from, _used;

        public static Look Of(string type, int each)
        {
            var now = Inner.Method(type, "Now", 2);
            if (now == null || Inner.Field(type, "s_original")?.GetValue(null) is not ushort[] known || known.Length % each != 0) return null;
            var l = new Look { _now = now, _known = known, _first = known.ToArray(), _each = each, _from = each == 9 ? 9 : 0, _used = each == 9 ? 7 : each };       // Schwert und Schild: Platz 9 bis 15, der Rest der Zeile ist leer
            l._game = known.Select((c, i) => i % each < l._used && Enumerable.Range(i / each * each, l._used).All(k => l.Now(k) == known[k])).ToArray();       // eine Ruestung, ein Schwert oder Schild zaehlt nur als Ganzes: nimmt jemand die fremde Figur wieder weg, gelten die Farben des Spielers sofort
            return l;
        }

        public void Same() { for (int i = 0; i < _known.Length; i++) _known[i] = _game[i] ? Now(i) : _first[i]; }

        private ushort Now(int i)
        {
            var of = _now.GetParameters()[0].ParameterType;
            object row = of.IsEnum ? Enum.ToObject(of, i / _each) : i / _each;
            return Convert.ToUInt16(_now.Invoke(null, new[] { row, i % _each + _from }));
        }
    }

    private static readonly ushort[] s_mitts = { 0x52F6, 0x0376 };          // die beiden Handschuhe, wie sie das Spiel in seinem Code hat (GBA 2A7378)
    private static ushort[] Mitts => s_mitts;

    // Was gerade zu sehen ist, wechselt gleich mit; genau wird es mit dem naechsten Raum oder Gebiet
    private void Now(Level level, bool dark, bool hands)
    {
        var m = Game.Memory;
        if (!Game.World.IsPlaying) return;
        ushort[] before = Curve(_shown), after = Curve(level);
        if (_shown != level)
        {
            // oben laufen in der Kurve mehrere Stufen zusammen: welche es war, sagen die Farbtafeln, zuerst mit der Farbe daneben
            var pairs = new Dictionary<(ushort, ushort), ushort>();
            var single = new Dictionary<ushort, ushort>();
            foreach (ushort mitt in Mitts) single.TryAdd(Lift(mitt, before), mitt);       // die Handschuhe stehen in keiner Tafel
            foreach (uint[] all in _own.Where(p => p.Key != PaletteId.WorldMap).Select(p => p.Value))
                for (int i = 0; i < all.Length; i++)
                {
                    ushort own = Word(all[i]), lit = Lift(own, before);
                    single.TryAdd(lit, own);
                    if (i > 0) pairs.TryAdd((Lift(Word(all[i - 1]), before), lit), own);
                }
            foreach (var buffer in new[] { m.main_palette_buffer, m.aux_palette_buffer })
            {
                var now = new ushort[256];
                for (int i = 0; i < 256; i++) now[i] = buffer[i];
                for (int i = 0; i < 256; i++)
                    buffer[i] = Lift(i > 0 && pairs.TryGetValue((now[i - 1], now[i]), out ushort own) || single.TryGetValue(now[i], out own) ? own : Lower(now[i], before), after);
            }
        }
        if (dark != _dark && Game.World.IsIndoors)
            for (int i = 0; i < Rows; i++)
            {
                var own = _own[PaletteId.MainSprites];
                ushort light = Lift(Word(own[i]), after), deep = Lift(Word(own[Rows + i]), after), from = dark ? light : deep, to = dark ? deep : light;
                int at = 128 + 16 * (1 + i / 15) + 1 + i % 15;
                if (m.main_palette_buffer[at] == from) m.main_palette_buffer[at] = to;
                if (m.aux_palette_buffer[at] == from) m.aux_palette_buffer[at] = to;
            }
        if (hands != _hands && m.link_item_gloves is > 0 and < 3 && m.link_is_bunny_mirror == 0)
        {
            var now = Game.Graphics.Link.GloveColors;
            uint c = m.link_item_gloves == 1 ? now.Item1 : now.Item2;
            m.main_palette_buffer[HandOnScreen] = m.aux_palette_buffer[HandOnScreen] = (ushort)((c >> 19 & 31) | (c >> 11 & 31) << 5 | (c >> 3 & 31) << 10);
        }
        m.flag_update_cgram_in_nmi++;
    }

    // ---------------------------------------------------------------- Farben: das Spiel rechnet mit 5 Bit je Anteil (bgr), Triforge mit AABBGGRR

    private static ushort Word(uint c) => (ushort)(c >> 3 & 31 | (c >> 11 & 31) << 5 | (c >> 19 & 31) << 10);
    private static uint Color(int c) { static uint Up(int n) => (uint)((n & 31) << 3 | (n & 31) >> 2); return 0xFF000000 | Up(c >> 10) << 16 | Up(c >> 5) << 8 | Up(c); }
    private static uint Rgb(uint c) => (c & 255) << 16 | c & 0xFF00 | c >> 16 & 255;          // RRGGBB, so will es SetGloveColors
    private static ushort Lift(ushort c, ushort[] curve) => (ushort)(curve[c & 31] | curve[c >> 5 & 31] << 5 | curve[c >> 10 & 31] << 10);

    // zurueck durch die Kurve, unter mehreren Stufen zaehlt die hoechste
    private static ushort Lower(ushort c, ushort[] curve)
    {
        int One(int v) { int best = 0; for (int i = 1; v != 0 && i < 32; i++) if (Math.Abs(curve[i] - v) <= Math.Abs(curve[best] - v)) best = i; return best; }
        return (ushort)(One(c & 31) | One(c >> 5 & 31) << 5 | One(c >> 10 & 31) << 10);
    }
}
