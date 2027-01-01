using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die vier Raubschleime draussen, im Gebiet links neben der Pyramide der Schattenwelt. Wo sie stehen, sagt die Liste der ROM (Europa 2A34D0, Gebiet 5A);
/// im SNES-Spiel gibt es sie nicht. Alle anderen Figuren dort sind in beiden Spielen gleich.
/// </summary>
internal sealed class Prowlers(ModContext ctx, LikeLike kind)
{
    private const int Here = 0x5A, LikeLikes = 0xF8;
    private (int X, int Y)[] _places;
    private bool _there;

    /// <summary>Der Schalter im Menue: neuer Inhalt, ab Werk an.</summary>
    public bool On { get => ctx.Settings.Get("PyramidLikeLikes", true); set { ctx.Settings.Set("PyramidLikeLikes", value); Put(); } }

    public void Set(GbaPack rom)
    {
        if (_places == null) _places = rom.AreaFigures(Here).Where(f => f.Type == LikeLikes).Select(f => (f.X, f.Y)).ToArray();
        Put();
    }

    private void Put()
    {
        bool there = On && _places != null;
        if (there == _there) return;
        _there = there;
        var area = Game.World.Areas[(AreaId)Here];
        foreach (var (x, y) in _places) if (there) area.AddSprite(x, y, kind); else area.RemoveSprite(x, y);
        ctx.Log(there ? $"Raubschleime neben der Pyramide: {string.Join(" ", _places)}" : "Keine Raubschleime neben der Pyramide");
    }
}
