namespace GbaContents;

/// <summary>
/// Das oberste Farbbit der Kacheln. Auf dem SNES haben ganze Kachelblaetter dasselbe (LoadGfx.LoadBackgroundGraphics: drinnen die Plaetze 0 bis 3 an, im Freien 0, 3, 4 und 5), auf dem GBA jede Kachel ihr
/// eigenes. Bei einigen zeigt es auf andere Farben: drinnen die Schraegen der Hoehlen (Blatt 12, Kacheln 00 und 01), die dort das Rot des Bodens statt Braun nehmen, im Freien der linke Rand der Hecken beim
/// Palast der Dunkelheit (Blatt 2B), dunkelgruen statt braun, und der Waldeingang (Blatt 3A und 42, Kachel 06). Form und Karte sind gleich.
/// In der offenen Welt zeichnet Triforge die Nachbargebiete aus eigenen Kacheln (OpenWorld.s_banks, die Plaetze 3 bis 6); dort gilt dasselbe, sonst wechselte die Farbe beim Ueberschreiten der Grenze.
/// Gehoert zu den GBA-Farben und hat keinen eigenen Schalter. Gegen die Aufnahme des Nutzers verglichen.
/// </summary>
internal sealed class RockSpots
{
    private const int Video = 0x2000, Indoors = 0x20, Sets = 0x22, Rooms = 0x128, Extras = 0x52 * 4, Size = 17, Moving = 0x1C0;      // Kacheln im Bildspeicher; Blattsaetze: bis 1F die Raeume, 20 und 21 Licht- und Schattenwelt; 1C0 bis 1DF bewegen sich draussen
    private ushort[] _main, _extra;                                 // welches Blatt auf welchem Platz liegt, je Blattsatz acht, je Zusatzsatz vier (Platz 3 bis 6; 0 oder FF: das aus dem Blattsatz)
    private readonly Dictionary<object, int[]> _neighbours = new(ReferenceEqualityComparer.Instance);       // Kacheln der Nachbargebiete, die gerade wie auf dem GBA sind, mit ihren Blaettern
    private readonly Dictionary<int, List<(int Tile, ushort[] Bits)>> _sheets = new();
    private bool _again, _was;
    internal static int Changed;                                    // nur fuer Testlaeufe: so viele Kacheln sind gerade wie auf dem GBA und nicht wie auf dem SNES

    /// <summary>Ob das SNES auf diesem Platz allen Farben das oberste Bit gibt.</summary>
    internal static bool High(int slot, bool inside) => inside ? slot < 4 : slot is 0 or 3 or 4 or 5;

    public void Set(GbaPack rom)
    {
        _sheets.Clear();
        var all = rom.Shades();
        (_main, _extra) = (all[..(Sets * 8)], all[(Sets * 8)..(Sets * 8 + Extras)]);
        for (int i = Sets * 8 + Extras; i + Size <= all.Length; i += Size)
        {
            if (!_sheets.TryGetValue(all[i] >> 6, out var list)) _sheets[all[i] >> 6] = list = new();
            list.Add((all[i] & 63, all[(i + 1)..(i + Size)]));
        }
        _again = true;
    }

    public void Enter() => _again = true;                           // auch nach einem geladenen Zustand: er bringt die Kacheln von damals mit

    /// <summary>Jedes Bild neu verglichen: Beim Wechsel zwischen Gebieten laedt das Spiel die Blaetter nach und nach.</summary>
    public void Frame(bool on, bool palace)
    {
        if (_main == null) return;
        on &= !Abroad.Now;                          // in fremden Welten ruht alles
        Around(on);
        var m = Game.Memory;
        int theme = m.main_tile_theme_index;
        bool inside = Game.World.IsIndoors, known = inside ? theme < Indoors : theme is >= Indoors and < Sets;
        on &= known && !palace && (!inside || m.dungeon_room_index < Rooms);
        if (!on && !_was && !_again) return;
        _again = false; _was = on; Changed = 0;
        if (!known || Ppu.Video is not { } video) return;
        for (int slot = 0; slot < 8; slot++)
        {
            int sheet = slot switch { 3 => m.aux_bg_subset_0, 4 => m.aux_bg_subset_1, 5 => m.aux_bg_subset_2, 6 => m.aux_bg_subset_3, _ => _main[theme * 8 + slot] };
            Changed += Sheet(video.AsSpan(Video + slot * 1024, 1024), sheet, slot, inside, on);
        }
    }

