using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die Raetsel des Palasts: Fallgitter, Bodenschalter, Sternfelder, Kruege, Pfloecke, die erscheinende Treppe und der fallende Boden.
/// Welche es in welchem Raum gibt, steht in den Marken der Raumkoepfe der ROM (Europa: Tabelle 154290; 40, 41 und 42 hat nur der GBA).
/// Jeder Raum ist zweimal gelesen: wie Link ihn antrifft (Read) und mit allem Veraenderlichen im anderen Zustand (Other).
/// Aendert sich etwas, kommt der Ausschnitt aus dem anderen Bild.
/// </summary>
internal sealed class Puzzles
{
    /// <summary>Ein Ausschnitt in Kacheln.</summary>
    internal readonly record struct Patch(int X, int Y, int Wide, int High);

    private sealed class Gate { public string Part; public Patch At; public bool Up, Open; }

    private const string StairsKey = "TreppeE9a";
    private readonly GbaContentsMod _mod;
    private readonly ModContext _ctx;
    private readonly HashSet<(string Part, Patch At)> _changed = new();
    private readonly List<Gate> _gates = new();
    private List<Palace.Pot> _pots = new();
    private readonly List<(int X, int Y, int Step)> _falling = new();
    private readonly ModImage _black = new(16, 16, Enumerable.Repeat(0xFF000000u, 256).ToArray());
    private GbaContentsMod.Place _p;
    private bool _stars, _switch, _stairs;
    private int _pegs, _tile, _wait, _x, _y, _age;
    private bool _foes;                       // in 79b war seit dem Betreten noch ein Gegner da
    // die Gitter gehoeren zum ganzen Raum der ROM, der Boss- und der Schwertraum teilen sie sich
    private int _room = -1, _step;
    private bool _down, _due, _closing, _walked;
    private List<Gate> _moving;
    private readonly Dictionary<string, List<Palace.Pot>> _left = new();       // die Kruege der Teile, in denen Link schon war

    public Puzzles(GbaContentsMod mod, ModContext ctx) => (_mod, _ctx) = (mod, ctx);

    /// <summary>
    /// Link hat einen Teil betreten. Kommt er aus einem anderen Raum der ROM, steht alles wieder am Anfang; aus dem anderen Teil desselben Raums
    /// (Bossraum und Schwertraum zum Beispiel) bleibt alles, wie er es verlassen hat, denn dort laedt das Original nichts neu.
    /// </summary>
    public void Enter(GbaContentsMod.Place p)
    {
        string name = p.Part.Name;
        bool same = p.Part.Room == _room;
        Release();
        (_p, _room, _age, _switch, _foes) = (p, p.Part.Room, 0, false, false);
        if (!same)
        {
            foreach (var (part, at) in _changed.ToArray()) if (_mod.Of(part) is { } was) Picture(was, at, false);
            _changed.Clear(); _falling.Clear(); _left.Clear(); _gates.Clear();
            _stars = false;
            _tile = 0;
            foreach (var part in Palace.Parts.Where(q => q.Room == _room))
                foreach (var door in Palace.Gates(part.Name))
                    _gates.Add(new Gate { Part = part.Name, At = new Patch(door.X - 1, door.Side == Facing.Up ? 36 : 59, 4, 3), Up = door.Side == Facing.Up });
            // ROM 8208C: offen ist beim Laden nur das Gitter, durch das Link gerade kommt. Dann fallen sie zu, sobald er drin ist (6DE34, 6E414)
            var through = _gates.Find(g => g.Part == name && !g.Up && Near(g.At));
            if (through != null) through.Open = true;
            _down = through == null;
        }
        _due = !_down;
        foreach (var gate in _gates) if (gate.Part == name) Swap(gate.At, gate.Open);
        if (!_left.TryGetValue(name, out var pots))
        {
            _left[name] = pots = new(p.Pots);
            if (name == "79b") { (_x, _y) = (Palace.Ring.X, Palace.Ring.Y); _wait = 0x40; }
        }
        _pots = pots;
        _stairs = name == "E9a" && _ctx.FileData.Get(StairsKey, 0) != 0;
        if (_stairs) foreach (var at in Palace.HiddenStairs) Swap(at, true);
        _pegs = Game.Memory.orange_blue_barrier_state & 1;
        foreach (var at in p.Pegs) Swap(at, _pegs != 0);
    }

