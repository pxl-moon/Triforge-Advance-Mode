using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Der neunte Landeplatz der Floete, den es nur auf dem GBA gibt: der Gipfel ueber dem Schildkroetenfelsen (Gebiet 7). Stelle und Bedingung kommen aus der ROM:
/// es gibt ihn, sobald der Schildkroetenfelsen der Schattenwelt offen ist (Europa B3C14: Merker 20 im Gebiet 47), und die Auswahl laeuft dann ueber neun statt acht.
/// Die Ziffer 9 liegt im SNES-Spiel schon bereit, Punkt fuer Punkt wie auf dem GBA; es benutzt sie nur nie.
/// Das Spiel kennt genau acht. Seine Tabelle bekommt deshalb am Ende eine eigene Zeile, die alten bleiben, wie sie sind.
/// </summary>
internal sealed class FluteSpot
{
    private const int Interface = 14, FluteMap = 10, Choosing = 5, Loading = 6, Rock = 0x47, Opened = 0x20, Events = 0xF280, Chosen = 0x1AF0, Last = 7, Ninth = 8, Peak = 7;
    private const Buttons Back = Buttons.Up | Buttons.Left, On_ = Buttons.Down | Buttons.Right;
    private const int MoveSound = 32;
    private static readonly string[] s_columns = { "ScreenIndex", "Map16LoadSrcOff", "ScrollX", "ScrollY", "LinkXCoord", "LinkYCoord", "CameraXScroll", "CameraYScroll", "Unk1", "Unk3" };
    private static readonly byte[] s_digits = { 0x7F, 0x79, 0x6C, 0x6D, 0x6E, 0x6F, 0x7C, 0x7D, 0x7E };       // die Ziffern des Spiels in seinen Figurenkacheln

    private readonly ModContext _ctx;
    private int[] _spot;                     // Gebiet, X, Y
    private int _row = -1;
    private bool _ninth, _flies;
    private bool? _other;                    // die Mod "Turtle Rock Flute Warp" laeuft mit: dann macht sie den Platz
    private Buttons _before, _used;

    public FluteSpot(ModContext ctx)
    {
        _ctx = ctx;
        Game.Events.Input.Read.Subscribe(Read, HandlerOrder.Last);
    }

    /// <summary>Der Schalter im Menue: neuer Inhalt, ab Werk an.</summary>
    public bool On { get => _ctx.Settings.Get("FluteNinth", true); set => _ctx.Settings.Set("FluteNinth", value); }

    public void Set(GbaPack rom) => _spot = rom.FluteSpot().Select(w => (int)w).ToArray();

    private bool There => _spot != null && On && !(_other ??= Game.Mods.IsRunning("TurtleRockFluteWarp", null)) && ((Game.Memory.Byte(Events + Rock) & Opened) != 0 || Game.Launch.Has("GBA_FLUG"));       // Testschalter: immer da
    private static bool Shown => Game.Memory.main_module_index == Interface && Game.Memory.submodule_index == FluteMap;

    // Weiter als acht zaehlt das Spiel nicht: den Schritt auf den neunten Platz und von ihm weg macht die Mod, alle anderen das Spiel
    private void Read(InputArgs e)
    {
        var held = e.Held & (Back | On_);
        var pressed = held & ~_before;
        _before = held;
        _used &= held;
        e.Held &= ~_used;                                       // ein Schritt, den die Mod gemacht hat, zaehlt fuer das Spiel auch dann nicht, wenn man weiter drueckt
        var m = Game.Memory;
        if (!Shown || m.overworld_map_state != Choosing || !There) return;
        int at = m.Byte(Chosen) & Last;
        int way = (pressed & On_) != 0 ? 1 : (pressed & Back) != 0 ? -1 : 0;
        if (_ninth) e.Held &= ~held;
        if (way == 0 || !_ninth && at != (way > 0 ? Last : 0)) return;
        e.Held &= ~held;
        _used = held;
        _ninth = !_ninth;
        m.SetByte(Chosen, (byte)(way > 0 ? 0 : Last));          // solange der neunte gewaehlt ist, steht das Spiel auf einem seiner Nachbarn
        m.sound_effect_2 = MoveSound;
    }

    /// <summary>Jedes Bild, nachdem das Spiel gerechnet hat.</summary>
    public void Frame()
    {
        var m = Game.Memory;
        if (_flies && !Shown && Game.World.IsPlaying) { _flies = false; if (!Game.World.IsIndoors && m.overworld_screen_index == Peak) Deeds.Tell("ticket"); }
        if (!Shown || !There) { _ninth = false; return; }
        if (m.overworld_map_state > Choosing && _ninth)
        {
            // bestaetigt: beim Laden liest das Spiel die Zeile, deren Nummer hier steht
            _ninth = false;
            if (m.overworld_map_state == Loading && Row() is >= 0 and var row) { m.SetByte(Chosen, (byte)row); _flies = true; }
            return;
        }
        if (m.overworld_map_state != Choosing) return;
        int near = m.Byte(Chosen) & Last;
        var map = Game.World.Map;
        void Digit(int n, int colors, int worldX, int worldY)
        {
            if (map.ScreenPoint(worldX, worldY, out int x, out int y)) Game.Graphics.DrawScreenInFront(Game.Graphics.SpriteChars(s_digits[n], 8, colors), x - 4, y - 4);
        }
        if (_ninth) Digit(near, Quiet, map.FluteIcon(near).X, map.FluteIcon(near).Y);
        Digit(Ninth, _ninth ? (m.frame_counter & 6) >> 1 : Quiet, _spot[1], _spot[2]);
    }
    private const int Quiet = 1;             // die Farben einer Ziffer, die nicht gewaehlt ist; die gewaehlte wandert durch die ersten vier

    // die eigene Zeile hinter denen des Spiels: angelegt, wenn man sie zum ersten Mal braucht
    private int Row()
    {
        var assets = Game.Data.Assets;
        if (_row >= 0 && assets.Get("kBirdTravel_LinkXCoord").Length > 2 * _row) return _row;
        var map = Game.World.Map;
        var saved = s_columns.ToDictionary(c => c, c => assets.Get("kBirdTravel_" + c));
        int rows = saved["ScreenIndex"].Length / 2, corner = (_spot[0] & 7) * 512, above = (_spot[0] >> 3) * 512;
        // die Zahlen fuer den Ausschnitt rechnet Triforge aus: fuer die erste Zeile, die danach wieder die alte ist
        map.SetFluteDestination(0, (AreaId)_spot[0], (_spot[1] - corner) / 16, (_spot[2] - above) / 16);
        foreach (var column in s_columns)
        {
            string name = "kBirdTravel_" + column;
            int size = column.StartsWith("Unk") ? 1 : 2;
            var own = assets.Get(name)[..size];
            if (column == "LinkXCoord") own = BitConverter.GetBytes((ushort)_spot[1]);
            if (column == "LinkYCoord") own = BitConverter.GetBytes((ushort)_spot[2]);
            assets.Replace(name, saved[column].Concat(own).ToArray());
        }
        _ctx.Log($"Neunter Landeplatz: Zeile {rows}, Gebiet {_spot[0]:X}, {_spot[1]},{_spot[2]}");
        return _row = rows;
    }
}
