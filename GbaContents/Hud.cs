using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die Anzeige in der Reihenfolge des GBA: Magie, Vorraete, Herzen ohne Schriftzug, Gegenstand. Es sind die Teile des Spiels,
/// gelegt ueber Triforges eigene Einstellung "Anzeige verschieben"; die Orte des Spielers werden gemerkt und kommen beim Ausschalten zurueck.
/// </summary>
internal sealed class Hud
{
    internal enum Width { Gba, Snes, Wide }

    private readonly ModContext _ctx;
    private readonly GbaCamera _camera;
    private bool _started;
    private int _shown = 1;

    public Hud(ModContext ctx, GbaCamera camera)
    {
        _ctx = ctx;
        _camera = camera;
        Game.Ui.Hud.AddFixed(_ => Shape());         // wird zwischen den Spielbildern gerufen
    }

    public bool On
    {
        get => Game.Launch.Has("GBA_HUD") || _ctx.Settings.Get("GbaHud", false);
        set => _ctx.Settings.Set("GbaHud", value);
    }

    /// <summary>
    /// Broadcast Mode zeigt hier gerade seine eigene Anzeige: unsere ruht so lange, der Schalter bleibt stehen. Broadcast Mode liest diesen Namen, nicht aendern.
    /// </summary>
    public bool Rests => On && BsHud.On;

    /// <summary>Unsere Anzeige ist gerade wirklich zu sehen.</summary>
    public bool Applies => On && !BsHud.On;

    public static bool IsWide => Game.Graphics.View.Current.Sides > 0;

    /// <summary>Welche Breite gilt: bei 4:3 gibt es nur die eine.</summary>
    public Width Chosen
    {
        get => !IsWide ? Width.Snes : (Width)(Game.Launch.Has("GBA_HUD") ? int.Parse(Game.Launch.Get("GBA_HUD")) : _ctx.Settings.Get("GbaHudBreite", (int)Width.Gba));
        set => _ctx.Settings.Set("GbaHudBreite", (int)value);
    }

    /// <summary>Der Schriftzug ueber den Herzen: das Spiel hat ihn, der GBA nicht. Fuer beide Anzeigen getrennt gemerkt.</summary>
    public bool Word
    {
        get => Worded(On);
        set => _ctx.Settings.Set(On ? "HerzWortGba" : "HerzWort", value);
    }

    /// <summary>Dasselbe fuer die Anzeige, die gerade zu sehen ist: ruht die des GBA, ist es die des Spiels.</summary>
    public bool WordShown
    {
        get => Worded(Applies);
        set => _ctx.Settings.Set(Applies ? "HerzWortGba" : "HerzWort", value);
    }

    private bool Worded(bool gba) => Game.Launch.Has("GBA_WORT") ? Game.Launch.Get("GBA_WORT") == "1" : _ctx.Settings.Get(gba ? "HerzWortGba" : "HerzWort", !gba);

    internal enum Picture { Off, Original, New }

    /// <summary>
    /// Das Bildformat des GBA, 3:2, das Triforge selbst nicht anbietet. New: 336 x 224, genau 1,4 GBA-Bildschirme.
    /// Original: davon 240 x 160 um Link, mit Triforges Kamera 1,4-fach vergroessert.
    /// </summary>
    public Picture Size
    {
        get => (Picture)(Game.Launch.Has("GBA_BILD") ? int.Parse(Game.Launch.Get("GBA_BILD")) : _ctx.Settings.Get("BildGba", 0));
        set { _ctx.Settings.Set("BildGba", (int)value); Shape(); }
    }

    private const int Sides32 = 40;
    private bool _shaped, _near;

    /// <summary>Ausserhalb eines Spielbildes aufrufen.</summary>
    public void Shape()
    {
        var view = Game.Graphics.View;
        bool want = Size != Picture.Off;
        if (want == _shaped || (!_shaped && view.IsImposed)) return;       // eine fremde Vorgabe (gemeinsames Spiel) bleibt
        _shaped = want;
        if (want) view.Impose(new ViewShape(Sides32, false, view.Current.WideCamera)); else view.Release();
        _ctx.Log("Bildformat " + (want ? "3:2" : "wie eingestellt"));
    }

    private void Near()
    {
        bool want = _shaped && Size == Picture.Original;
        if (want && Game.World.IsPlaying && !Game.Camera.IsZooming && Game.Camera.Zoom == 1) { Game.Camera.ZoomTo(1.4, 1); _near = true; }
        else if (!want && _near) { _near = false; Game.Camera.ZoomTo(1, 1); Game.Camera.ZoomOnFollowed(1); }
        if (!_near) return;
        // senkrecht nach der ROM, siehe GbaCamera; unten im Raum haelt das Bild eine Zeile ueber dem des SNES an (mit der Aufnahme verglichen)
        // waagerecht ist das Bild des GBA immer die Mitte des SNES-Bildes, links und rechts 8 Punkte weniger, auch am Raumrand und in kleinen Raeumen
        // (an der Aufnahme gemessen: in der Halle 8 bis 264, in Raeumen von einem Bild Breite immer 8)
        Game.Camera.ZoomOn(Game.Memory.BG2HOFS_copy2 + 128, _camera.Top + 79, 1);
    }

