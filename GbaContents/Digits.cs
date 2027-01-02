using System.Reflection;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die Zahlen der Anzeige in der geraden, kraeftigen Schrift des GBA, aus der ROM gelesen, dazu sein "1/2" ueber der Magieleiste. Sie ersetzen diese Kacheln im
/// Blatt der Anzeige; alles andere darin bleibt, wie es ist. Das uebrige Blatt der ROM zeigt in der Anzeige dieselben Bilder wie das Spiel.
/// </summary>
internal sealed class Digits
{
    private const int Sheet = 0x6B, First = 16;

    // Triforge laedt das Blatt nur beim Start. Der Zugriff ist nicht Teil der Mod-Schnittstelle: fehlt er nach einem Update,
    // zeigen sich die Zahlen erst nach dem naechsten Start.
    private static readonly MethodInfo s_upload = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Triforge.Game")
        ?.GetType("Triforge.ZeldaGame.LoadGfx")?.GetMethod("UploadHudGraphics", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public, Type.EmptyTypes);

    // seit 1.11.0 behaelt die Anzeige ihre Bilder fuer einzelne Teile zusaetzlich fuer sich: leeren, dann liest sie das Blatt neu
    private static readonly FieldInfo s_kept = s_upload?.DeclaringType.Assembly.GetType("Triforge.ZeldaGame.HudView")?.GetField("s_ownGraphics", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);

    private readonly ModContext _ctx;
    private byte[][] _digits;
    private bool _shown;

    public Digits(ModContext ctx)
    {
        _ctx = ctx;
        Game.Events.Game.StateLoaded.Subscribe(e => { if (_digits != null) Upload(); });       // ein gespeicherter Zustand bringt die Bilder der Anzeige mit, die damals galten
    }

    public bool On
    {
        get => Game.Launch.Has("GBA_ZAHLEN") || _ctx.Settings.Get("GbaZahlen", false);
        set { _ctx.Settings.Set("GbaZahlen", value); Show(); }
    }

    public void Set(GbaPack rom) { _digits = rom.Digits(); _shown = false; Show(); }

    private void Show()
    {
        bool want = On && _digits != null;
        if (want == _shown) return;
        _shown = want;
        // die Ziffern und das "1/2" ueber der Magieleiste (F7, 51, FA; in der deutschen Fassung des SNES laeuft es ineinander)
        foreach (var part in Enumerable.Range(0, 10).Select(d => (Sheet, Tile: First + d, Picture: d)).Append((Sheet, 0x77, 10)).Append((Sheet - 1, 0x51, 11)).Append((Sheet, 0x7A, 12)).GroupBy(p => p.Item1))
        {
            var sheet = Game.Graphics.SpriteSheets[(SpriteSheetId)part.Key];
            byte[] pixels = Unseen.Peek(() => (byte[])sheet.Indexes.Clone()), own = Unseen.Peek(() => sheet.OriginalIndexes);
            foreach (var (_, tile, picture) in part)
                for (int i = 0; i < 64; i++)
                {
                    int at = (tile / 16 * 8 + i / 8) * 128 + tile % 16 * 8 + i % 8;
                    pixels[at] = want ? _digits[picture][i] : own[at];
                }
            Unseen.Peek(() => sheet.Replace(pixels));
        }
        Upload();
        _ctx.Log("Zahlen: " + (want ? "GBA" : "wie im Spiel") + (s_upload == null ? " (nach dem naechsten Start)" : ""));
    }

    // Steht die Magieleiste nicht neben dem Gegenstandsfeld, zeichnet Triforge (1.11.0, HudView.Piece) ihre rechte Spalte als Spiegelbild der linken.
    // Fuer den Rahmen stimmt das, aber oben steht dann statt der "2" die gespiegelte "1". Deshalb kommt die richtige Kachel darueber; sie deckt die falsche ganz ab.
    private const int Corner = 0xC700 + 4 * 2, Half = 0xFA, Quarter = 0x261, Colors = 2 * 4;
    private static readonly string[] s_four = { ".#", ".#", "##", ".#", ".#" };                // so malt Triforge die "4" der Viertelmagie in die Kachel, ab der dritten Reihe
    private const int Wide = 4;                                                             // breiter ist die Ecke nicht. Ein Bild, das naeher als zwei Punkte an dem im Gegenstandsfeld liegt, verschiebt Triforge mit ihm zusammen
    private readonly uint[] _corner = new uint[Wide * 8];
    private ModImage _picture;
    private int _look = -1;

    public void Frame()
    {
        var m = Game.Memory;
        int tile = m.Word(Corner) & 0x3FF;
        if (tile is not (Half or Quarter) || !Game.Graphics.IsHudShown || BsHud.On || BsHud.MeterLies) return;      // die Magieleiste der Sendung hat ihre eigene Ecke
        string laid = new PictureSettings.HudPlaces().HudLayout ?? "";
        if (!laid.Contains("Magic:") && !laid.Contains("ItemBox:")) return;
        int look = HashCode.Combine(tile, _shown, m.main_palette_buffer[Colors + 1], m.main_palette_buffer[Colors + 2], m.main_palette_buffer[Colors + 3]);
        if (_picture == null || look != _look)
        {
            _look = look;
            byte[] sheet = Unseen.Peek(() => Game.Graphics.SpriteSheets[(SpriteSheetId)Sheet].Indexes);
            for (int i = 0; i < _corner.Length; i++)
            {
                int x = i % Wide, y = i / Wide, c = sheet[(0x7A / 16 * 8 + y) * 128 + 0x7A % 16 * 8 + x];
                if (tile == Quarter && x < 2 && y is >= 2 and <= 6) c = s_four[y - 2][x] == '#' ? 2 : 3;
                int color = m.main_palette_buffer[Colors + c];
                uint One(int shift) { int v = color >> shift & 31; return (uint)(v << 3 | v >> 2); }
                _corner[i] = c == 0 ? 0 : 0xFF000000 | One(0) << 16 | One(5) << 8 | One(10);
            }
            _picture = new ModImage(Wide, 8, (uint[])_corner.Clone());
        }
        Game.Graphics.DrawHud(_picture, 0, 4 * 8, 2 * 8 - 1);
    }

    private void Upload()
    {
        try { s_kept?.SetValue(null, null); Unseen.Peek(() => { s_upload?.Invoke(null, null); }); }
        catch (TargetInvocationException e) { _ctx.LogWarning("Zahlen erst nach dem naechsten Start: " + e.InnerException?.Message); }
    }
}
