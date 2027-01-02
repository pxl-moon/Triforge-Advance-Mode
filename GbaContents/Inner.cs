using System.Reflection;

namespace GbaContents;

/// <summary>Ablaeufe und Tabellen des Spiels, fuer die Triforges Schnittstelle keinen Weg hat. Fehlt nach einem Update etwas, kommt null zurueck und der Teil bleibt aus.</summary>
internal static class Inner
{
    private const BindingFlags All = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly Assembly s_game = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Triforge.Game");

    private static Type In(string type) => s_game?.GetType("Triforge.ZeldaGame." + type);
    public static MethodInfo Method(string type, string name, int takes) => In(type)?.GetMethods(All).FirstOrDefault(m => m.Name == name && m.GetParameters().Length == takes);
    public static FieldInfo Field(string type, string name) => In(type)?.GetField(name, All);
    public static Array Table(string type, string name) => In(type)?.GetField(name, All)?.GetValue(null) as Array;

    /// <summary>Ein Wert aus einer Tabelle, deren Zeilen mehrere Felder haben.</summary>
    public static int Get(Array table, int row, string field) { var line = table.GetValue(row); return Convert.ToInt32(line.GetType().GetField(field).GetValue(line)); }

    public static void Put(Array table, int row, string field, int value)
    {
        var line = table.GetValue(row);
        var at = line.GetType().GetField(field);
        at.SetValue(line, Convert.ChangeType(value, at.FieldType));
        table.SetValue(line, row);
    }
}
