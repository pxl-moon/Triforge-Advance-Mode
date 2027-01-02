using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Maple hinter dem Tresen der Hexenhuette. In der ROM ist sie dieselbe Figur wie die Gehilfin des SNES-Spiels (E9 im Raum 109, Europa 110810), mit
/// demselben Ablauf; nur ihr Bild ist ein eigenes (Tabelle 17EB4C, das Blatt des Raubschleims) und sie wirft keinen Schatten.
/// </summary>
internal sealed class Maple(ModContext ctx) : ILook
{
    private const int Hut = 0x109, Helper = 0xE9, Above = 8, Tall = 28;
    private ModImage _picture;

    /// <summary>Der Schalter im Menue: neuer Inhalt, ab Werk an (<see cref="Presets"/>).</summary>
    public bool On { get => ctx.Settings.Get("Maple", true) || Game.Launch.Has("GBA_MAPLE"); set => ctx.Settings.Set("Maple", value); }      // Testschalter

    public void Set(GbaPack rom) => _picture = rom.Maple();

    public void Frame()
    {
        if (!Game.World.IsIndoors) return;
        bool on = On && _picture != null;
        foreach (var s in Game.Actors.OfType<Sprite>())
            if ((int)s.GameType == Helper && Game.Memory.Get_sprite_subtype2(s.Slot) == 0)
            {
                if (on) { s.Look ??= this; if (s.Look == this && Game.World.IsPlaying && Game.Memory.dungeon_room_index == Hut) Deeds.Tell("maple"); }
                else if (s.Look == this) s.Look = null;
            }
    }

    public void Draw(Actor actor, int frame)
    {
        var s = (Sprite)actor;
        Game.Graphics.DrawWorldStanding(_picture, Game.Memory.Get_sprite_graphics(s.Slot) & 1, s.X, s.Y - Above, s.Y - Above + Tall, 2);
    }
}
