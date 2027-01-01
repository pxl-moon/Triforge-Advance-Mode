using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Wo das Bild des GBA senkrecht steht ("Original", 240 x 160). Die Kamera folgt Link in der ROM wie im SNES-Spiel, aber der Abstand zum oberen Bildrand ist nicht
/// ueberall gleich: Beim Betreten setzt ihn die Eingangstabelle (Link auf Zeile 76, in rund 30 Haeusern und Hoehlen auf 92), nach einer Tuer oben oder unten ist er 76,
/// draussen kommt er aus der Tabelle der Ausgaenge (63, 65, 71), und ein Gebietswechsel zu Fuss setzt ihn neu (nach oben 65, nach unten 71). Triforges eigene Kamera
/// bleibt unberuehrt; hier wird nur mitgezaehlt, welcher Abstand gerade gilt.
/// </summary>
internal sealed class GbaCamera
{
    private const int Doors = 0x58, Up = 76, Down = 82, Entered = 87, SpecialArea = 0x80, Room = 224 - 160, AfterDoor = 0x78;

    private readonly ModContext _ctx;
    private int[] _entrances = Array.Empty<int>();
    private (int Room, int Area, int Camera)[] _exits = Array.Empty<(int, int, int)>();
    private (int Area, int Camera)[] _landings = Array.Empty<(int, int)>();
    private int _outside = Up, _before = Up, _inside = Entered, _entrance = -2, _after, _area = -1;
    private bool _wasIn, _shown;
    private float _down;
    private int _top;
    private string _told;

    public GbaCamera(ModContext ctx) => _ctx = ctx;

    public void Set(GbaPack rom)
    {
        var all = rom.Camera().Select(w => (int)w).ToArray();
        int exits = GbaRom.EntrancesThere, landings = exits + 3 * GbaRom.ExitsThere;
        _entrances = all[..exits];
        _exits = Enumerable.Range(0, GbaRom.ExitsThere).Select(n => (all[exits + 3 * n], all[exits + 3 * n + 1], all[exits + 3 * n + 2])).ToArray();
        _landings = Enumerable.Range(0, GbaRom.LandingsThere).Select(n => (all[landings + 2 * n], all[landings + 2 * n + 1])).ToArray();
        (_entrance, _area) = (-2, -1);
    }

    /// <summary>Ab hier zaehlt Triforge die Eingaenge, die Mods hinzufuegen; die ROM hat dort ihre eigenen (85 Palast, 88 das neue Haus).</summary>
    public const int Added = 0x85;

    /// <summary>Die Nummer des Eingangs in der ROM; -1: dort gibt es ihn nicht.</summary>
    public Func<int, int> Original { private get; set; } = n => n;

    /// <summary>Die Zeile der Welt am oberen Rand des GBA-Bilds.</summary>
    public int Top { get; private set; }

    /// <summary>Jedes Bild, auch wenn das Bildformat aus ist: der Abstand haengt davon ab, woher Link kam.</summary>
    public void Frame()
    {
        var m = Game.Memory;
        bool inside = m.player_is_indoors != 0;
        int top = m.BG2VOFS_copy2, limit = (m.camera_y_coord_scroll_low - top) & 0x1FF;
        if (inside) Inside(m, limit); else Outside(m);
        _wasIn = inside;
        int border = inside ? _inside : _outside;
        // Triforges Kamera zaehlt genau mit, solange sie sich bewegen kann; am Rand ihres Bilds bleibt sie stehen, und die des GBA laeuft weiter
        int link = m.link_y_coord - (m.allow_scroll_z != 0 && m.link_z_coord != 0xFFFF ? m.link_z_coord : 0);
        int there = Math.Clamp(top + limit, link + 9, link + (inside ? 13 : 17));
        int down = Math.Clamp(there - border, top, top + Room) - top, step = top - _top;
        // Schwenk in den naechsten Raum oder ins naechste Gebiet: das Bild des SNES wandert 224 Zeilen, das des GBA 160, also rutscht dieses dabei gleichmaessig an den anderen Rand
        bool shown = m.main_module_index is 7 or 9 or 11 or 14 or 15 or 16, near = shown && _shown && Math.Abs(step) <= 16;       // sonst wird gerade geladen: gleich an die neue Stelle
        _shown = shown;
        int was = Top, fast = Math.Max(6, Math.Abs(step));
        if (near && m.submodule_index != 0) _down = Math.Clamp(_down - step * Room / 224f, 0, Room);
        else _down = near ? Math.Clamp(was + Math.Clamp(top + down - was, -fast, fast) - top, 0, Room) : down;       // ein Treffer versetzt Link ruckartig, das Bild rueckt ruhig nach
        Top = top + (int)MathF.Round(_down);
        if (Game.Launch.Has("GBA_KAMERA") && Math.Abs(Top - was) > 8 && Game.Memory.INIDISP_copy > 3)
            _ctx.Log($"KAMERASPRUNG {Top - was}, SNES {step}, Modul {m.main_module_index}/{m.submodule_index}, Link {m.link_y_coord}, Bild {Top}");
        _top = top;
        if (Game.Launch.Has("GBA_KAMERA") && $"{(inside ? "drin" : "draussen")} Raum {m.dungeon_room_index:X} Eingang {m.which_entrance:X} Gebiet {m.overworld_screen_index:X}{(inside ? $" SNES {limit}" : "")} GBA {border}" is var now && now != _told)
            _ctx.Log($"KAMERA {_told = now}, Link {m.link_y_coord}, SNES-Bild ab {top}, GBA-Bild ab {Top}, SNES {limit}, Modul {m.main_module_index}/{m.submodule_index}");
    }

    private void Inside(GameMemory m, int limit)
    {
        int entrance = Game.Launch.Has("GBA_EINGANG") ? Convert.ToInt32(Game.Launch.Get("GBA_EINGANG"), 16) : Original(m.which_entrance);       // Testschalter
        if (!_wasIn || entrance != _entrance)
        {
            _entrance = entrance;
            _inside = (uint)entrance < _entrances.Length ? _entrances[entrance] : Entered;
            _after = 0;
        }
        bool plays = m.main_module_index == 7 && m.submodule_index == 0;
        _after = plays && limit == AfterDoor ? _after + 1 : 0;
        if (_after == 4) _inside = Doors;       // eine Tuer oben oder unten hat auch Triforges Abstand neu gesetzt; einzelne Bilder koennen daneben liegen
    }

    private void Outside(GameMemory m)
    {
        int area = m.overworld_screen_index & 0xFF, before = _area;
        _area = area;
        if (_wasIn || before < 0) { _outside = Exit(m.dungeon_room_index, area); return; }
        if (area == before || (area ^ before) == 0x40) return;                                    // der Spiegel laesst alles, wie es ist
        if (area >= SpecialArea) { _before = _outside; _outside = Exit(m.dungeon_room_index, area); }
        else if (before >= SpecialArea) _outside = _before;
        else if (m.main_module_index is not (9 or 11) || m.submodule_index >= 0x20) _outside = _landings.Where(l => l.Area == area).Select(l => l.Camera).DefaultIfEmpty(_outside).First();
        else if (m.submodule_index != 0 && m.overworld_screen_transition < 2) _outside = m.overworld_screen_transition == 0 ? Up : Down;       // auf der nahtlosen Karte gibt es keinen Wechsel
    }

    private int Exit(int room, int area) => _exits.Where(e => e.Room == room && e.Area == area).Concat(_exits.Where(e => e.Area == area)).Select(e => e.Camera).DefaultIfEmpty(_outside).First();
}
