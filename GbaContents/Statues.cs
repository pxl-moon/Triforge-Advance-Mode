using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die drei kleinen Statuen in Links Haus: Huhn, Link und Zelda, der Dank des Holzfaellers (Figur F3 der GBA-Fassung, Europa 1125D0 und 11231C). Link kann sie
/// tragen und werfen; Zauberpulver laesst sie erst funkeln, dann farbig werden und danach zwischen zwei Gestalten wechseln (1193EC).
/// </summary>
internal sealed class Statues : ModSpriteType
{
    private const RoomId House = (RoomId)0x104;
    // ab welchem geloesten Raetsel, und wo sie stehen
    private static readonly (int From, int X, int Y)[] s_places = { (1, 384, 352), (4, 368, 352), (7, 400, 352) };
    private const int Turn = 0x40, Looks = 4, Powder = 0x1A, Carried = 10;

    /// <summary>Was sich eine Statue merkt (Klasse mit Feldern: so kommt es in Spielstaende). Height: Hoehe in Sechzehnteln.</summary>
    public sealed class Mind { public int Who, Look, Dusted, Wait, Clock, Height; }

    private readonly ModContext _ctx;
    private ModImage _pictures;
    private byte[] _link;
    private readonly Dictionary<string, ModImage> _links = new();

    public Statues(ModContext ctx) => _ctx = ctx;

    public void Set(GbaPack rom) { (_pictures, _link) = (rom.Statues(), rom.StatueLink()); _links.Clear(); }

    public override string Id => "Statue";
    public override int ContactDamage => 2;                       // keiner
    public override bool Untouchable => true;
    public override bool StaysOffScreen => true;
    public override ActorKind Kind => ActorKind.Prop;

    /// <summary>Bei jedem Betreten stehen sie wieder an ihrem Platz, aus Stein.</summary>
    public void Enter(int riddle)
    {
        if (_pictures == null || !Game.World.IsIndoors || Game.World.Room != House) return;
        _carried = null;
        int left = Game.Link.X & ~511, top = Game.Link.Y & ~511;
        // ein geladener Augenblick bringt seine Statuen mit, und das Spiel meldet den Raum trotzdem als neu betreten
        var there = Game.Actors.OfType<Sprite>().Where(s => s.Exists && s.ModType == this).Select(s => s.Data<Mind>().Who).ToHashSet();
        for (int i = 0; i < s_places.Length; i++)
        {
            var (from, x, y) = s_places[i];
            if (riddle <= from || there.Contains(i)) continue;
            int who = i;
            if (Spawn(left + x, top + y, s => s.Data<Mind>().Who = who) == null) _ctx.LogWarning($"Kein Platz fuer Statue {i}");
            else if (Test) _ctx.Log($"STATUE {i} bei {x},{y}");
        }
    }

    public override void Update(Sprite s)
    {
        var m = s.Data<Mind>();
        m.Clock++;
        if (m.Wait > 0 && --m.Wait == 0) m.Dusted = 0;
        if (m.Dusted != 0 && m.Wait == 0)
        {
            m.Look = m.Look < 3 ? m.Look + 1 : 2;                 // Stein, funkelnd, dann hin und her zwischen den beiden farbigen
            m.Wait = Turn;
            if (m.Look > 1 && Game.Actors.OfType<Sprite>().Where(o => o.Exists && o.ModType == this && o.Data<Mind>().Look > 1).Select(o => o.Data<Mind>().Who).Distinct().Count() == s_places.Length) Deeds.Tell("paint");
            if (Test) _ctx.Log($"STATUE {m.Who} hat jetzt Bild {m.Look}");
        }
        if (m.Look == 1 && ((Game.Memory.frame_counter ^ s.Slot) & 15) == 0) Sparkle(s);
        if (s.State != SpriteState.Active) return;
        if (_carried == s) { _carried = null; Deeds.Tell("throw"); }       // Link hat sich selbst geworfen: erst jetzt gehoert die Figur wieder ihm
        Dust(s, m);
        if (Lifted(s)) { _carried = m.Who == 1 ? s : null; if (Test) _ctx.Log($"STATUE {m.Who} gehoben"); return; }
        Fall(s, m);
    }

    private Sprite _carried;

    private static Box Around(Sprite s) => new(s.X + 2, s.Y + 2, 12, 12);

    // ROM 119258: das Pulver sieht alle vier Bilder nach, wen es trifft
    private static void Dust(Sprite s, Mind m)
    {
        var g = Game.Memory;
        if (m.Dusted != 0 || (m.Clock & 3) != 0) return;
        for (int i = 0; i < 10; i++)
        {
            if (g.ancilla_type[i] != Powder) continue;
            int x = g.ancilla_x_lo[i] | g.ancilla_x_hi[i] << 8, y = g.ancilla_y_lo[i] | g.ancilla_y_hi[i] << 8;
            if (!new Box(x - 8, y - 8 - g.ancilla_z[i], 15, 15).Overlaps(Around(s))) continue;
            m.Dusted = 1;
            Garnish(s, 10, s.X, s.Y + 16, 15);                    // das Woelkchen des Spiels
            return;
        }
    }

