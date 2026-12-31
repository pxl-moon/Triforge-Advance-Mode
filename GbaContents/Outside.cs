using Microsoft.Xna.Framework;
using Triforge.Api;
using Triforge.Presentation.Ui;

namespace GbaContents;

/// <summary>
/// "Fill Space Outside Dungeon": im Breitbild ist neben schmalen Dungeonraeumen nichts, das Spiel laesst die Flaeche schwarz. Mit dem Schalter setzt die
/// Mod dort die Randkachel des Raums fort (16 x 16 Pixel aus seiner Ecke, so wie das Spiel sie gerade zeigt). Gezeichnet wird ins Bild des Spiels,
/// unter der Anzeige (AddUnder). Das HD-Licht wird im Raum gemessen und laeuft daneben weiter (LampLight).
/// </summary>
internal sealed class Outside
{
    private const int Step = 6;                         // so fein wird das Licht gezeichnet (Spielpixel)
    private const int Blend = 6;                        // so viele Bilder dauert der Wechsel auf eine neue Messung

    private readonly ModContext _ctx;
    private readonly uint[] _corner = new uint[256];
    private readonly ModImage[] _walls = new ModImage[2];
    private (uint Mark, int Wide, int High, float Size, int Over) _made;
    private static int Over => PictureSettings.IsSoft ? 2 : 0;       // so viele Pixel des Raums deckt die Fuellung zu: seine leere Randkachel, vom Filter verwischt
    private Color[] _veil = Array.Empty<Color>();
    private LampLight _from, _light, _doubt;            // _doubt: weicht stark ab und gilt erst, wenn die naechste Messung es bestaetigt
    private volatile Found _found;
    private volatile bool _busy;                        // eine Messung wird gerade ausgewertet (langsames Geraet): keine neue
    private Vector3? _ground;                           // das dunkelste Grundlicht, das bisher gemessen wurde
    private uint _mark, _plain;
    private int _left, _top, _wide = 256, _side, _place, _settled, _blend, _again;
    private (float From, float To) _card;               // eine Erfolgsmeldung liegt rechts ueber dem Bild (Spielpixel von oben)
    private bool _show, _empty;
    private bool _dark, _wasDark;                       // dunkler Raum: Links Laterne leuchtet, der Rest ist fast schwarz
    private static readonly Vector3 s_usual = new(0.53f, 0.51f, 0.51f);       // Grundlicht der Palastraeume mit Triforges ueblichen Lichteinstellungen
    private static Vector3 Usual => PictureSettings.IsDim ? s_usual : Vector3.One;
    private int _settings;                              // die Lichteinstellungen, zu denen alles Gemessene gehoert
    private readonly LanternGlow _glow = new();
    private readonly Dictionary<int, LampLight> _known = new();       // Licht der Raeume, in denen Link schon war
    private int _still, _linkX, _linkY;                 // so viele Bilder steht Link schon
    private float _torches;                             // Grundlicht des Spiels: aendert es sich (Fackel an oder aus), wird gleich neu gemessen
    // Rollt das Bild bis ans untere Ende des Raums, zeigt das Spiel in der letzten Bildzeile nur noch seine Hintergrundfarbe: neben der Fuellung ein Strich
    private int _bottom;
    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();

    // Die Lampen leuchten im Takt ihrer Animation, je Seite etwas anders: aus den Messungen eines Raums gelernt (Kosinus- und Sinusanteil)
    private readonly List<(float Turn, float Bright)>[] _beats = { new(), new() };
    private readonly (float Cos, float Sin)[] _pulse = new (float, float)[2];
    private LampLight _first;

    private sealed record Found(int Place, LampLight Light, float Turn);

    // wo die Animation der Bodenkacheln gerade ist (Bogenmass): drei Bilder zu je 9 (manche Orte 23) Spielbildern
    private float Turn()
    {
        var m = Game.Memory;
        int left = m.bg_tile_animation_countdown;
        if (left > _hold) _hold = left;
        return ((m.animated_tile_data_src >> 10) % 3 + (_hold - left) / (float)_hold) * (MathF.Tau / 3);
    }
    private int _hold = 9;