    /// <summary>Link ist nicht mehr im Palast, oder ein Spielstand wurde geladen.</summary>
    public void Leave() { Release(); _room = -1; }

    // ROM 81C7C: ein Gitter braucht 16 Bilder, nach 4 ist es halb, nach 8 ganz zu oder offen. So lange steht Link still
    private void Move(bool closing)
    {
        (_step, _closing, _down, _moving) = (1, closing, closing, _gates.Where(g => g.Open == closing).ToList());
        Game.Memory.flag_is_link_immobilized = 1;
    }

    private void Release()
    {
        if (_step > 0) Game.Memory.flag_is_link_immobilized = 0;
        _step = 0;
    }

    private void Gates()
    {
        if (_step > 0)
        {
            Game.Memory.flag_is_link_immobilized = 1;
            if (++_step == 5) foreach (var gate in _moving) if (gate.Part == _p.Part.Name) Halfway(gate.At);
            if (_step == 9)
                foreach (var gate in _moving)
                {
                    gate.Open = !_closing;
                    if (gate.Part == _p.Part.Name) Swap(gate.At, gate.Open);
                    Log($"Gitter {(gate.Open ? "auf" : "zu")} bei {gate.At.X},{gate.At.Y}{(gate.Part == _p.Part.Name ? "" : " in " + gate.Part)}");
                }
            if (_step == 9 && _moving.Count > 0) Game.Sound.PlayEffect(_closing ? SoundEffect.DoorShut : SoundEffect.DoorOpen);
            if (_step == 17) Release();
            return;
        }
        if (_gates.Count == 0) return;
        string name = _p.Part.Name;
        if (_due)
        {
            if (_mod.Arrival.Walking) return;                           // es faellt erst hinter Link zu
            if (name == "ECb" && _mod.Bosses.IsWaiting) return;         // wie im SNES-Spiel: erst wenn Blind sich zeigt
            _due = false;
            Move(true);
            return;
        }
        string boss = Array.Find(Palace.BossRooms, b => _gates[0].Part[..2] == b[..2]);
        if (boss != null || _room == 0x79)
        {
            if (name == "79b" && _age > 4 && !_foes && !AllBeaten()) _foes = true;
            // Marken 15 und 25 (Boss besiegt) und 03 (alle Gegner in 79b besiegt)
            if (!_down || !(boss != null ? _mod.Bosses.IsBeaten(boss) : name == "79b" && _age > 30 && AllBeaten())) return;
            Game.Sound.PlayEffect(SoundEffect.Secret);
            if (boss == null && _foes) Deeds.Tell("cleared");
            Move(false);
        }
        else if (_switch == _down) Move(!_switch);                      // Marken 16 und 42: offen, solange der Schalter gedrueckt ist
    }

    private void Halfway(Patch at)
    {
        if (_p.Halves.Find(h => h.X == at.X && h.Y == at.Y) is not { } half) return;
        Game.World.Tiles.SetPictureInRoom(_p.Id, at.X * 8, at.Y * 8, new ModImage(32, 24, half.Ground), 0, TileLayer.Ground);
        Game.World.Tiles.SetPictureInRoom(_p.Id, at.X * 8, at.Y * 8, new ModImage(32, 24, half.Above), 0, TileLayer.Top);
    }

    private static (int X, int Y) Feet => ((Game.Link.X & 511) + 8, (Game.Link.Y & 511) + 16);

    private static bool Near(Patch at)
    {
        var (x, y) = Feet;
        return x > at.X * 8 - 8 && x < (at.X + at.Wide) * 8 + 8 && y > at.Y * 8 - 12 && y < (at.Y + at.High) * 8 + 14;
    }

