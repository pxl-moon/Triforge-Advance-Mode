using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die Voreinstellungen ganz oben im Menue: sie stellen alle Schalter der Mod auf einmal. Welche gilt, wird aus den Schaltern gelesen und nirgends gemerkt:
/// wer danach einen umstellt, ist von selbst bei "Custom", und seine Auswahl kommt von dort auch wieder zurueck.
/// </summary>
internal sealed class Presets(ModContext ctx)
{
    internal enum Kind { New, Gba, Custom }

    private readonly record struct Line(string Name, Func<int> Get, Action<int> Set, int New, int Gba);
    private readonly List<Line> _lines = new();

    /// <summary>Ein Schalter und wo er bei "Only New Content" und bei "GBA Mode" steht.</summary>
    public Presets Add(string name, Func<bool> get, Action<bool> set, bool fresh, bool gba) => Add(name, () => get() ? 1 : 0, v => set(v != 0), fresh ? 1 : 0, gba ? 1 : 0);
    public Presets Add(string name, Func<int> get, Action<int> set, int fresh, int gba) { _lines.Add(new Line(name, get, set, fresh, gba)); return this; }

    public Kind Now => _lines.All(l => l.Get() == l.New) ? Kind.New : _lines.All(l => l.Get() == l.Gba) ? Kind.Gba : Kind.Custom;

    public void Choose(Kind kind)
    {
        var now = Now;
        if (kind == now) return;
        if (now == Kind.Custom) ctx.Settings.Set("OwnChoice", string.Join(";", _lines.Select(l => $"{l.Name}={l.Get()}")));
        var own = kind != Kind.Custom ? null : ctx.Settings.Get("OwnChoice", "").Split(';').Select(p => p.Split('=')).Where(p => p.Length == 2 && int.TryParse(p[1], out _)).ToDictionary(p => p[0], p => int.Parse(p[1]));
        // der Reihe nach: der Schriftzug ueber den Herzen wird fuer beide Anzeigen getrennt gemerkt und kommt deshalb nach dem GBA HUD
        foreach (var line in _lines)
        {
            int to = kind == Kind.New ? line.New : kind == Kind.Gba ? line.Gba : own.TryGetValue(line.Name, out int mine) ? mine : line.Get();
            if (line.Get() != to) line.Set(to);
        }
        ctx.Log($"Voreinstellung {kind}, jetzt {Now}");
    }

    /// <summary>
    /// Ein Schalter, der erst spaeter zu "Only New Content" dazukam. Wer die Voreinstellung schon hatte, kann ihn noch als "aus" gespeichert haben (beim Wechsel aus dem
    /// GBA Mode): er wird dann ein einziges Mal eingeschaltet. Wer sonst etwas Eigenes eingestellt hat, behaelt es, und wer ihn spaeter ausschaltet, auch.
    /// </summary>
    public void Joined(string name)
    {
        if (ctx.Settings.Get("Joined" + name, false)) return;
        ctx.Settings.Set("Joined" + name, true);
        var late = _lines.Find(l => l.Name == name);
        if (late.Get() == late.New || _lines.Any(l => l.Name != name && l.Get() != l.New)) return;
        late.Set(late.New);
        ctx.Log($"{name} gehoert jetzt zu Only New Content und ist an");
    }

    /// <summary>
    /// Eine neue Version bringt neue Schalter mit: sie stehen danach wie in der Voreinstellung, der die Auswahl des Spielers am naechsten ist. Bei der ersten Version, die das tut,
    /// wird ausserdem festgeschrieben, was bis dahin nur dem GBA HUD folgte (followers): von da an springt beim Umschalten des HUD nichts anderes mehr mit um.
    /// </summary>
    public void Grow(string before, string[] followers)
    {
        const string Key = "PresetLines";
        string kept = ctx.Settings.Get(Key, ""), now = string.Join(" ", _lines.Select(l => l.Name));
        if (kept == now) return;
        if (kept == "") foreach (string name in followers) { var line = _lines.Find(l => l.Name == name); line.Set(line.Get()); }
        var known = (kept == "" ? before : kept).Split(' ').ToHashSet();
        bool gba = _lines.Count(l => known.Contains(l.Name) && l.Get() != l.Gba) < _lines.Count(l => known.Contains(l.Name) && l.Get() != l.New);
        foreach (var line in _lines.Where(l => !known.Contains(l.Name)))
        {
            int to = gba ? line.Gba : line.New, was = line.Get();
            line.Set(to);                                         // immer aufschreiben, damit er von keinem anderen Schalter mehr abhaengt
            if (was != to) ctx.Log($"Neuer Schalter {line.Name} steht auf {to} wie bei {(gba ? Kind.Gba : Kind.New)}");
        }
        // die gemerkte eigene Auswahl bekommt sie auch, so wie es dort am naechsten liegt
        string own = ctx.Settings.Get("OwnChoice", "");
        if (own != "")
        {
            var mine = own.Split(';').Select(p => p.Split('=')).Where(p => p.Length == 2 && int.TryParse(p[1], out _)).ToDictionary(p => p[0], p => int.Parse(p[1]));
            bool near = _lines.Count(l => mine.TryGetValue(l.Name, out int v) && v != l.Gba) < _lines.Count(l => mine.TryGetValue(l.Name, out int v) && v != l.New);
            ctx.Settings.Set("OwnChoice", string.Join(";", _lines.Select(l => $"{l.Name}={(mine.TryGetValue(l.Name, out int v) ? v : near ? l.Gba : l.New)}")));
        }
        ctx.Settings.Set(Key, now);
        ctx.Log($"Voreinstellung nach der neuen Version: {Now}");
    }

    /// <summary>Welche Schalter anders stehen als in einer Voreinstellung.</summary>
    public string Differs(Kind kind) => string.Join(" ", _lines.Where(l => l.Get() != (kind == Kind.Gba ? l.Gba : l.New)).Select(l => $"{l.Name}={l.Get()}"));
}