    private float Pulse(int half, float turn) => 1 + _pulse[half].Cos * MathF.Cos(turn) + _pulse[half].Sin * MathF.Sin(turn);

    // eine Messung kommt dazu: Helligkeit = Mittel + a cos + b sin, kleinste Quadrate ueber die letzten Messungen
    private void Learn(LampLight light, float turn)
    {
        _first ??= light;
        for (int half = 0; half < 2; half++)
        {
            if (light.Against(_first, half) is not { } bright || bright < 0.8f || bright > 1.25f) continue;
            var beats = _beats[half];
            beats.Add((turn, bright));
            if (beats.Count > 24) beats.RemoveAt(0);
            if (beats.Count < 6) continue;
            double[,] a = new double[3, 4];
            foreach (var (t, b) in beats)
            {
                double[] v = { 1, Math.Cos(t), Math.Sin(t), b };
                for (int i = 0; i < 3; i++) for (int k = 0; k < 4; k++) a[i, k] += v[i] * v[k];
            }
            for (int i = 1; i < 3; i++) a[i, i] += 0.3;                                    // wenige Messungen: lieber zu wenig Puls als ein falscher
            for (int i = 0; i < 3; i++)
                for (int r = 0; r < 3; r++)
                    if (r != i) { double f = a[r, i] / a[i, i]; for (int k = 0; k < 4; k++) a[r, k] -= f * a[i, k]; }
            float middle = (float)(a[0, 3] / a[0, 0]);
            _pulse[half] = (Math.Clamp((float)(a[1, 3] / a[1, 1]) / middle, -0.1f, 0.1f), Math.Clamp((float)(a[2, 3] / a[2, 2]) / middle, -0.1f, 0.1f));
        }
    }

    public Outside(ModContext ctx) { _ctx = ctx; Game.Ui.Hud.AddUnder(Draw); }

    public bool On { get => _ctx.Settings.Get("FillOutside", false); set => _ctx.Settings.Set("FillOutside", value); }