    public void Frame(GbaContentsMod.Place p)
    {
        if (_p != p || !Game.World.IsPlaying) return;
        // das Spiel laedt die Kachelarten erst nach dem Betreten und macht dabei zu, was Enter geoeffnet hat: Gitter besiegter Bosse, die Treppe in E9a, Pfloecke
        if (++_age <= 2) foreach (var (part, at) in _changed) if (part == p.Part.Name) Solid(at, true);
        // solange Link durch die Tuer hereinlaeuft, haelt ihn im Original nichts auf, auch kein geschlossenes Gitter
        if (_mod.Arrival.Walking || _walked) foreach (var gate in _gates) if (gate.Part == p.Part.Name) Solid(gate.At, _mod.Arrival.Walking || gate.Open);
        _walked = _mod.Arrival.Walking;
        Arrows(_pots.Count > 0);
        GoldenSword(_pots.Count > 0);
        Lifted();
        Switch();
        Stars();
        Pegs();
        if (p.Part.Name == "E9a" && !_stairs && _age > 30 && AllBeaten()) Appear();
        if (p.Part.Name == "79b") Fall();
        Gates();
    }

    internal static bool AllBeaten() => !Game.Actors.OfType<Sprite>().Any(s => s.Exists && s.IsAlive && s.Kind == ActorKind.Enemy);

    // Wo ein Pfeil trifft (je Flugrichtung) und wo das Schwert trifft (je Hieb und Blickrichtung), in Pixeln: Tabellen der ROM
    private static readonly int[] s_arrowX = { 8, 8, 0, 16, 4, 4, 0, 16, 4, 4, 4, 12, 12, 12, 4, 12 }, s_arrowY = { 0, 16, 5, 5, 0, 16, 4, 4, 4, 12, 5, 5, 4, 12, 12, 12 };
    internal static readonly int[] s_swordX = { 8, 8, 8, 8, 6, 8, -1, 22, 8, 8, -2, 20, 6, 8, -1, 22, 8, 8, 8, 8, 8, 8, 0, 15, 6, 8, -10, 29, 6, 8, -6, 22, 6, 8, -4, 22, -4, 22, -4, 22 };       // internal
    internal static readonly int[] s_swordY = { 20, 20, 20, 20, 4, 28, 16, 16, -2, 22, 20, 20, 4, 24, 16, 16, 16, 16, 16, 16, 20, 20, 23, 23, -4, 36, 16, 16, 4, 28, 16, 16, 4, 28, 16, 16, 4, 4, 28, 28 };       // internal
    private static readonly int[] s_spin = { 37, 35, 39, 33, 38, 34, 36, 32 };
    private const int Poke = 4, Blow = 24, Dash = 28;
    private int _blow, _turn;
    private bool _tap;

    // Auf dem GBA zerschiesst ein Pfeil einen Krug und ist dann weg; ein Silberpfeil fliegt weiter. Ohne das kaeme man an den Schalter hinter der Grube nicht heran.
    // Geprueft wird die Stelle des naechsten Bildes: dort bliebe der Pfeil sonst im Krug stecken
    internal void Arrows(bool pots)
    {
        if (!pots) return;
        var m = Game.Memory;
        for (int k = 0; k < _pierced.Length; k++) if (m.ancilla_type[k] != 0x09) _pierced[k] = 0;
        foreach (var shot in Game.Actors.OfType<Ancilla>().Where(a => a.Exists && (int)a.Id == 0x09).ToArray())
        {
            int k = shot.Slot, way = m.ancilla_dir[k];
            if (way >= s_arrowX.Length) continue;
            int x = shot.X + (m.ancilla_x_subpixel[k] + (sbyte)m.ancilla_x_vel[k] * 16 >> 8), y = shot.Y + (m.ancilla_y_subpixel[k] + (sbyte)m.ancilla_y_vel[k] * 16 >> 8);
            if (Game.World.Break(x + s_arrowX[way], y + s_arrowY[way], shot.Floor) == null) continue;
            if (m.link_item_bow <= 2) shot.Remove(); else Deeds.Tell("pots", ++_pierced[k]);
        }
    }

