using System.Reflection;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die Flamme der Lampe verletzt Gegner (Europa 117EC0): solange sie brennt, gilt sie in jedem Bild kurz als Geschoss des Somaria-Stabs, und das Spiel prueft, wen sie trifft.
/// Das ist die schwaechste Waffenart, so stark wie das erste Schwert. Im SNES-Spiel wird die Flamme nur gezeichnet.
/// </summary>
internal sealed class LampFlame
{
    private const int Flame = 0x2F, Bullet = 1, Places = 10, Soon = 60;
    private static readonly MethodInfo s_strike = Inner.Method("Ancilla", "Ancilla_CheckSpriteCollision", 1);

    private readonly ModContext _ctx;
    private readonly int[] _burnt = new int[16];             // je Figur: so viele Bilder lang geht ihr Ende noch auf die Lampe zurueck

    /// <summary>Ein Gegner ist an der Flamme gestorben.</summary>
    public Action EnemyBurnt;

    public LampFlame(ModContext ctx)
    {
        _ctx = ctx;
        Game.Events.Sprites.Died.Subscribe(e => { if (e.Sprite is { Slot: >= 0 and < 16 } s && _burnt[s.Slot] > 0) { _burnt[s.Slot] = 0; if (s.Kind == ActorKind.Enemy) EnemyBurnt?.Invoke(); } });
    }

    public bool On { get => _ctx.Settings.Get("LampHurts", false); set => _ctx.Settings.Set("LampHurts", value); }
    public static bool Works => s_strike != null;

    /// <summary>Jedes Bild, nachdem das Spiel gerechnet hat.</summary>
    public void Frame()
    {
        if (!On || !Works || !Game.World.IsPlaying || Abroad.Now) return;
        var m = Game.Memory;
        for (int i = 0; i < _burnt.Length; i++) if (_burnt[i] > 0) _burnt[i]--;
        for (int k = 0; k < Places; k++)
        {
            if (m.ancilla_type[k] != Flame || m.ancilla_timer[k] == 0) continue;
            m.ancilla_type[k] = Bullet;
            int hit = Convert.ToInt32(s_strike.Invoke(null, new object[] { k }));
            m.ancilla_type[k] = Flame;
            if (hit is >= 0 and < 16 && m.Get_sprite_give_damage(hit) >= m.Get_sprite_health(hit)) _burnt[hit] = Soon;
        }
    }
}