    /// <param name="own">Der Ausschnitt eines Palastraums mit eigener Groesse (Weltpixel), sonst null: dann gilt die Einteilung des Spiels.</param>
    public void Frame(RoomArea? own, bool palace)
    {
        var m = Game.Memory;
        int module = (int)m.main_module_index;
        _side = Game.Graphics.HudSide;
        if (Game.Launch.Has("GBA_LAUF"))
        {
            double ms = _clock.Elapsed.TotalMilliseconds; _clock.Restart();
            _ctx.Log($"BILD {_settled} {ms:0.0} ms Modul {module}/{m.submodule_index} Helle {m.INIDISP_copy & 15} Zaehler {Game.World.FrameCounter} zeigt {_show} Ecke {_left & 511},{_top & 511}");
        }
        if (!On || _side <= 0 || !Game.World.IsIndoors || !palace && m.cur_palace_index_x2 >= 0xFF) { _show = false; return; }
        if (LampCone.Shown) { _show = false; return; }
        _dark = m.hdr_dungeon_dark_with_lantern != 0;
        _still = (_linkX, _linkY) == (Game.Link.X, Game.Link.Y) ? _still + 1 : 0; (_linkX, _linkY) = (Game.Link.X, Game.Link.Y);
        if (_dark && !Lantern.Known || PictureSettings.HasScreenEffect) { _show = false; return; }
        if (module is not (7 or 14)) return;                                              // Tuer, Tod: es bleibt, wie es ist
        if (module == 7 && m.submodule_index is 1 or 2) { _show = false; return; }        // das Bild faehrt in den naechsten Teil
        if (module == 7 && m.submodule_index is not (0 or 15)) return;                    // 15: der Kreis um Link geht auf; er liegt ueber der Fuellung
        int left, top, right, bottom;
        if (own is { } o) (left, top, right, bottom) = (o.X, o.Y, o.X + o.Width, o.Y + o.Height);
        else
        {
            // wie das Spiel seinen Ausschnitt bestimmt: ein Viertel, eine Haelfte oder der ganze Raum
            var (x, y) = (m.room_bounds_x, m.room_bounds_y);
            bool all = m.quadrant_fullsize_x >> 1 != 0, tall = m.quadrant_fullsize_y >> 1 != 0;
            (left, right) = ((all ? x.b0 : x.a0) & ~255, ((all ? x.b1 : x.a1) & ~255) + 256);
            (top, bottom) = ((tall ? y.b0 : y.a0) & ~255, ((tall ? y.b1 : y.a1) & ~255) + 256);
        }
        if (right - left >= 256 + 2 * _side) { _show = false; return; }                   // der Raum fuellt das Bild
        (_left, _top, _wide, _bottom) = (left, top, right - left, bottom);
        Look(left, top);
        int place = left * 65537 ^ top, settings = PictureSettings.Mark;
        if (settings != _settings)
        {
            // im Menue am Licht gedreht: nichts Gemessenes gilt mehr, sofort neu messen
            if (_settings != 0) { _known.Clear(); _ground = null; _first = _doubt = null; _settled = Math.Min(_settled, 40); foreach (int half in new[] { 0, 1 }) { _beats[half].Clear(); _pulse[half] = default; } }
            _settings = settings;
        }
        if (_dark != _wasDark) { if (_place != 0 && _light != null && _settled >= 60) _known[_place] = _light; (_wasDark, _place, _ground) = (_dark, 0, null); }
        if (Lantern.Read("Ambient") is { } torches && MathF.Abs(torches - _torches) > 0.005f) { _torches = torches; if (_settled >= 90) _settled = 60; }
        if (place != _place)
        {
            // neuer Raum: bis zur ersten Messung das Licht vom letzten Besuch, sonst nur das Grundlicht
            if (_place != 0 && _light != null && _settled >= 60) _known[_place] = _light;
            (_place, _settled, _blend, _again, _doubt, _first) = (place, 0, Blend, 0, null, null);
            foreach (int half in new[] { 0, 1 }) { _beats[half].Clear(); _pulse[half] = default; }
            _hold = 9;
            _from = _light = _known.TryGetValue(place, out var before) ? before : LampLight.Plain(_dark ? _glow.Of(Lantern.Read("Ambient") ?? 0.06f) : _ground ?? Usual);
        }
        Take();
        _settled++;
        if (_blend < Blend) _blend++;
        // in den ersten anderthalb Sekunden gehen die Lampen an, danach aendert sich das Licht selten
        if (_empty && !_busy && (_settled is > 2 and < 20 || (_settled < 3 ? false : _settled < 36 ? _settled % 2 == 0 : _settled < 90 ? _settled % 6 == 0 : _settled < 180 ? _settled % 8 == 0 : _settled % 60 == 0 || Game.Launch.Has("GBA_KANTE") && _settled % 7 == 0 || _again > 0 && --_again == 0))) Measure(place, m.BG2VOFS_copy2, 15f / Math.Max(1, m.INIDISP_copy & 15));
        _show = _empty && _light != null;
    }

    // eine fertige Messung uebernehmen
    private void Take()
    {
        if (_found is not { } found) return;
        _found = null;
        if (found.Place != _place || found.Light == null) return;
        var to = found.Light;
        if (_settled >= 90) Learn(to, found.Turn);
        for (int half = 0; half < 2; half++) to.Pulse[half] = Pulse(half, found.Turn);
        if (_light != null && _settled >= 90 && Apart(_light, to) > 0.08f && (_doubt == null || Apart(_doubt, to) > 0.08f)) { _doubt = to; _again = 8; return; }      // etwas Leuchtendes fliegt vorbei
        _doubt = null;
        (_from, _light, _blend) = (_light ?? to, to, _light == null || _settled < 30 ? Blend : 0);       // solange der Kreis aufgeht, ohne weichen Uebergang
        if (_settled >= 36) _ground = to.Ground;                  // davor gehen die Lampen erst an
        if (Game.Launch.Has("GBA_TEST") || Game.Launch.Has("GBA_LAUF")) _ctx.Log($"FUELLUNG Bild {_settled}: Grundlicht {to.Ground.X:0.00}, {to.Lamps} Lampen, Puls {MathF.Sqrt(_pulse[0].Cos * _pulse[0].Cos + _pulse[0].Sin * _pulse[0].Sin):0.000} {MathF.Sqrt(_pulse[1].Cos * _pulse[1].Cos + _pulse[1].Sin * _pulse[1].Sin):0.000} aus {_beats[0].Count}, Kante links " + string.Join(" ", Enumerable.Range(0, 7).Select(i => to.At(0, 0, _view + 16 + i * 32).X.ToString("0.00"))) + " rechts " + string.Join(" ", Enumerable.Range(0, 7).Select(i => to.At(1, _wide, _view + 16 + i * 32).X.ToString("0.00"))));
    }