    private readonly int[] _pierced = new int[10];              // wie viele Kruege dieser Silberpfeil schon getroffen hat

    // auf dem GBA zerbricht das goldene Schwert die Kruege: beim Hieb, bei der Wirbelattacke, im Lauf und beim Antippen
    internal void GoldenSword(bool pots)
    {
        var m = Game.Memory;
        int blow = m.button_b_frames, turn = m.link_player_handler_state == 3 ? m.state_for_spin_attack : 0;
        bool tap = Game.Actors.OfType<Ancilla>().Any(a => a.Exists && (int)a.Id == 0x1B);
        if (pots && m.link_sword_type == 4)
        {
            int way = m.link_direction_facing >> 1 & 3;
            if (blow == 5 && _blow != 5) Hit(Blow + way);
            if (tap && !_tap) Hit(Poke + way);
            if (turn != _turn && turn is >= 2 and < 10) Hit(s_spin[turn - 2]);
            if (m.link_player_handler_state == 0x11 && m.link_countdown_for_dash == 0) Hit(Dash + way);
        }
        (_blow, _turn, _tap) = (blow, turn, tap);
        static void Hit(int at) => Game.World.Break(Game.Link.X + s_swordX[at], Game.Link.Y + s_swordY[at]);
    }

    // das Spiel selbst hebt und zerbricht die Kruege; hier folgt nur das Bild
    private void Lifted()
    {
        for (int i = _pots.Count - 1; i >= 0 && _age > 4; i--)
        {
            var pot = _pots[i];
            if (Kind(pot.X, pot.Y, pot.Low) is >= 0x70 and <= 0x7F) continue;
            _pots.RemoveAt(i);
            Swap(new Patch(pot.X, pot.Y, 2, 2), true);
            Log($"Krug weg bei {pot.X},{pot.Y}");
        }
    }

    // gedrueckt, solange Link, ein Block des Somaria-Stabs oder ein Krug darauf steht (Marken 16 und 42)
    private void Switch()
    {
        if (Palace.SwitchOf(_p.Part.Name) is not { } at) return;
        bool pressed = false;
        if (!_pots.Any(q => (q.X, q.Y) == at))
        {
            bool On(int x, int y) => Math.Abs((x & 511) - (at.X * 8 + 8)) <= 9 && Math.Abs((y & 511) - (at.Y * 8 + 8)) <= 9;
            pressed = Game.Link.Z <= 0 && On(Game.Link.X + 8, Game.Link.Y + 16)
                || Game.Actors.OfType<Ancilla>().Any(a => a.Exists && (int)a.Id == 0x2C && a.Z <= 0 && On(a.X, a.Y));
        }
        if (pressed == _switch) return;
        _switch = pressed;
        if (pressed) Game.Sound.PlayEffect(SoundEffect.Switch);
        Log($"Schalter {(pressed ? "gedrueckt" : "los")}");
    }

    // Sternfelder: Sorte 3A stellt den ersten Boden her, 3B den zweiten (Marke 41). Zwei Kacheln nebeneinander muessen gleich sein
    private void Stars()
    {
        if (_p.Part.Name != "BDb" || Game.Link.Z > 0 || Game.Memory.link_auxiliary_state != 0) return;
        int left = (Feet.X - 4) / 8, row = (Feet.Y - 4) / 8;
        for (int y = row; y < row + 2; y++)
        {
            int kind = _p.Read.Kinds[y * 64 + left];
            if (kind is not (0x3A or 0x3B) || _p.Read.Kinds[y * 64 + left + 1] != kind) continue;
            if (kind == 0x3B == _stars) return;
            _stars = !_stars;
            foreach (var at in Palace.StarFloors) Swap(at, _stars);
            Game.Sound.PlayEffect(SoundEffect.Secret);
            Log($"Sternfeld: Boden {(_stars ? 2 : 1)}");
            return;
        }
    }

