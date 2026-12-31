using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die Fackeln, die Link anzuenden kann. Wo sie stehen, zeigt die Karte der ROM (Kacheln 1E0 und 1F0, dieselben fuenf Stellen wie in ihrer Liste, Europa
/// 164D9E); brennend sind es dort die Kacheln 1C0 und 1C1 (166BB6). Anzuenden und Ausgehen macht das Spiel, hier folgen Bild, Brenndauer und Licht.
/// </summary>
internal sealed class Torches
{
    private readonly GbaContentsMod _mod;
    private readonly ModContext _ctx;
    private readonly HashSet<(int X, int Y)> _lit = new();
    private readonly byte[] _time = new byte[16];
    private GbaContentsMod.Place _p;

    public Torches(GbaContentsMod mod, ModContext ctx)
    {
        (_mod, _ctx) = (mod, ctx);
        Game.Events.World.TorchChanged.Subscribe(Changed);
    }

    /// <summary>Wie hell es im dunklen Raum ausserhalb des Lampenscheins ist: 0 schwarz, 16 ganz hell.</summary>
    public int Light { get; private set; }

    /// <summary>Brennt in diesem Raum eine?</summary>
    public static bool Burn => Enumerable.Range(0, 16).Any(i => Game.Memory.Get_dung_torch_timers(i) != 0);

    // ROM 6D0BC, Tabelle 14E2B5: Ziel nach der Zahl der brennenden Fackeln. Es ist der Anteil des Raums hinter der schwarzen Ebene des
    // Lampenscheins (BLDCNT 3C42, Anteil in Sechzehnteln, mehr als 16 zaehlt als 16); 6EBCC geht je Bild einen Schritt darauf zu
    private static readonly int[] s_light = { 0, 8, 12, 31 };

    /// <summary>Link hat einen Teil betreten: alle sind aus.</summary>
    public void Enter(GbaContentsMod.Place p)
    {
        if (_p != null) foreach (var at in _lit) Show(_p, at, false);
        _lit.Clear();
        Array.Clear(_time);
        (_p, Light) = (p, 0);
    }

    private void Changed(TorchArgs e)
    {
        if (_mod.Here is not { } p || p != _p) return;
        var at = ((e.X & 511) / 8, (e.Y & 511) / 8);
        if (Game.Launch.Has("GBA_TEST") || Game.Launch.Has("GBA_TOUR")) _ctx.Log($"FACKEL {p.Part.Name} {at.Item1},{at.Item2} {(e.IsLit ? "an" : "aus")}");
        if (!p.Torches.Contains(at) || !(e.IsLit ? _lit.Add(at) : _lit.Remove(at))) return;
        Show(p, at, e.IsLit);
    }

    private void Show(GbaContentsMod.Place p, (int X, int Y) at, bool lit)
    {
        var (ground, _) = _mod.Cut(p, new Puzzles.Patch(at.X, at.Y, 2, 2), lit);
        Game.World.Tiles.SetPictureInRoom(p.Id, at.X * 8, at.Y * 8, ground, 0, TileLayer.Ground);
    }

    /// <summary>Die Flammen wechseln mit den anderen bewegten Kacheln.</summary>
    public void Flicker(GbaContentsMod.Place p, int shown)
    {
        if (p != _p || _lit.Count == 0) return;
        foreach (var (tile, picture) in p.Burning)
            if (_lit.Any(at => tile.X >= at.X && tile.X < at.X + 2 && tile.Y >= at.Y && tile.Y < at.Y + 2))
                Game.World.Tiles.SetPictureInRoom(p.Id, tile.X * 8, tile.Y * 8, picture, shown, TileLayer.Ground);
    }

    public void Frame(GbaContentsMod.Place p)
    {
        if (p != _p) return;
        int to = Math.Min(16, s_light[Math.Min(3, _lit.Count)]);
        Light += Math.Sign(to - Light);
        // Brenndauer (ROM 8B25E): das Spiel kennt 80 fuer Raum 0 und C0 fuer alle anderen, das GBA fuer diesen Raum E0; gezaehlt wird jedes vierte Bild
        for (int i = 0; i < _time.Length; i++)
        {
            byte now = Game.Memory.Get_dung_torch_timers(i);
            if (p.Part.Room == 0xDD && now > _time[i]) Game.Memory.Set_dung_torch_timers(i, now = 0xE0);
            _time[i] = now;
        }
    }
}