    private int _view;                                  // oberer Rand des Bildes (Weltpixel)
    private float Apart(LampLight a, LampLight b)
    {
        float most = 0;
        for (int half = 0; half < 2; half++) for (int y = 0; y < 224; y += 16) { var d = a.At(half, half * _wide, _view + y) - b.At(half, half * _wide, _view + y); most = Math.Max(most, Math.Abs(d.X)); }
        return most;
    }

    // die Randkachel, wie das Spiel sie gerade zeigt
    private void Look(int left, int top)
    {
        uint mark = 17;
        bool same = true;                                  // nur wenn rechts dieselbe Kachel liegt, ist es die leere Flaeche; bei Ganon reicht die Wand bis an den Rand
        for (int i = 0; i < 4; i++)
        {
            var tile = Game.World.Tiles.ShownAt(left + (i & 1) * 8, top + (i >> 1) * 8, TileLayer.Ground);
            var other = Game.World.Tiles.ShownAt(left + _wide - 16 + (i & 1) * 8, top + (i >> 1) * 8, TileLayer.Ground);
            if (tile == null || other == null) return;     // gerade nicht zu sehen: die alte bleibt
            for (int p = 0; p < 64 && same; p++) same = tile[p & 7, p >> 3] == other[p & 7, p >> 3];
            for (int p = 0; p < 64; p++)
            {
                uint c = tile[p & 7, p >> 3];
                _corner[((i >> 1) * 8 + (p >> 3)) * 16 + (i & 1) * 8 + (p & 7)] = c;
                mark = mark * 31 + c;
            }
        }
        _empty = same;
        if (mark == _mark) return;
        _mark = mark;
        _plain = _corner.GroupBy(c => c).MaxBy(g => g.Count()).Key;
    }

