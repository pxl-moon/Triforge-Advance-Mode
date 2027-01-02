using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Das Zeichen auf Boden und Waenden des Ostpalasts (Hintergrundblaetter 19 und 1A, Kachel 40, ein Viertel, gespiegelt). Im japanischen SNES-Spiel ein Stern, in der westlichen Fassung ein Achteck
/// mit Kreuz, auf dem GBA in allen drei Regionen ein eckiges Linienkreuz. Die Bilder kommen aus der GBA-ROM und aus den SNES-ROMs, die der Spieler in Triforge hat; fehlt eine, fehlt die Wahl.
/// </summary>
internal sealed class EastSign(ModContext ctx)
{
    internal enum Kind { Own, Gba, Usa, Japan }

    private static readonly int[] s_sheets = { 0x19, 0x1A };
    private const int At = 40 * 24, Length = 24;
    // die beiden SNES-Fassungen, deren Tafeln bekannt sind: USA, Japan 1.2 (dort stehen die drei Zeigertafeln 40h weiter)
    private static readonly (Kind Kind, string Sha1, int Shift)[] s_snes = { (Kind.Usa, "6D4F10A8B10E10DBE624CB23CF03B88BB8252973", 0), (Kind.Japan, "6D9FA9006C160A0C81DB913BCD0EA3E7CC249BC9", 0x40) };

    private readonly Dictionary<Kind, byte[][]> _signs = new();
    private readonly Dictionary<int, byte[]> _own = new();
    private int _wait;

    public Kind Chosen
    {
        get => (Kind)ctx.Settings.Get("EastSign", (int)Kind.Own);
        set { ctx.Settings.Set("EastSign", (int)value); _wait = 0; }
    }

    public (Kind, string)[] Choices() => new[] { (Kind.Own, Say.Two("Wie dein SNES-Spiel", "As in your SNES game")), (Kind.Gba, "GBA"), (Kind.Japan, Say.Two("SNES Japan (Stern)", "SNES Japan (star)")), (Kind.Usa, "SNES USA") }
        .Where(c => c.Item1 is Kind.Own or Kind.Gba || _signs.ContainsKey(c.Item1)).ToArray();

    public void Set(GbaPack rom)
    {
        byte[] gba = rom.EastSigns();
        _signs[Kind.Gba] = new[] { gba[..Length], gba[Length..] };
        string roms = Game.Launch.Has("GBA_SNESROMS") ? Game.Launch.Get("GBA_SNESROMS") : Path.Combine(AppContext.BaseDirectory, "LauncherData", "roms");       // Testschalter
        foreach (var (kind, sha1, shift) in s_snes)
            try
            {
                string file = Path.Combine(roms, sha1, "rom.sfc");
                if (!File.Exists(file)) continue;
                var data = File.ReadAllBytes(file);
                var signs = s_sheets.Select(n => Sheet(data, n + shift)).ToArray();
                if (signs.All(s => s?.Length == 0x600)) _signs[kind] = signs.Select(s => s[At..(At + Length)]).ToArray();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or IndexOutOfRangeException) { ctx.Log($"SNES-ROM {kind} nicht lesbar: {e.Message}"); }
        _wait = 0;
        if (Game.Launch.Has("GBA_REGELN")) ctx.Log("ZEICHEN vorhanden: " + string.Join(", ", _signs.Keys));
    }

    /// <summary>Einmal in der Sekunde; zu sehen, sobald das Spiel die Blaetter wieder laedt.</summary>
    public void Frame()
    {
        if (--_wait > 0) return;
        _wait = 60;
        for (int i = 0; i < s_sheets.Length; i++)
        {
            var sheet = Game.Graphics.BackgroundSheets[(BackgroundSheetId)s_sheets[i]];
            var raw = Unseen.Peek(() => sheet.Raw.ToArray());
            if (raw.Length != 0x600) return;
            var now = raw[At..(At + Length)];
            if (!_own.TryGetValue(i, out var own)) _own[i] = own = now;
            var to = Chosen != Kind.Own && _signs.TryGetValue(Chosen, out var signs) ? signs[i] : own;
            if (now.SequenceEqual(to) || !now.SequenceEqual(own) && !_signs.Values.Any(s => now.SequenceEqual(s[i]))) continue;       // ein anderes Bild, etwa von einer anderen Mod, bleibt
            to.CopyTo(raw, At);
            Unseen.Peek(() => sheet.ReplaceRaw(raw));
            ctx.Log($"Zeichen im Ostpalast, Blatt {s_sheets[i]:X}: {(to == own ? Kind.Own : Chosen)}");
        }
    }

    // Ein Hintergrundblatt des SNES-Spiels: drei Zeigertafeln, dahinter gepackt (LC_LZ2). Die Reihenfolge der zwei Bytes einer Rueckgriffsadresse ist fuer Hintergruende die umgekehrte
    private static byte[] Sheet(byte[] rom, int n)
    {
        int from = (rom[0x4F80 + n] & 0x7F) << 15 | (rom[0x505F + n] << 8 | rom[0x513E + n]) & 0x7FFF;
        foreach (bool turned in new[] { false, true }) if (Unpack(rom, from, turned) is { Length: 0x600 } sheet) return sheet;
        return null;
    }

    private static byte[] Unpack(byte[] rom, int at, bool turned)
    {
        var to = new List<byte>();
        while (at < rom.Length && rom[at] != 0xFF && to.Count <= 0x1000)
        {
            int kind = rom[at] >> 5, count = rom[at] & 31;
            if (kind == 7) { kind = rom[at] >> 2 & 7; count = (rom[at] & 3) << 8 | rom[at + 1]; at++; }
            at++; count++;
            if (kind == 0) { for (int i = 0; i < count; i++) to.Add(rom[at++]); continue; }
            if (kind == 1) { for (int i = 0; i < count; i++) to.Add(rom[at]); at++; continue; }
            if (kind == 2) { for (int i = 0; i < count; i++) to.Add(rom[at + (i & 1)]); at += 2; continue; }
            if (kind == 3) { for (int i = 0; i < count; i++) to.Add((byte)(rom[at] + i)); at++; continue; }
            int back = turned ? rom[at] << 8 | rom[at + 1] : rom[at] | rom[at + 1] << 8;
            at += 2;
            for (int i = 0; i < count; i++) { if (back + i >= to.Count) return null; to.Add(to[back + i]); }
        }
        return to.ToArray();
    }
}
