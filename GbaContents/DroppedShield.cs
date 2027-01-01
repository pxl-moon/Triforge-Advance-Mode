using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Der Schild, den ein besiegter Raubschleim fallen laesst. Das SNES-Spiel kennt am Boden nur den einfachen und den Feuerschild, und deren Kacheln sind im Palast
/// nicht geladen. Die ROM hat drei Bilder (D0D60: Tabelle 2A2A04 ab 106 = Kacheln 206, 207, 209; Farbreihen 17627C = 2, 3, 4), auch eins fuer den Spiegelschild.
/// </summary>
internal sealed class DroppedShield : ILook
{
    public const int Figure = 0xE6;
    private const int Side = 16, Kinds = 3, Shadow = 0x6C, SmallShadow = 0x38;
    private byte[] _marks;
    private ModImage _picture;
    private int _look;

    public void Set(GbaPack rom) => (_marks, _picture) = (rom.DroppedShields(), null);

    public void Draw(Actor actor, int frame)
    {
        var s = (Sprite)actor;
        var m = Game.Memory;
        // wo und ob das Spiel ihn gerade zeichnet, bleibt seine Sache: nur das Bild ist ein anderes
        GamePiece? own = null;
        foreach (var p in Game.Graphics.GamePieces.ToArray())
        {
            if ((p.Tile & 0x1FF) is not (Shadow or SmallShadow)) { own ??= p; continue; }
            Game.Graphics.DrawWorldStanding(Game.Graphics.SpriteChars(p.Tile & 0x1FF, p.Size, p.Palette, p.FlipX), 0, m.BG2HOFS_copy2 + p.X, m.BG2VOFS_copy2 + p.Y, s.Y, 2);
        }
        if (own is not { } at || _marks == null) return;
        Game.Graphics.DrawWorldStanding(Picture(), Math.Clamp(s.Subtype, 1, Kinds) - 1, m.BG2HOFS_copy2 + at.X, m.BG2VOFS_copy2 + at.Y, s.Y + Side, 2);
    }

    // in den Farben, die gerade gelten: ohne GBA-Farben also die des SNES-Spiels
    internal ModImage Picture()
    {
        var colors = Enumerable.Range(0, Kinds * 16).Select(i => (int)Game.Memory.main_palette_buffer[128 + 16 * (2 + i / 16) + i % 16]).ToArray();
        int look = colors.Aggregate(0, HashCode.Combine);
        if (_picture != null && look == _look) return _picture;
        _look = look;
        static uint Up(int n) => (uint)((n & 31) << 3 | (n & 31) >> 2);
        var picture = new uint[_marks.Length];
        for (int i = 0; i < picture.Length; i++)
        {
            int kind = i % (Kinds * Side) / Side, v = colors[kind * 16 + _marks[i]];
            if (_marks[i] != 0) picture[i] = 0xFF000000 | Up(v >> 10) << 16 | Up(v >> 5) << 8 | Up(v);
        }
        return _picture = new ModImage(Kinds * Side, Side, picture, Side, Side);
    }
}
