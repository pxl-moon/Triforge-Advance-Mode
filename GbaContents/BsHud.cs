using System.Reflection;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die Anzeige der Sendung aus Broadcast Mode (dort Feld _hud), hier nur gelesen und an- oder ausgewaehlt: es gilt immer nur ein HUD. Gezeichnet und gelegt wird sie dort.
/// Gelesen werden On (sie gilt gerade an diesem Ort), Chosen (ausgewaehlt) und MeterLies (die Magieleiste liegt, auch ohne das uebrige HUD). Die Namen sind abgesprochen.
/// </summary>
internal static class BsHud
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static object s_hud;
    private static PropertyInfo s_chosen;
    private static Func<bool> s_on, s_lies;
    private static bool s_without;

    /// <summary>Broadcast Mode laeuft und hat eine eigene Anzeige. Erst suchen, wenn jemand fragt: es kann nach uns geladen werden.</summary>
    public static bool Runs
    {
        get
        {
            if (s_without || !Game.Mods.IsRunning("BroadcastMode", null)) return false;
            if (s_hud != null) return true;
            if (Game.Mods.Find("BroadcastMode") is not { } mod || mod.GetType().GetField("_hud", Any) is not { } field) { s_without = Game.Mods.Find("BroadcastMode") != null; return false; }
            if (field.GetValue(mod) is not { } hud) return false;
            Func<bool> Reads(string name) => hud.GetType().GetProperty(name, Any) is { CanRead: true } p && p.PropertyType == typeof(bool) ? p.GetMethod.CreateDelegate<Func<bool>>(hud) : null;
            s_chosen = hud.GetType().GetProperty("Chosen", Any) is { CanRead: true, CanWrite: true } chosen && chosen.PropertyType == typeof(bool) ? chosen : null;
            (s_on, s_lies) = (Reads("On"), Reads("MeterLies"));
            if (s_on == null || s_chosen == null) { s_without = true; return false; }
            s_hud = hud;
            return true;
        }
    }

    /// <summary>Sie gilt gerade, an diesem Ort und zu dieser Zeit.</summary>
    public static bool On => s_test != null ? Tested : Runs && s_on();
    public static bool MeterLies => Runs && s_lies?.Invoke() == true;
    public static bool Chosen { get => Runs && (bool)s_chosen.GetValue(s_hud); set { if (Runs && Chosen != value) s_chosen.SetValue(s_hud, value); } }

    // Testschalter --GBA_RUHT=von,bis: in diesen Bildern tut unsere Anzeige so, als gaelte die der Sendung
    private static readonly int[] s_test = Game.Launch.Has("GBA_RUHT") ? Game.Launch.Get("GBA_RUHT").Split(',').Select(int.Parse).ToArray() : null;
    private static int s_frame;
    public static void Count() => s_frame++;
    private static bool Tested => s_frame >= s_test[0] && s_frame < s_test[1];
}
