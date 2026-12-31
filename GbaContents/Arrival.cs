using System;
using System.Linq;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Der Weg durch die Tuer. Das Spiel stellt Link nach einem Raumwechsel fest an eine Stelle; im Original (Europa 6DC98 und 6DD28) beginnt er im
/// Tuerrahmen und laeuft von selbst weiter, zwei Bildpunkte je Bild, bis er am Ziel steht. An einem Fallgitter liegt das Ziel dahinter, dann faellt es zu.
/// </summary>
internal sealed class Arrival
{
    private const Buttons Cross = Buttons.Up | Buttons.Down | Buttons.Left | Buttons.Right;
    private readonly GbaContentsMod _mod;
    private Palace.Door _door;
    private (int X, int Y) _at, _to;
    private Buttons _held;
    private const int Recover = 0x14;                                              // das Spiel setzt Link nach einem Sturz oder ohne Flossen im Wasser zurueck
    private bool _back;

    public Arrival(GbaContentsMod mod)
    {
        _mod = mod;
        // die Laufbewegung kommt vom Spiel: es sieht das Steuerkreuz gedrueckt. Was Link schon vor der Tuer hielt, bleibt gehalten
        Game.Events.Input.Read.Subscribe(e =>
        {
            if (!Walking) return;
            _held &= e.Held;
            // Am Rand des Raums schickt das Spiel Link schon beim kleinsten eigenen Schritt in den Nachbarraum der Karte (Hoehe 476, Seiten 8 und 489);
            // im Original gilt das auf diesem Weg nicht. Solange er dort steht, bewegt ihn nur die Mod. Schon waehrend
            // der Kreis noch aufgeht: das Spiel liest die Tasten ein Bild voraus
            if (Game.Memory.submodule_index != 0 || _at.Y > 476 || _at.X < 7 || _at.X > 489) { e.Held = _held & ~Cross; return; }
            e.Held = _held & ~Cross | _door.Side switch { Facing.Up => Buttons.Down, Facing.Down => Buttons.Up, Facing.Left => Buttons.Right, _ => Buttons.Left };
        });
    }

    /// <summary>Link ist noch auf dem Weg durch die Tuer.</summary>
    public bool Walking { get; private set; }

    /// <summary>Wo er hereinkommt: acht Bildpunkte vor der Stelle einer gewoehnlichen Tuer. Die Treppen folgen einer eigenen Regel.</summary>
    public (int X, int Y) Start(Palace.Door d)
    {
        var (x, y) = _mod.Inside(d);
        if (_mod.IsStair(d)) return (x, y);
        return d.Side switch
        {
            Facing.Up => (x, (y & ~255) + 24),
            Facing.Down => (x, (y & ~255) + 224),
            Facing.Left => (x - 8, y),
            _ => (x + 8, y),
        };
    }

    public void Enter(GbaContentsMod.Place p)
    {
        Walking = false;
        var here = (Game.Link.X & 511, Game.Link.Y & 511);
        foreach (var d in Palace.Ways.SelectMany(w => new[] { w.A, w.B }))
        {
            if (d.Part != p.Part.Name || Start(d) != here || _mod.Inside(d) == here) continue;
            (_door, _at, _to, _held, Walking) = (d, here, _mod.Inside(d), (Buttons)~0, true);
            return;
        }
    }

    public void Leave() => Walking = false;

    public void Frame()
    {
        // Zurueckgesetzt steht Link in der Tuer, durch die er kam, das Spiel laesst ihm aber das Tempo von der Fallkante. Zeigt es zur Tuer, haelt Triforge das
        // fuer einen Schritt hinaus und wechselt den Raum
        bool back = Game.Memory.main_module_index == 7 && Game.Memory.submodule_index == Recover;
        if (_back && !back) Game.Memory.link_x_vel = Game.Memory.link_y_vel = 0;
        _back = back;
        if (!Walking || Game.Memory.main_module_index != 7 || Game.Memory.submodule_index != 0) return;        // der Kreis geht noch auf
        _at = (_at.X + 2 * Math.Sign(_to.X - _at.X), _at.Y + 2 * Math.Sign(_to.Y - _at.Y));
        (Game.Link.X, Game.Link.Y) = ((Game.Link.X & ~511) + _at.X, (Game.Link.Y & ~511) + _at.Y);
        if (_at != _to) return;
        Walking = false;
        // hierher setzt das Spiel ihn nach einem Sturz zurueck; die ROM merkt sich den Ort erst nach dem Lauf (71650)
        (Game.Memory.link_x_coord_cached, Game.Memory.link_y_coord_cached) = (Game.Memory.link_x_coord, Game.Memory.link_y_coord);
        Game.Memory.is_standing_in_doorway_cahed = Game.Memory.is_standing_in_doorway;
    }
}
