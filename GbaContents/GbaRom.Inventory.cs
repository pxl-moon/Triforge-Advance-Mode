namespace GbaContents;

// Das ganze Inventar, so wie die ROM es zusammensetzt: eine Grundkarte und Tafeln mit Kartenworten fuer alles, was sich aendert.
// Geprueft gegen die Routinen der ROM selbst (Europa AB844, A8DF8, A99F0, AA038, AA478, AA888): jede Kachel gleich, in jeder Sprache.
public sealed partial class GbaRom
{
    private static readonly Dictionary<string, int> s_boards = new() { ["Europa"] = 0x43B948, ["USA"] = 0x3BFC58, ["Japan"] = 0x3E3AF0 };

    /// <summary>Wo in <see cref="BoardWords"/> was liegt. Symbole je 4 Worte ab der Tafel des Bogens, Namen je 16, Faehigkeiten je 10.</summary>
    internal const int BoardIcons = 1024, BoardNames = BoardIcons + 480, BoardSkills = BoardNames + 39 * 16, BoardSkillTable = BoardSkills + 60, BoardFour = BoardSkillTable + 19, BoardItem = BoardFour + 18,
        BoardCrystals = BoardItem + 9, BoardPendants = BoardCrystals + 8, BoardAction = BoardPendants + 8, BoardGear = BoardAction + 9, BoardEnd = BoardGear + 8;

    /// <summary>Die Kacheln des Inventars in dieser Sprache, 512 zu 32 Byte.</summary>
    public byte[] BoardTiles(string language)
    {
        var at = s_menus[_at.Name];
        int own = MenuLanguage(language);
        var tiles = new byte[0x4000];
        for (int i = 0; i < 4; i++)
        {
            var data = Unpack(Pointer(i < 3 ? at.Sheets + 12 * own + 4 * i : at.Fourth + 4 * own));
            Array.Copy(data, 0, tiles, i * 0x1000, Math.Min(data.Length, 0x1000));
        }
        return tiles;
    }

    public uint[] BoardColors() => MenuColors();

    public ushort[] BoardWords(string language)
    {
        var at = s_menus[_at.Name];
        int own = MenuLanguage(language), to = BoardIcons;
        var all = new ushort[BoardEnd];
        var map = Unpack(s_boards[_at.Name]);
        for (int i = 0; i < 1024; i++) all[i] = (ushort)(map[2 * i] | map[2 * i + 1] << 8);
        void Take(int from, int count) { for (int i = 0; i < count; i++) all[to++] = (ushort)Word(from + 2 * i); }
        void Write(int length, params int[] words) { for (int i = 0; i < length; i++) all[to++] = i < words.Length ? (ushort)words[i] : (ushort)0; }
        static int[] Row(int first, int count, params int[] more) => Enumerable.Range(first, count).Concat(more).ToArray();
        Take(at.Swords - 8 * IconCount, 480);
        foreach (var (table, many) in s_names) Take(Pointer(at.Names + 28 * table + 4 * own), many * 16);
        // was Link kann: je zwei Zeilen zu fuenf Kacheln; dahinter die Tafel mit den Bits, den Orten, den Texten und dem Ort der Ziffer
        Take(Pointer(at.Names + 28 * 6 + 4 * own), 60);
        int table_ = at.Title + 28;
        for (int i = 0; i < 6; i++) all[to++] = _rom[table_ + i];
        Take(table_ + 6, 12);
        Take(table_ + 30 + 2 * own, 1);
        // "Schwert der Vier" ersetzt zwei Zeilen; in der USA-Fassung ist es nur eine
        Take(Pointer(at.Title + 4 * own), _at.Name == "USA" ? 8 : 18);
        if (_at.Name == "USA") to += 10;
        // die Woerter auf den Rahmen stehen nicht in einer Tafel, sondern im Programm (Europa AB844, AA038); 0: hier bleibt der Rahmen
        bool usa = _at.Name == "USA";
        Write(9, usa ? Row(0x81F8, 4) : own == 0 ? Row(0x81F4, 4) : Row(0x91F0, own switch { 3 => 5, 5 => 6, 6 => 9, _ => 4 }));
        Write(8, usa ? Row(0x8020, 8) : own == 0 ? Row(0xB1E5, 5, 0xB0F9, 0, 0xB0F9) : Row(0xB020, 8));
        Write(8, own == 0 ? Row(0x81E0, 5, 0x80F5, 0x80F5, 0x80F5) : own == 6 ? Row(0x8010, 7, 0x80F5) : Row(0x8010, 8));
        Write(9, usa ? new[] { 0x8153, 0x815E, 0x80F9 } : own switch { 0 => Row(0x81F8, 5), 3 => Row(0x81F5, 6), 4 => Row(0x81F4, 6), 5 => Row(0x81F6, 6), 6 => Row(0x81F9, 5, 0x81EB), _ => Row(0x81F4, 3) });
        Write(8, usa ? Row(0x81F0, 8) : own == 0 ? Row(0xB1F0, 4, 0xB0F9, 0xB0F9, 0xB0F9, 0xB0F9) : own is 5 or 6 ? Row(0xB000, 6, 0xB0F9, 0xB0F9) : Row(0xB000, 8));
        return all;
    }
}