    // ROM C3F14, im SNES-Spiel ebenso: wer sie beruehrt, kann sie mit A hochheben, egal wohin er schaut. Tragen und Werfen macht danach das Spiel
    private static bool Lifted(Sprite s)
    {
        var m = Game.Memory;
        if (m.link_is_running != 0) return false;
        if (m.flag_is_sprite_to_pick_up_cached - 1 != s.Slot)
        {
            if (new Box(Game.Link.X + 4, Game.Link.Y + 8, 8, 8).Overlaps(Around(s))) m.flag_is_sprite_to_pick_up = m.byte_7E0FB2 = (byte)(s.Slot + 1);
            return false;
        }
        int k = s.Slot, dx = s.X - Game.Link.X, dy = s.Y - Game.Link.Y - 8;
        m.filtered_joypad_L = 0;
        m.Set_sprite_E(k, 0);
        s.PlaySound(SoundEffect.Lift);
        m.Set_sprite_unk4(k, m.Get_sprite_state(k));
        m.Set_sprite_state(k, Carried);
        m.Set_sprite_delay_main(k, 16);
        m.Set_sprite_unk3(k, 0);
        m.Set_sprite_I(k, 0);
        m.link_direction_facing = (byte)(Math.Abs(dx) > Math.Abs(dy) ? dx > 0 ? 6 : 4 : dy > 0 ? 2 : 0);
        return true;
    }

    // Flug und Aufprall (ROM 1123A0 und C42F8): an Waenden prallt sie ab, beim Aufkommen halbiert sich das Tempo
    private static void Fall(Sprite s, Mind m)
    {
        if (s.Z != m.Height >> 4) m.Height = s.Z << 4;            // das Spiel hat sie getragen
        if (s.VelocityX != 0 || s.VelocityY != 0) { s.Move(); s.BounceOffWalls(); }
        m.Height += s.VelocityZ;
        s.VelocityZ -= 2;
        if (m.Height <= 0 && s.VelocityZ < 0)
        {
            m.Height = 0;
            int up = -s.VelocityZ >> 1;
            (s.VelocityX, s.VelocityY, s.VelocityZ) = up > 8 ? (s.VelocityX >> 1, s.VelocityY >> 1, up) : (0, 0, 0);
        }
        s.Z = m.Height >> 4;
    }

    private static void Sparkle(Sprite s) => Garnish(s, 5, s.X + Game.Random.Next(16) - 4, s.Y - s.Z + Game.Random.Next(16) - 4 + 16, 31);

    // ein kleiner Effekt des Spiels (Sprite_SpawnPoofGarnish, Sprite_SpawnSimpleSparkleGarnish)
    internal static void Garnish(Sprite s, int kind, int x, int y, int time)
    {
        var m = Game.Memory;
        int k = 29;
        while (k > 0 && m.Get_garnish_type(k) != 0) k--;
        m.garnish_type[k] = m.garnish_active = (byte)kind;
        (m.garnish_x_lo[k], m.garnish_x_hi[k], m.garnish_y_lo[k], m.garnish_y_hi[k]) = ((byte)x, (byte)(x >> 8), (byte)y, (byte)(y >> 8));
        m.garnish_countdown[k] = (byte)time;
        m.garnish_sprite[k] = (byte)(kind == 10 ? s.Floor : s.Slot);
        m.garnish_floor[k] = (byte)s.Floor;
    }

    public override void Draw(Sprite s)
    {
        if (_pictures == null) return;
        var m = s.Data<Mind>();
        s.DrawShadow();
        var (picture, frame) = m is { Who: 1, Look: > 1 } ? (OwnLink(), m.Look - 2) : (_pictures, m.Who * Looks + m.Look);
        int y = s.Y - 8 - s.Z;
        if (s.State == SpriteState.Carried) Game.Graphics.DrawWorldInFront(picture, frame, s.X, y, 2);
        else Game.Graphics.DrawWorldStanding(picture, frame, s.X, y, s.Y + 16, 2);
    }

    // Farbreihe 7: der kleine Link traegt immer, was der grosse gerade traegt
    private ModImage OwnLink()
    {
        var colors = Enumerable.Range(0, 16).Select(c => Lumberjack.Own(15, c)).ToArray();
        string key = string.Join(",", colors);
        if (_links.TryGetValue(key, out var made)) return made;
        if (_links.Count > 16) _links.Clear();
        return _links[key] = new ModImage(32, 24, _link.Select(c => colors[c]).ToArray(), 16, 24);
    }

    private static readonly bool Test = Game.Launch.Has("GBA_TEST") || Game.Launch.Has("GBA_HOLZ");
}
