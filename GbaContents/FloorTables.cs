using System.Collections;
using System.Reflection;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Zwei Eingriffe in die Tabellen, aus denen Triforge das Schild mit der Etage zusammensetzt.
/// German Floor Fix: fuer die deutsche ROM benutzt Triforge (1.13 bis 1.15.2) die Tabellen der franzoesischen: "SK" statt "1S", und auf der Dungeonkarte fehlen die Etagen ebenso. Das Programm der
/// deutschen ROM (0C:E82C) ist das amerikanische, nur die Buchstaben sind andere. Also die drei Tabellen und das Merkmal wegnehmen, dann gelten die amerikanischen. Nur wenn genau die falschen Werte
/// dastehen: behebt Triforge es selbst, geschieht hier nichts mehr. Gefunden hat es der Chat von Broadcast Mode.
/// Leeres Schild: solange das Schild des GBA gilt (<see cref="FloorSign"/>), schreibt das Spiel an seine Stelle leere Kacheln. Zeit und Geraeusche bleiben die des Spiels.
/// </summary>
internal sealed class FloorTables(ModContext ctx)
{
    private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const string Base = "kHudFloorIndicator_Base", Ground = "kHudFloorIndicator_Ground";
    private static readonly string[] s_french = { Base, Ground, "kDungMapFloorsPal" };
    private static readonly byte[] s_wrong = { 0xAA, 0x24, 0x7F, 0x20, 0xAA, 0xA4, 0x20, 0x25 }, s_empty = { 0x7F, 0x20, 0x7F, 0x20, 0x7F, 0x20, 0x7F, 0x20 };

    private bool _looked, _told, _right = true;
    private IDictionary _tables, _made;
    private FieldInfo _revision, _has;
    private PropertyInfo _name;
    private ushort[][] _digits;
    private int _pal = -1;
    private readonly Dictionary<string, byte[]> _taken = new();          // was der Fix weggenommen hat
    private bool[] _marks;
    private Dictionary<string, byte[]> _before;                          // was vor den leeren Kacheln dastand
    private ushort[][] _digitsBefore;

    /// <summary>Triforge hat die falschen Tabellen geladen, oder der Fix hat sie weggenommen.</summary>
    public bool Wrong => _taken.Count > 0 || (_before != null ? French(_before[Base]) : Stands());
    /// <summary>In der Anzeige des Spiels stehen gerade leere Kacheln.</summary>
    public bool Empty => _before != null;

    private bool Look()
    {
        if (_looked) return _tables != null;
        _looked = true;
        var code = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Triforge.Game");
        Type Of(string name) => code?.GetType("Triforge.ZeldaGame." + name);
        _revision = Of("GameCode")?.GetField("s_revision", Any);
        (_has, _name) = (_revision?.FieldType.GetField("_has", Any), _revision?.FieldType.GetProperty("Name", Any));
        if (Of("CodeDifference") is { } kinds && Enum.TryParse(kinds, "PalFloorNames", out object pal)) _pal = Convert.ToInt32(pal);
        _digits = new[] { "kDungFloorIndicator_Gfx0", "kDungFloorIndicator_Gfx1" }.Select(n => Of("Hud")?.GetField(n, Any)?.GetValue(null) as ushort[]).ToArray();
        _made = Of("VersionTables")?.GetField("s_made", Any)?.GetValue(null) as IDictionary;
        if (_made != null && _name != null && _has?.FieldType == typeof(bool[]) && _digits.All(d => d != null)) _tables = Of("VersionTables").GetField("s_tables", Any)?.GetValue(null) as IDictionary;
        if (_tables == null) ctx.Log("Stockwerk: diese Fassung von Triforge laesst die Tabellen nicht aendern, das Schild bleibt, wie es ist");
        return _tables != null;
    }

    private bool Stands() => Look() && _pal >= 0 && _revision.GetValue(null) is { } now && (string)_name.GetValue(now) == "de" && French(_tables[Base] as byte[]);
    private static bool French(byte[] words) => words.AsSpan().SequenceEqual(s_wrong);

    /// <summary>Jedes Bild. right: die Tabellen der deutschen Fassung sollen stimmen; empty: das Spiel soll kein Schild zeigen.</summary>
    public void Frame(bool right, bool empty)
    {
        if (!Look()) return;
        if (!empty || right != _right) Fill();                                           // erst das Leere weg, dann steht dort wieder, was das Spiel hatte
        _right = right;
        if (right && _before == null && Stands())
        {
            _marks = (bool[])_has.GetValue(_revision.GetValue(null));
            _taken.Clear();
            foreach (string n in s_french) if (_tables[n] is byte[] was) { _taken[n] = was; Write(n, null); }
            _marks[_pal] = false;
            if (!_told) { _told = true; ctx.Log("German Floor Fix: Triforges franzoesische Tabellen sind weg, es gelten die der deutschen ROM"); }
        }
        else if (!right && _taken.Count > 0 && _before == null)
        {
            foreach (var (n, was) in _taken) Write(n, was);
            _marks[_pal] = true;
            _taken.Clear();
        }
        if (empty && _before == null)
        {
            _before = new[] { Base, Ground }.ToDictionary(n => n, n => _tables[n] as byte[]);
            _digitsBefore = _digits.Select(d => (ushort[])d.Clone()).ToArray();
            foreach (string n in _before.Keys) Write(n, s_empty);
            foreach (var d in _digits) Array.Fill(d, (ushort)0x207F);
        }
    }

    // Die Tabellen des Spiels wieder hinlegen
    private void Fill()
    {
        if (_before == null) return;
        foreach (var (n, was) in _before) Write(n, was);
        for (int i = 0; i < _digits.Length; i++) _digitsBefore[i].CopyTo(_digits[i], 0);
        _before = null;
    }

    private void Write(string name, byte[] bytes)
    {
        if (bytes == null) _tables.Remove(name); else _tables[name] = bytes;
        foreach (var key in _made.Keys.Cast<string>().Where(k => k.StartsWith(name)).ToArray()) _made.Remove(key);      // was Triforge daraus schon gemacht hat
    }
}
