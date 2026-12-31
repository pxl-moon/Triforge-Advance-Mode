using System.Collections.Generic;
using System.Linq;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Besiegte Gegner bleiben weg, solange ihr Raum unter den letzten vier ist; kommt ein fuenfter dazu, kehren die des aeltesten zurueck
/// (Europa CC0CA, im Spiel genauso). Hier fuehrt die Mod die Liste selbst: jede Tuer des Palasts ist fuer das Spiel ein neuer Eintritt in
/// den Dungeon, und der vergisst alles. Gezaehlt werden die Raeume des Originals, auch wenn die Mod einen in zwei teilt.
/// Beim Laden sieht das GBA nur die ersten acht Plaetze der Figurenliste an (Europa CC52C liest ein Byte): wer weiter hinten steht, kommt
/// immer wieder, in der Halle drei Stalfos und die beiden Ritter.
/// </summary>
internal sealed class Fallen(GbaContentsMod mod, ModContext ctx)
{
    private readonly record struct One(string Part, int Place);       // Platz in der Figurenliste der ROM
    private readonly record struct Seen(One Who, int State, int Type);

    private readonly List<string> _rooms = new();       // der juengste vorn; wer schon drin ist, behaelt seinen Platz
    private readonly HashSet<One> _gone = new();
    private readonly Dictionary<int, Seen> _seen = new();
    private readonly Dictionary<int, int> _own = new();        // die Like Likes sind Figuren der Mod: an der Stelle, wo sie anfangen, erkennt man ihren Platz
    private readonly Dictionary<string, ushort> _pots = new();      // leere Kruege: bis zum naechsten Eintritt (Europa 93556, geleert nur in 79ADA)
    private ushort _pegs;                                          // blaue und rote Pfloecke, ebenso (79AE8): ein Kristall in 79 stellt auch die in BD um
    private bool _loading;

    private static string Room(string part) => part[..2];

    public void Enter(GbaContentsMod.Place p)
    {
        string part = p.Part.Name;
        // wer durch den Eingang kommt, mit dem Spiegel oder nach dem Tod, beginnt neu
        if (part == Palace.Entrance && (Game.Link.Y & 511) > 440) Restart();
        Visit(Room(part));
        if (_pots.TryGetValue(part, out ushort empty)) Game.Memory.Set_pots_revealed_in_room((int)p.Id, empty);
        Game.Memory.orange_blue_barrier_state = _pegs;
        _seen.Clear();
        _own.Clear();
        _loading = true;
        if (Game.Launch.Has("GBA_TEST") || Game.Launch.Has("GBA_TOUR")) ctx.Log($"RAEUME {string.Join(" ", _rooms)}, besiegt " + string.Join(" ", _gone.Select(o => $"{o.Part}:{o.Place}")));
    }

    private void Visit(string room)
    {
        if (_rooms.Contains(room)) return;
        _rooms.Insert(0, room);
        if (_rooms.Count > 4) { _gone.RemoveWhere(o => Room(o.Part) == _rooms[4]); _rooms.RemoveAt(4); }
    }

    public void Frame()
    {
        if (mod.Here is not { } p) { Restart(); return; }
        if (_loading)
        {
            // das Warp-Feld meldet den Raum, bevor es ihn laedt
            if (Game.Memory.dungeon_room_index2 == (int)p.Id && Game.Memory.Get_dungeon_room_history(0) == (int)p.Id)
                foreach (var s in Listed(p).Where(s => _gone.Contains(new(p.Part.Name, Place(p, s))))) s.Remove();
            if (!Game.World.IsPlaying) return;
            _loading = false;
        }
        if (!Game.World.IsPlaying) return;
        Visit(Room(p.Part.Name));           // nach einem geladenen Spielstand steht er noch nicht darin
        _pegs = Game.Memory.orange_blue_barrier_state;
        if (Game.Memory.Get_pots_revealed_in_room((int)p.Id) is > 0 and var pots) _pots[p.Part.Name] = pots;
        var now = Listed(p).ToDictionary(s => s.Slot, s => new Seen(new(p.Part.Name, Place(p, s)), (int)s.State, (int)s.GameType));
        foreach (var (slot, was) in _seen)
            if (Ends(was) && !(now.TryGetValue(slot, out var same) && same == was)) _gone.Add(was.Who);
        _seen.Clear();
        foreach (var (slot, one) in now) _seen[slot] = one;
    }

    /// <summary>Alles vergessen: ein neuer Eintritt oder ein geladener Spielstand.</summary>
    public void Restart() { mod.ForgetShield(); _rooms.Clear(); _gone.Clear(); _seen.Clear(); _pots.Clear(); _pegs = 0; }

    // so vermerkt es das Spiel: gestorben, hinuntergefallen, oder ein Gegenstand des Raums ist eingesammelt
    private static bool Ends(Seen s) => s.State is 1 or 5 or 6 || s.Type is >= 0xD8 and <= 0xE6;

    // Figuren aus der Liste des Raums, die das Spiel sich merkt
    private Sprite[] Listed(GbaContentsMod.Place p) => Game.Actors.OfType<Sprite>().Where(s => s.Exists && Place(p, s) is >= 0 and < 8).ToArray();

    private int Place(GbaContentsMod.Place p, Sprite s)
    {
        if (s.ModType == null)
            return s.Slot < 16 && Game.Memory.Get_sprite_N(s.Slot) is var n && n < p.Listed.Count && (Game.Memory.Get_sprite_defl_bits(s.Slot) & 1) == 0 ? p.Listed[n] : -1;
        if (s.ModType is not LikeLike) return -1;
        if (!_own.TryGetValue(s.Slot, out int place)) _own[s.Slot] = place = p.LikeLikes.TryGetValue((s.X >> 4 & 31, s.Y >> 4 & 31), out int own) ? own : -1;
        return place;
    }
}