    // Ohne Schriftzug bleibt im Teil der Herzen oben eine leere Zeile; Triforge laesst den Teil nicht ueber den Bildrand hinaus.
    // Deshalb ruecken die Herzen in der fertig gelegten Anzeige eine Zeile hoch. Der Zugriff ist nicht Teil der Mod-Schnittstelle:
    // fehlt er nach einem Update von Triforge, bleiben die Herzen nur etwas tiefer.
    private static readonly System.Reflection.FieldInfo s_menus = typeof(HudDrawings).Assembly.GetTypes().Where(t => !t.ContainsGenericParameters)
        .SelectMany(t => t.GetFields(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)).FirstOrDefault(f => f.FieldType.Name == "ModMenuHost");
    private static readonly System.Reflection.FieldInfo s_layout = s_menus?.FieldType.GetField("HudLayout", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
    private Action<ushort[]> _own;
    private bool _failed;

    private void Lift(bool up)
    {
        if (_failed || s_menus?.GetValue(null) is not { } menus || s_layout?.GetValue(menus) is not Action<ushort[]> now) { if (up && !_failed) { _failed = true; _ctx.LogWarning("Herzen lassen sich nicht hochruecken."); } return; }
        if (!up || now == _own) return;
        _own = tiles =>
        {
            now(tiles);
            var (x, y, wide, _) = HudDrawings.PartArea(HudPart.Life);
            for (int c = x; c < x + wide && (y + 3) * 32 <= tiles.Length; c++)
            {
                tiles[y * 32 + c] = tiles[(y + 1) * 32 + c];
                tiles[(y + 1) * 32 + c] = tiles[(y + 2) * 32 + c];
                tiles[(y + 2) * 32 + c] = 0x207F;
            }
        };
        s_layout.SetValue(menus, _own);
    }

    // C: Mitte des Teils zur Mitte des Bildes, L und R: Abstand zum Rand, T: von oben. Nach einem Bild des Originals (240 Pixel breit) ausgemessen
    private static readonly string[] s_places =
    {
        "Magic:C-108,T3;Rupees:C-76,T4;Bombs:C-48,T4;Arrows:C-24,T4;Keys:C-4,T4;Life:C48,T4;ItemBox:C108,T4",
        "Magic:C-116,T3;Rupees:C-84,T4;Bombs:C-56,T4;Arrows:C-32,T4;Keys:C-12,T4;Life:C56,T4;ItemBox:C116,T4",
        "Magic:L0,T3;Rupees:C-36,T4;Bombs:C-8,T4;Arrows:C16,T4;Keys:C36,T4;Life:R32,T4;ItemBox:R0,T4",
    };

    /// <summary>Das Bild ist genau der Bildschirm des GBA.</summary>
    internal bool Whole { get; private set; }

    private const string Slept = "HudRuht";
    private const string NameplateThere = "GbaContents.Nameplate:C0,T84";
    private static readonly string[] s_games = { "Magic", "ItemBox", "Rupees", "Bombs", "Arrows", "Keys", "Life" };
    private static bool IsGames(string piece) => s_games.Contains(piece.Split(':')[0]);
    private static string Pieces(string layout, bool games) => string.Join(";", (layout ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries).Where(p => IsGames(p) == games));
    private static string Join(string a, string b) => a == "" || b == "" ? a + b : a + ";" + b;

    /// <summary>Jedes Bild; gelegt wird nur, wenn sich die Wahl aendert, damit der Spieler danach noch selbst schieben kann.</summary>
    public void Frame()
    {
        BsHud.Count();
        bool on = Applies;
        bool whole = Whole = on && Chosen == Width.Gba && Size != Picture.Off && Game.Graphics.View.Current.Sides == Sides32;       // das Bild ist genau der Bildschirm des GBA
        int want = whole ? 3 : on ? (int)Chosen : -1, word = WordShown ? 1 : 0, laid = _ctx.Settings.Get("HudGelegt", -1);
        var display = new PictureSettings.HudPlaces();
        bool lost = !_started && want >= 0 && (Pieces(display.HudLayout, true) == "" || whole && !display.HudLayout.Contains("GbaContents.Floor:"));       // Triforge hat die Orte nicht behalten
        // ruht sie schon beim Start und liegt in diesem Profil gar nicht, gibt es nichts zurueckzulegen
        if (!_started && want < 0 && laid >= 0 && (Pieces(display.HudLayout, true) == "" || laid == 3 && !display.HudLayout.Contains("GbaContents.Floor:"))) _ctx.Settings.Set("HudGelegt", laid = -1);
        _started = true;
        if (want != laid || lost)
        {
            bool other = lost && laid >= 0 && Pieces(display.HudLayout, true) != "" && !display.HudLayout.Contains("GbaContents.");       // ein anderes Profil mit eigenen Orten
            if ((laid < 0 || other) && !display.HudLayout.Contains("GbaContents.Floor:")) _ctx.Settings.Set("HudVorher", Pieces(display.HudLayout, true));
            string places = want < 0 ? _ctx.Settings.Get("HudVorher", "") : s_places[want % 3];
            // Ruht die Anzeige nur, kommt sie danach genau so wieder, wie der Spieler sie hatte, auch mit verschobenen Teilen
            bool rests = want < 0 && laid >= 0 && Rests;
            string slept = _ctx.Settings.Get(Slept, "");
            bool wakes = want >= 0 && laid < 0 && slept.StartsWith(want + "|");
            _ctx.Settings.Set(Slept, rests ? $"{laid}|{display.HudSize}|{display.HudLayout}" : "");
            if (whole)
            {
                places = System.Text.RegularExpressions.Regex.Replace(places, @"-?\d+", m => ((int)Math.Round(int.Parse(m.Value) * 1.4)).ToString());
                if (laid != 3 || other) _ctx.Settings.Set("HudGroesse", display.HudSize);
                display.HudSize = 140;
            }
            else if (laid == 3) display.HudSize = _ctx.Settings.Get("HudGroesse", 100);
            // im Bild des GBA steht der Name eines Dungeons in den Zeilen 60 bis 92 von 160
            string others = string.Join(";", Pieces(display.HudLayout, false).Split(';').Where(p => p != "" && !p.StartsWith("GbaContents.Nameplate:") && !p.StartsWith("GbaContents.Textbox:") && !p.StartsWith("GbaContents.Floor:")));
            display.HudLayout = Join(Join(others, whole ? NameplateThere + ";" + Textbox.Place + ";" + FloorSign.Place : ""), places);
            if (wakes && slept.Split('|', 3) is { Length: 3 } was && Pieces(was[2], true) != "" && (!whole || was[2].Contains("GbaContents.Floor:")))      // leer: im Profil lag beim Ruhen noch nichts
            {
                // was andere Mods inzwischen gelegt haben, bleibt; von damals kommen die Teile des Spiels und unsere eigenen
                string ours = string.Join(";", was[2].Split(';').Where(p => IsGames(p) || p.StartsWith("GbaContents.")));
                display.HudLayout = Join(others, ours);
                if (int.TryParse(was[1], out int size)) display.HudSize = size;
            }
            _ctx.Settings.Set("HudGelegt", want);
            _ctx.Log($"Anzeige: {(rests ? "ruht" : want < 0 ? "wie vorher" : want == 3 ? "GBA im 3:2-Bild" : ((Width)want).ToString())}: {display.HudLayout}");
        }
        Styled(display, want >= 0);
        if (word != _shown)
        {
            _shown = word;
            Game.Ui.Hud.HideNumber(HudPart.Life, word == 0);                // legt die Anzeige neu, auch ohne das Hochruecken
        }
        Lift(word == 0);
        Near();
    }

    // Triforges anderer Aufbau ("HUD layout": Herzen links, Zaehler unten) dreht den Magiebalken und nimmt die Herzen aus ihrem Teil: unsere Orte passen nur zu dem des
    // Originals. Solange unsere Anzeige liegt, gilt der, auch wenn der Spieler ihn dabei umstellt; seine Wahl ist gemerkt und kommt danach zurueck
    private void Styled(PictureSettings.HudPlaces display, bool lies)
    {
        const string Key = "HudAufbau";
        if (lies && display.HudStyle != 0) { _ctx.Settings.Set(Key, display.HudStyle); display.HudStyle = 0; _ctx.Log("HUD layout ruht: " + _ctx.Settings.Get(Key, 0)); }
        else if (!lies && _ctx.Settings.Get(Key, 0) is var kept and not 0) { _ctx.Settings.Set(Key, 0); display.HudStyle = kept; _ctx.Log("HUD layout wieder: " + kept); }
    }

    internal static string Places() => "Seiten " + Game.Graphics.View.Current.Sides + " Groesse " + Game.Ui.Hud.Size + " " + string.Join(" | ", Enum.GetValues<HudPart>().Select(p => p + " " + Game.Ui.Hud.PlaceOf(p).X + "," + Game.Ui.Hud.PlaceOf(p).Y));
}