    // das Spiel dreht den Zustand, wenn Link den Kristall trifft; Bild und Sperre folgen hier
    private void Pegs()
    {
        int state = Game.Memory.orange_blue_barrier_state & 1;
        if (state == _pegs || Game.Memory.submodule_index != 0) return;
        _pegs = state;
        foreach (var at in _p.Pegs) Swap(at, state != 0);
        Log($"Pfloecke {state}");
    }

    private void Appear()
    {
        _stairs = true;
        _ctx.FileData.Set(StairsKey, 1);
        foreach (var at in Palace.HiddenStairs) Swap(at, true);
        Game.Sound.PlayEffect(SoundEffect.Secret);
        Log("Treppe erscheint");
    }

    // der fallende Boden (Falle 10 der ROM, ein Weg, den nur der GBA hat): alle 16 Bilder eine Kachel, im Kreis
    private void Fall()
    {
        for (int i = _falling.Count - 1; i >= 0; i--)
        {
            var (fx, fy, step) = _falling[i];
            if (step >= 32) { _falling.RemoveAt(i); continue; }
            _falling[i] = (fx, fy, step + 1);
            Game.Graphics.DrawWorld(_mod.FallingTile(_p, fx, fy), step / 8, (Game.Link.X & ~511) + fx, (Game.Link.Y & ~511) + fy);
        }
        if (_tile > Palace.Ring.Way.Length || --_wait > 0) return;
        _wait = 16;
        var at = new Patch(_x / 8, _y / 8, 2, 2);
        _mod.FallingTile(_p, _x, _y);
        Game.World.Tiles.SetPictureInRoom(_p.Id, _x, _y, _black, 0, TileLayer.Ground);
        _changed.Add((_p.Part.Name, at));
        for (int i = 0; i < 4; i++) SetKind(at.X + (i & 1), at.Y + (i >> 1), 0x20, 0x20);
        _falling.Add((_x, _y, 0));
        Game.Sound.PlayEffect(SoundEffect.Shatter);
        if (_tile < Palace.Ring.Way.Length)
            switch (Palace.Ring.Way[_tile]) { case 'R': _x += 16; break; case 'L': _x -= 16; break; case 'D': _y += 16; break; default: _y -= 16; break; }
        if (++_tile > Palace.Ring.Way.Length) Log("Boden ganz gefallen");
    }

    private void Swap(Patch at, bool other)
    {
        Picture(_p, at, other);
        if (other) _changed.Add((_p.Part.Name, at)); else _changed.Remove((_p.Part.Name, at));
        Solid(at, other);
    }

    // was der Ausschnitt fuer Link ist
    private void Solid(Patch at, bool other)
    {
        var (kinds, low) = other ? (_p.OtherKinds, _p.OtherLow) : (_p.Kinds, _p.LowKinds);
        for (int y = at.Y; y < at.Y + at.High; y++)
            for (int x = at.X; x < at.X + at.Wide; x++) SetKind(x, y, kinds[y * 64 + x], low[y * 64 + x]);
    }

    private void Picture(GbaContentsMod.Place p, Patch at, bool other)
    {
        var (ground, top) = _mod.Cut(p, at, other);
        Game.World.Tiles.SetPictureInRoom(p.Id, at.X * 8, at.Y * 8, ground, 0, TileLayer.Ground);
        Game.World.Tiles.SetPictureInRoom(p.Id, at.X * 8, at.Y * 8, top, 0, TileLayer.Top);
    }

    private static int Kind(int x, int y, bool low) => low ? Game.Memory.Get_dung_bg1_attr_table(y * 64 + x) : Game.Memory.Get_dung_bg2_attr_table(y * 64 + x);

    private static void SetKind(int x, int y, byte kind, byte low)
    {
        Game.Memory.Set_dung_bg2_attr_table(y * 64 + x, kind);
        Game.Memory.Set_dung_bg1_attr_table(y * 64 + x, low);
    }

    private void Log(string what) { if (Game.Launch.Has("GBA_TEST") || Game.Launch.Has("GBA_TOUR")) _ctx.Log($"RAETSEL {_p.Part.Name}: {what}"); }
}