    // ein Blatt zu 64 Kacheln; zurueck kommt, wie viele jetzt anders sind als auf dem SNES
    private int Sheet(Span<ushort> video, int sheet, int slot, bool inside, bool on)
    {
        if (!_sheets.TryGetValue(sheet, out var list)) return 0;
        int changed = 0;
        bool high = High(slot, inside);
        foreach (var (tile, bits) in list)
        {
            if (!inside && slot * 64 + tile is >= Moving and < Moving + 32) continue;
            var at = video.Slice(tile * 16, 16);
            bool same = true, other = false;
            for (int i = 0; i < 8 && same; i++) same = at[i] == bits[i] && (byte)at[8 + i] == (byte)bits[8 + i];
            if (!same) continue;                                     // eine andere Form: bleibt, wie sie ist
            for (int i = 0; i < 8; i++)
            {
                int shape = (bits[i] | bits[i] >> 8 | bits[8 + i]) & 255;
                ushort snes = (ushort)((byte)bits[8 + i] | (high ? shape << 8 : 0)), gba = inside ? bits[8 + i] : (ushort)(bits[8 + i] & (shape << 8 | 255));       // Farbe 8 ist draussen die des Bodens: durchsichtig
                other |= gba != snes;
                if (at[8 + i] != (on ? gba : snes)) at[8 + i] = on ? gba : snes;
            }
            if (on && other) changed++;
        }
        return changed;
    }

    // Die Nachbargebiete der offenen Welt. Triforge baut ihre Kacheln beim Betreten einer Welt und behaelt sie; darum beim Ausschalten alle zurueck, auch die der anderen Welt
    private void Around(bool on)
    {
        if (!on && _neighbours.Count == 0 && !_again) return;
        bool news = false;
        if (!on)
        {
            foreach (var (bank, sheets) in _neighbours) { Bank(bank, sheets, false); news = true; }
            _neighbours.Clear();
        }
        if (!Game.World.IsIndoors && s_world?.GetValue(null) is int and >= 0 and var world && s_banks?.GetValue(null) is object[] banks && s_aux != null)
            for (int area = 0; area < banks.Length; area++)
            {
                if (banks[area] is not { } bank || on && !_again && _neighbours.ContainsKey(bank)) continue;
                int extra = Convert.ToInt32(s_aux.Invoke(null, new object[] { area | world })) * 4;
                if (extra + 4 > Extras) continue;
                var sheets = new int[4];
                for (int i = 0; i < 4; i++) sheets[i] = _extra[extra + i] is > 0 and < 0xFF and var sheet ? sheet : _main[(Indoors + (world >> 6)) * 8 + 3 + i];
                Bank(bank, sheets, on); news = true;
                if (on) _neighbours[bank] = sheets;
            }
        if (news) s_shared?.SetValue(null, null);                    // Triforge merkt sich, welche Kacheln zweier Gebiete gleich sind: neu vergleichen
    }

    private static readonly System.Reflection.FieldInfo s_banks = Inner.Field("OpenWorld", "s_banks"), s_world = Inner.Field("OpenWorld", "s_world"), s_shared = Inner.Field("OpenWorld", "s_sharedWith");
    private static readonly System.Reflection.MethodInfo s_aux = Inner.Method("Overworld", "AuxThemeOf", 1);
    private static System.Reflection.FieldInfo s_chars;

    private void Bank(object bank, int[] sheets, bool on)
    {
        s_chars ??= bank.GetType().GetField("BgChars");
        if (s_chars?.GetValue(bank) is not ushort[] { Length: >= 4096 } chars) return;
        for (int i = 0; i < 4; i++) Sheet(chars.AsSpan(i * 1024, 1024), sheets[i], 3 + i, false, on);
    }
}
