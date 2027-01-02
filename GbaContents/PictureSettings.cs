using System.Reflection;
using Triforge.Presentation.Ui;

namespace GbaContents;

/// <summary>Triforges Bild- und Lichteinstellungen, soweit die Fuellung neben schmalen Raeumen sie kennen muss. Fehlt etwas in dieser Version, gilt die uebliche Einstellung.</summary>
internal static class PictureSettings
{
    private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
    private static readonly PropertyInfo s_general = Find("Triforge.Engine.Settings.SettingsStore")?.GetProperty("General", All);
    private static readonly MethodInfo s_effect = typeof(UiPainter).Assembly.GetType("Triforge.Presentation.Shaders")?.GetMethod("EffectIndex", All, new[] { typeof(string) });
    private static readonly Dictionary<(string, string), (PropertyInfo Group, PropertyInfo Value)> s_known = new();
    private static readonly MethodInfo s_redraw = typeof(UiPainter).Assembly.GetType("Triforge.Presentation.Ui.HudPlaces")?.GetMethod("Redraw", All, Type.EmptyTypes);

    private static Type Find(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).FirstOrDefault(t => t != null);

    private static (PropertyInfo Group, PropertyInfo Value) At(string group, string name)
    {
        if (s_known.TryGetValue((group, name), out var at)) return at;
        var g = s_general?.PropertyType.GetProperty(group, All);
        return s_known[(group, name)] = (g, g?.PropertyType.GetProperty(name, All));
    }

    private static T Get<T>(string group, string name, T usual)
    {
        var (g, v) = At(group, name);
        return v != null && g.GetValue(s_general.GetValue(null)) is { } from && v.GetValue(from) is T value ? value : usual;
    }

    /// <summary>Nur fuer den Selbsttest: eine Einstellung im laufenden Spiel aendern.</summary>
    public static bool Set(string group, string name, string to)
    {
        var (g, v) = At(group, name);
        if (v == null) return false;
        v.SetValue(g.GetValue(s_general.GetValue(null)), Convert.ChangeType(to, v.PropertyType));
        s_general.DeclaringType.GetMethod("ApplyLive", All, Type.EmptyTypes)?.Invoke(null, null);           // wie beim Verlassen des Menues
        return true;
    }

    /// <summary>Wo der Spieler die Teile der Anzeige hat, und wie gross sie ist (Triforges Einstellung "Anzeige verschieben").</summary>
    internal readonly struct HudPlaces
    {
        public string HudLayout { get => Get("Display", "HudLayout", ""); set => Put("Display", "HudLayout", value); }
        /// <summary>Triforges "HUD layout": 0 wie das Original, 1 Herzen links, 2 Zaehler unten. Gibt es die Einstellung in dieser Version nicht, 0.</summary>
        public int HudStyle
        {
            get { var (g, v) = At("Display", "HudStyle"); return v?.PropertyType.IsEnum == true && g.GetValue(s_general.GetValue(null)) is { } from ? Convert.ToInt32(v.GetValue(from)) : 0; }
            set
            {
                var (_, v) = At("Display", "HudStyle");
                if (v?.PropertyType.IsEnum != true || HudStyle == value) return;
                Put("Display", "HudStyle", Enum.ToObject(v.PropertyType, value));
                s_redraw?.Invoke(null, null);
            }
        }
        public int HudSize { get => Get("Display", "HudSize", 100); set => Put("Display", "HudSize", value); }
    }

    private static void Put(string group, string name, object to)
    {
        var (g, v) = At(group, name);
        if (v != null && g.GetValue(s_general.GetValue(null)) is { } into) v.SetValue(into, to);
    }

    /// <summary>Helligkeit des fertigen Bildes, 1 = unveraendert. Triforge rechnet sie ganz am Schluss auf alles, auch auf die Fuellung.</summary>
    public static float Brightness => Math.Clamp(Get("Display", "Brightness", 100), 50, 150) / 100f;

