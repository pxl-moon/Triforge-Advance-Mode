using System.Reflection;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Ist Link in der Welt einer anderen Mod? Dort ruhen die Spielregeln vom GBA: sie gehoeren zum normalen Spiel. Broadcast Mode spielt zum Teil in Raeumen des
/// normalen Spiels, deshalb gilt zusaetzlich sein eigenes Wort dafuer (BroadcastMod.InPast, Gear.On).
/// </summary>
internal static class Abroad
{
    private static Func<bool> s_past, s_gear;
    private static bool s_asked;

    public static bool Now => Game.World.ModWorld != null || Past();

    private static bool Past()
    {
        if (!Game.Mods.IsRunning("BroadcastMode", null)) return false;
        if (!s_asked)
        {
            s_asked = true;
            const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            if (Game.Mods.Find("BroadcastMode") is { } mod)
            {
                if (mod.GetType().GetProperty("InPast", All) is { } past && past.PropertyType == typeof(bool)) s_past = () => past.GetValue(mod) is true;
                // auf der Reise traegt Link die Ausruestung der Zukunft etwas laenger oder frueher, als er dort ist
                if (mod.GetType().Assembly.GetType("Broadcast.Gear")?.GetProperty("On", All) is { } gear && gear.PropertyType == typeof(bool) && gear.GetMethod is { IsStatic: true }) s_gear = gear.GetMethod.CreateDelegate<Func<bool>>();
            }
        }
        return s_past?.Invoke() == true || s_gear?.Invoke() == true;
    }
}