    // Wie hell zeigt das fertige Bild den Raum, gegen das Bild des Spiels? Je Kachel, und nur an Pixeln, die wirklich der Boden oder die Wand sind
    // (nicht Herzen, Schrift, Figuren) und deren Nachbarn gleich sind.
    private void Measure(int place, int view, float faded)
    {
        var game = Game.Graphics.ReadGamePicture();
        if (game == null) return;
        _view = view = _top & ~511 | view & 511;
        int shift = (game.Width - _wide) / 2, wide = _wide, high = game.Height, left = _left;
        var spots = new List<(int X, int Y, uint Color)>();
        int skip = Over > 0 ? Over + 1 : 0;                // vom Filter verwischte Pixel am Rand nicht messen
        for (int y = view & ~7; y < view + high; y += 8)
            for (int x = 0; x < wide; x += 8)
            {
                if (x >= LampLight.Reach && x < wide - LampLight.Reach && y + 8 < _bottom) continue;
                var tile = Game.World.Tiles.ShownAt(left + x, y, TileLayer.Ground);
                if (tile == null) continue;
                for (int q = 1; q < 7; q++)
                    for (int p = x == 0 ? 0 : 1; p < (x + 8 == wide ? 8 : 7); p++)
                    {
                        if (x + p < skip || x + p >= wide - skip) continue;
                        uint c = tile[p, q] & 0xF8F8F8;
                        if ((c & 255) + (c >> 8 & 255) + (c >> 16 & 255) < 96 || y + q < view || y + q >= view + high) continue;
                        if (p > 0 && (tile[p - 1, q] & 0xF8F8F8) != c || p < 7 && (tile[p + 1, q] & 0xF8F8F8) != c || (tile[p, q - 1] & 0xF8F8F8) != c || (tile[p, q + 1] & 0xF8F8F8) != c) continue;
                        uint g = game[shift + x + p, y + q - view];
                        if ((g & 0xF8F8F8) == c) spots.Add((x + p, y + q, g));
                    }
            }
        var card = _card;
        float turn = Turn();
        Game.Graphics.ReadWindow(window =>
        {
            if (window == null) return;
            if (Game.Launch.Has("GBA_LICHT"))              // Test: beide Bilder ablegen, um das Licht zu messen
            {
                string now = Game.Launch.Has("GBA_KANTE") ? "_" + Game.World.FrameCounter : "";
                using (var f = File.Create(Path.Combine(Game.Launch.Get("GBA_LICHT"), $"spiel{now}.png"))) game.SavePng(f);
                using (var f = File.Create(Path.Combine(Game.Launch.Get("GBA_LICHT"), $"fenster{now}.png"))) window.SavePng(f);
                _ctx.Log($"LATERNE {Game.World.FrameCounter} " + string.Join(" ", new[] { "LightX", "LightY", "FaceX", "FaceY", "LightR1", "LightR2", "LightStrength", "Ambient", "Flicker" }.Select(n => FormattableString.Invariant($"{n}={Lantern.Read(n):0.0000}"))));
            }
            float brightness = PictureSettings.Brightness, flicker = LampLight.Flicker, size = window.Height / (float)high, middle = window.Width / 2f;
            var samples = new List<LampLight.Sample>(); var edge = new List<LampLight.Sample>();
            // ganz schwarz: der Kreis, der sich beim Betreten oeffnet, ist dort noch zu
            Vector3? Bright(int x, int y)
            {
                uint w = window[(int)(middle + (x - wide / 2f + 0.5f) * size), (int)((y - view + 0.5f) * size)];
                return (w & 0xFEFEFE) == 0 || (w & 255) > 250 || (w >> 8 & 255) > 250 || (w >> 16 & 255) > 250 ? null : PictureSettings.Before(new Vector3(w & 255, w >> 8 & 255, w >> 16 & 255), brightness);
            }
            foreach (var cell in spots.GroupBy(s => (X: s.X / 8, Y: s.Y / 8)))
            {
                float row = cell.Key.Y * 8 + 4 - view;
                if (cell.Key.X * 8 > wide / 2 && row > card.From && row < card.To) continue;
                Vector3 was = default, now = default, at = default; int n = 0;
                foreach (var (x, y, g) in cell)
                {
                    if (Bright(x, y) is not { } w) continue;
                    var own = new Vector3(g & 255, g >> 8 & 255, g >> 16 & 255);
                    if ((x < skip + 2 || x >= wide - skip - 2) && own.X > 0 && own.Y > 0 && own.Z > 0) edge.Add(new(x + 0.5f, y + 0.5f, w / own * faded));
                    was += own; now += w; at += new Vector3(x + 0.5f, y + 0.5f, 0); n++;
                }
                if (n >= 3 && was.X > 0 && was.Y > 0 && was.Z > 0) samples.Add(new(at.X / n, at.Y / n, now / was * faded));
            }
            if (Game.Launch.Has("GBA_KANTE"))                 // Test: was an der Kante gemessen wird, je Spalte
            {
                string Column(int half, int h, int k)
                {
                    var at = spots.Where(s => (half == 0 ? s.X : wide - 1 - s.X) == k && Math.Abs(s.Y - view - h) < 3).ToArray();
                    return at.Length == 0 ? "-" : at.Average(s => (window[(int)(middle + (s.X - wide / 2f + 0.5f) * size), (int)((s.Y - view + 0.5f) * size)] & 255) / (float)(s.Color & 255)).ToString("0.000");
                }
                for (int half = 0; half < 2; half++)
                    _ctx.Log($"KANTE {(half == 0 ? "links" : "rechts")} Flackern {flicker:0.000} " + string.Join(" | ", new[] { 100, 130, 170 }.Select(h => h + ": " + string.Join(" ", Enumerable.Range(1, 6).Select(k => Column(half, h, k))))));
            }
            if (Game.Launch.Has("GBA_KANTE"))
                _ctx.Log($"TAKT {Game.World.FrameCounter} Flackern {flicker:0.000} " + string.Join(" ", new[] { 100, 130, 170 }.SelectMany(h => new[] { 0, 1 }.Select(half => edge.Where(e => Math.Abs(e.Y - view - h) < 6 && (half == 0 ? e.X < 8 : e.X > 8)).Select(e => e.Light.X).DefaultIfEmpty().Average().ToString("0.0000")))));
            var ground = _ground ?? (_settled < 36 ? Usual : null);      // am Anfang ist erst ein Teil des Raums zu sehen
            if (_dark && Lantern.Now(-shift, view) is { } lantern)
            {
                // die Laterne wird gerechnet, nicht gemessen: ihre Farben lernt der Streifen aus leeren Kacheln, alles andere misst, wo sie nicht hinscheint
                var strip = new List<(float, Vector3)>();
                foreach (var (x, y, g) in spots)
                    if ((g & 0xF8F8F8) == (_plain & 0xF8F8F8) && (x < 15 || x >= wide - 15) && Bright(x, y) is { } w) strip.Add((lantern.Level(x + 0.5f, y + 0.5f), w / new Vector3(g & 255, g >> 8 & 255, g >> 16 & 255) * faded));
                if (_still > 4) _glow.Learn(strip, samples.Select(s => (lantern.Level(s.X, s.Y), s.Light)).ToList());                // geht Link gerade, passen Bild und Ort nicht ganz zusammen
                ground = _glow.Of(lantern.Base);
                samples.RemoveAll(s => lantern.At(s.X, s.Y) > 0.002f); edge.RemoveAll(s => lantern.At(s.X, s.Y) > 0.002f);
            }
            bool sure = _dark;
            _busy = true;
            Task.Run(() => { try { _found = new Found(place, LampLight.Fit(samples, edge, wide, view & ~7, high / 8 + 1, ground, flicker, sure), turn); } finally { _busy = false; } });
        });
    }