    /// <summary>Ein Bildschirmeffekt (Roehre, Zeilen ...) verbiegt oder faerbt das fertige Bild: dann laesst sich das Licht nicht mehr daran messen.</summary>
    public static bool HasScreenEffect
    {
        get
        {
            string name = Get("Display", "ScreenEffect", "");
            return name.Length > 0 && (s_effect?.Invoke(null, new object[] { name }) is not int index || index > 0);
        }
    }

    /// <summary>Ein Filter glaettet das Bild des Spiels, bevor die Fuellung dazukommt: die letzten Pixel des Raums mischen sich mit dem Schwarz daneben.</summary>
    public static bool IsSoft => Get("Display", "Filter", "").ToLowerInvariant() is not ("" or "sharp");

    /// <summary>Triforges HD-Wasser mit seiner bewegten Oberflaeche.</summary>
    public static bool HdWater => Get("Effects", "Water", true) && Get("Effects", "WaterSurface", true);

    /// <summary>Triforges Lichteffekt: Lampen, dunkle Raeume.</summary>
    public static bool Lights => Get("Effects", "Lights", true);

    /// <summary>Raumlicht wie ueblich: Lampen und Stimmung an. Sonst ist der Raum so hell wie auf dem SNES.</summary>
    public static bool IsDim => !s_normal && Get("Effects", "Lights", true) && Get("Effects", "Ambience", true);

    // Triforges Effekt "Room ambience" dunkelt jeden Raum auf gut die Haelfte ab. Im Original sind alle Raeume des Palasts hell, die nicht dunkel sind
    // (dort gilt der Effekt ohnehin nicht): solange Link im Palast ist, ruht er. Nur der laufende Wert, die Einstellung des Spielers bleibt, wie sie ist
    private static readonly FieldInfo s_config = Find("Triforge.ZeldaGame.Config")?.GetField("Instance", All);
    private static readonly FieldInfo s_ambience = Find("Triforge.ZeldaGame.Config")?.GetField("EnhAmbience", All);
    private static bool s_normal;

    public static void Bright(bool palace)
    {
        if (!palace && !s_normal || s_ambience?.FieldType != typeof(bool) || s_config?.GetValue(null) is not { } config) return;
        s_normal = palace;
        bool want = !palace && Get("Effects", "Ambience", true);
        if ((bool)s_ambience.GetValue(config) != want) s_ambience.SetValue(config, want);
    }

    /// <summary>Nur fuer den Selbsttest: Triforges Lichtwerte dieses Bildes.</summary>
    public static string Scene => $"Stimmung={s_ambience?.GetValue(s_config?.GetValue(null))} " + string.Join(" ", new[] { "DarkRoom", "Ambience", "Ambient", "LightStrength", "LightR1", "LightR2", "LightX", "LightY", "FaceX", "FaceY" }
        .Select(n => $"{n}={Find("Triforge.Presentation.Hd.HdScene")?.GetField(n, All)?.GetValue(null)}"));

    /// <summary>Aendert sich, sobald im Menue etwas am Licht verstellt wird.</summary>
    public static int Mark => HashCode.Combine(Get("Effects", "Lights", true), Get("Effects", "LightStrength", 50), Get("Effects", "Ambience", true), Get("Effects", "Atmosphere", true), Get("Display", "Filter", ""), Brightness);

    /// <summary>Was vor der Helligkeit im Bild stand (Umkehrung von Triforges letztem Rechenschritt). Farbanteile 0 bis 255.</summary>
    public static Microsoft.Xna.Framework.Vector3 Before(Microsoft.Xna.Framework.Vector3 shown, float brightness)
    {
        if (brightness <= 1) return shown / brightness;
        float most = Math.Max(shown.X, Math.Max(shown.Y, shown.Z)) / 255f;
        return most <= 0 ? shown : shown * MathF.Pow(most, brightness - 1);
    }
}
