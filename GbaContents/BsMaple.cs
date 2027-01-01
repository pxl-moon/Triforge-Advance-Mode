using System.Reflection;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// "Maple im BS-Zauberladen" (Wunsch von pxl_moon): Maple steht mit unserem Bild auch im Zauberladen von Broadcast Mode. Der Stand gehoert Broadcast Mode (Feld _guest, Eigenschaft MapleHere)
/// und wird hier nur gelesen und gestellt, damit beide Menues dasselbe zeigen. Deshalb steht er nicht in unseren Voreinstellungen. Der Hauptschalter bleibt Maple.On, den Broadcast Mode liest und stellt.
/// </summary>
internal static class BsMaple
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static object s_guest;
    private static PropertyInfo s_here;

    /// <summary>Broadcast Mode laeuft und kennt den Schalter (seit 0.2.2). Erst suchen, wenn jemand fragt: es kann nach uns geladen werden.</summary>
    public static bool Runs
    {
        get
        {
            if (!Game.Mods.IsRunning("BroadcastMode", null)) return false;
            if (s_here != null) return true;
            s_guest = Game.Mods.Find("BroadcastMode") is { } mod ? mod.GetType().GetField("_guest", Any)?.GetValue(mod) : null;
            s_here = s_guest?.GetType().GetProperty("MapleHere", Any) is { CanRead: true, CanWrite: true } here && here.PropertyType == typeof(bool) ? here : null;
            return s_here != null;
        }
    }

    public static bool On { get => Runs && (bool)s_here.GetValue(s_guest); set { if (Runs) s_here.SetValue(s_guest, value); } }
}