    // die Kachel in der Aufloesung des Fensters: Triforge selbst vergroessert solche Bilder nur um ganze Zahlen
    private void Make((uint Mark, int Wide, int High, float Size, int Over) to)
    {
        if (to == _made) return;
        _made = to;
        for (int half = 0; half < 2; half++)
        {
            var across = Enumerable.Range(0, to.Wide).Select(i => (int)MathF.Floor((half == 0 ? i - to.Wide + 0.5f : i + 0.5f) / to.Size + (half == 0 ? to.Over : -to.Over)) & 15).ToArray();
            var all = new uint[to.Wide * to.High];
            for (int y = 0; y < to.High; y++)
            {
                int row = ((int)((y + 0.5f) / to.Size) & 15) * 16;
                for (int x = 0; x < to.Wide; x++) all[y * to.Wide + x] = _corner[row + across[x]] | 0xFF000000;
            }
            _walls[half] = new ModImage(to.Wide, to.High, all);
        }
    }

    // die Farbe, die das Bild darunter so hell macht: sie laesst den dunkelsten Farbanteil uebrig und gibt den Rest dazu (Farben mal Deckkraft)
    private Color Shade(Vector3 light)
    {
        float keep = Math.Min(1, Math.Min(light.X, Math.Min(light.Y, light.Z)));
        var add = (light - new Vector3(keep)) * new Vector3(_plain & 255, _plain >> 8 & 255, _plain >> 16 & 255) / 255;
        return new Color(Byte(add.X + 0.4f / 255), Byte(add.Y + 0.2f / 255), Byte(add.Z), Byte(1 - keep));
    }

    private static int Byte(float part) => (int)MathF.Round(Math.Clamp(part, 0, 1) * 255);       // gerundet, nicht abgeschnitten

    private void Draw(UiPainter p)
    {
        if (!_show || _light is not { } light) return;
        if (Game.Launch.Has("GBA_KANTE")) _ctx.Log($"MALT {Game.World.FrameCounter} Flackern {LampLight.Flicker:0.000} " + string.Join(" ", new[] { 100, 130, 170 }.SelectMany(h => new[] { 0, 1 }.Select(half => light.At(half, half * _wide, _view + h, LampLight.Flicker, Pulse(half, Turn())).X.ToString("0.0000")))));
        var view = p.GameView;
        Vector2 a = Game.World.PointOn(p, _left, _top), b = Game.World.PointOn(p, _left + _wide, _top);
        float size = (b.X - a.X) / _wide, quarter = view.Y + view.Height / 4f, below = p.UnderAchievement(quarter, view.Center.X, view.Right);
        _card = below > quarter ? (view.Height / size * 0.18f, (below - view.Y) / size) : default;
        float top = _top + (view.Y - a.Y) / size;                                          // was oben im Bild liegt (Weltpixel)
        // von der Hoehe des Raums nur, was zu sehen ist: in ganzen Kacheln vom oberen Rand aus
        a.Y += MathF.Floor((view.Y - a.Y) / (16 * size)) * 16 * size;
        int high = view.Height + (int)MathF.Ceiling(16 * size) + 1, over = Over, reach = (int)MathF.Ceiling((_side + over) * size) + 2;
        Make((_mark, reach, high, size, over));
        // am Raum anliegend: der angebrochene Pixel an der Kante gehoert zur Fuellung
        var west = new Rectangle((int)MathF.Ceiling(a.X + over * size) - reach, (int)MathF.Floor(a.Y), reach, high);
        var east = new Rectangle((int)MathF.Floor(b.X - over * size), west.Y, reach, high);
        // beim Betreten liegt neben dem Raum noch der schwarze Kreis; er bleibt dort, bis das Licht dieser Seite bekannt ist (wenige Bilder)
        bool Ready(int half) => _dark || light.Seen[half] || _settled >= 30;
        if (Ready(0)) p.Image(_walls[0], 0, west);
        if (Ready(1)) p.Image(_walls[1], 0, east);

        // das Licht darueber: ein Netz von Farben, die Triforge weich verbindet; sein aeusserster Punkt liegt genau auf der Kante des Raums
        int wide = (_side + 2 * Step) / Step + 1, tall = 224 / Step + 3;
        if (_veil.Length != wide * tall) _veil = new Color[wide * tall];
        var lantern = _dark ? Lantern.Now(-(view.Width / size - _wide) / 2, top) : null;
        float blend = _blend / (float)Blend, flicker = LampLight.Flicker, turn = Turn();
        for (int half = 0; half < 2; half++)
        {
            if (!Ready(half)) continue;
            float pulse = Pulse(half, turn);
            for (int y = 0; y < tall; y++)
                for (int x = 0; x < wide; x++)
                {
                    float wx = half == 0 ? (x - wide + 1) * Step : _wide + x * Step, wy = top + y * Step;
                    var at = light.At(half, wx, wy, flicker, pulse);
                    if (blend < 1 && _from != null) at = Vector3.Lerp(_from.At(half, wx, wy, flicker, pulse), at, blend);
                    if (lantern != null) at = Vector3.Max(at + _glow.Of(lantern.Level(wx, wy)) - _glow.Of(lantern.Base), Vector3.Zero);
                    _veil[y * wide + x] = Shade(at);
                }
            var fill = half == 0 ? west : east;
            p.Clip(new Rectangle(fill.X, view.Y, fill.Width, view.Height));
            float x0 = half == 0 ? a.X - (wide - 0.5f) * Step * size : b.X - 0.5f * Step * size, y0 = view.Y - 0.5f * Step * size;
            int l = (int)MathF.Round(x0), t = (int)MathF.Round(y0);
            p.Veil(wide, tall, _veil, new Rectangle(l, t, (int)MathF.Round(x0 + wide * Step * size) - l, (int)MathF.Round(y0 + tall * Step * size) - t));
            p.Clip(null);
        }
    }
}
