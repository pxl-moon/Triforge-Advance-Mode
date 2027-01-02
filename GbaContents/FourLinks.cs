using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die vier Links, der Endkampf des Palasts: Figur F6 der GBA-Fassung. Bilder, Tabellen und Ablaeufe aus der ROM (Europa: Hauptroutine 11475C,
/// Zustaende 17F0BC, Schwerter 125C68). Gruen, rot, blau, violett kommen nacheinander; nur der staerkere Teil von Links Schwertern verletzt sie.
/// </summary>
internal sealed class FourLinks : ModSpriteType
{
    private const int Idle = 0, Chase = 1, Sword = 2, Spin = 3, Thrust = 4, Hit = 5, Dash = 6, Appear = 7, Die = 8, Dodge = 9, Fire = 10, Vanish = 12;
    private const int Up = 0, Down = 2, Left = 4, Right = 6;

    /// <summary>Was er sich merkt. Hoehe und Tempo in Sechzehntel-Pixeln; wie im Original ist oben negativ.</summary>
    public sealed class Mind
    {
        public int Who, State = Appear, Wait, Step, Group = 4, Way = Down, Sub, Count, Turns, Z, FallsBy, X, Y, Cape, Kind = 5, Walls, Clock, Flash, Harm;
        public bool Safe = true, Hidden = true;
    }

    private readonly GbaContentsMod _mod;
    private readonly ModContext _ctx;
    private GbaPack _rom;
    internal static (int Group, int Way, int Step)[] AllPoses => s_poses;
    private ModImage _swords;
    private readonly ModImage[] _layers = new ModImage[4];
    private readonly ModImage[] _pictures = new ModImage[5];
    private (int Sword, int Shield) _gear = (-1, -1);

    public FourLinks(GbaContentsMod mod, ModContext ctx)
    {
        (_mod, _ctx) = (mod, ctx);
    }

    public void Set(GbaPack rom)
    {
        (_rom, _swords, _gear) = (rom, rom.FlyingSwords(), (-1, -1));
        // beim Entpacken alle Schwerter und Schilde: im Spiel wird dann nur gelesen
        if (rom.Fresh) for (int gear = 0; gear < 16; gear++) for (int i = 0; i < 5; i++) rom.EvilLink(i, s_poses, gear / 4 + 1, gear % 4);
        // Bilder der Mod ordnen sich nach ihrer Unterkante: durchsichtiger Rand haelt Gruen immer vorn
        for (int i = 0; i < 4; i++)
        {
            var tall = new uint[16 * (32 + (3 - i) * 300)];
            for (int p = 0; p < 16 * 32; p++) tall[p] = _swords.GetPixel(i * 16 + p % 16, p / 16);
            _layers[i] = new ModImage(16, tall.Length / 16, tall);
        }
    }

    public override string Id => "VierLinks";
    public override int Health => 255;
    public override int ContactDamage => 5;
    public override HitBoxShape? HitBoxShape => Triforge.Api.HitBoxShape.Box12x17;
    public override bool StaysOffScreen => true;

    // ---------------------------------------------------------------- Bilder

    private static readonly int[][] s_turn =        // Bilder der Drehung je Richtung (17F030)
    {
        new[] { 10, 11, 10, 6, 7, 8, 9, 2, 3, 4, 5, 10 }, new[] { 0, 1, 0, 2, 3, 4, 5, 6, 7, 8, 9, 0 },
        new[] { 12, 13, 12, 4, 5, 6, 7, 8, 9, 2, 3, 12 }, new[] { 14, 15, 14, 8, 9, 2, 3, 4, 5, 6, 7, 14 },
    };

    private static readonly (int Group, int Way, int Step)[] s_poses = Poses().ToArray();
    private static readonly Dictionary<(int, int, int), int> s_number = s_poses.Select((p, i) => (p, i)).ToDictionary(p => p.p, p => p.i);

    private static IEnumerable<(int, int, int)> Poses()
    {
        foreach (int way in new[] { Up, Down, Left, Right })
        {
            for (int i = 0; i < 9; i++) { yield return (0, way, i); yield return (0x27, way, i); }
            for (int i = 0; i < 5; i++) yield return (2, way, i);
            yield return (5, way, 0);
            yield return (0xA, way, 0);
            for (int i = 0; i < 16; i++) yield return (0xF, way, i);
        }
        yield return (4, Down, 6);
        for (int i = 0x12; i <= 0x16; i++) yield return (0x15, Down, i);
        for (int i = 0; i < 6; i++) yield return (0x1B, Down, i);
    }

    private void Paint()
    {
        int sword = Game.Memory.link_sword_type, shield = Math.Min(_mod.LastShield, 3);
        if (sword is 0 or > 4) sword = sword == 0 ? 1 : 4;
        if (_gear == (sword, shield)) return;
        _gear = (sword, shield);
        for (int i = 0; i < 5; i++) _pictures[i] = _rom.EvilLink(i, s_poses, sword, shield);
    }

    public override void Draw(Sprite s)
    {
        var m = s.Data<Mind>();
        if (m.State == Vanish) Shadow(s);
        if (m.Hidden || _rom == null) return;
        Paint();
        int way = m.Group is 4 or 0x15 or 0x1B ? Down : m.Way, flash = m.Flash;
        bool known = s_number.TryGetValue((m.Group, way, m.Step), out int n);
        if (!known) return;
        Game.Graphics.DrawWorldStanding(_pictures[flash > 0 ? 4 : m.Who], n, s.X - 24 + (flash & 1) * 2, s.Y + (m.Z >> 4) - 28, s.Y + 16);
        Shadow(s);
    }

    // C65D4 der ROM: der Schatten des Spiels, 16 x 8 bei (0, 0D). Triforges DrawShadow ist einen Punkt flacher
    private static void Shadow(Sprite s)
    {
        for (int half = 0; half < 2; half++) Game.Graphics.DrawWorldStanding(Game.Graphics.SpriteChars(0x6C, 8, 4, half == 1), 0, s.X + half * 8, s.Y + 0x0D, s.Y, 2);
    }

    // ---------------------------------------------------------------- Verhalten

    private static int Random(int below) => Game.Random.Next(below);
    private void Log(string what) { if (Game.Launch.Has("GBA_TEST")) _ctx.Log("VIERLINKS " + what); }
    private static void Aim(Sprite s, Mind m, int speed) => (m.X, m.Y) = BossRules.Toward(Game.Link.X - s.X, Game.Link.Y - s.Y, speed);
    private static int Distance2(Sprite s) { int dx = Game.Link.X - s.X, dy = Game.Link.Y - s.Y; return dx * dx + dy * dy; }

    private static void Look(Sprite s, Mind m)
    {
        int dx = Game.Link.X - s.X, dy = Game.Link.Y - s.Y;
        m.Way = Math.Abs(dx) > Math.Abs(dy) ? dx < 0 ? Left : Right : dy < 0 ? Up : Down;
    }

    private static void Rest(Mind m, int wait) => (m.State, m.Sub, m.Step, m.Group, m.Safe, m.Wait, m.Kind, m.X, m.Y) = (Idle, 0, 0, 0, false, wait, 5, 0, 0);
    internal bool IsBlue(Sprite s, bool coming = false) => s.Data<Mind>().Who == 2 && (coming || s.Data<Mind>().State != Appear);
    private static void Stand(Mind m) => m.X = m.Y = 0;

    public override void OnSpawn(Sprite s)
    {
        s.IsBossPart = true;
        s.NeverStaysDead = true;
        s.PrizePack = 0;
        s.FallsInPits = false;
        s.HasShadow = false;
        s.AlwaysActive = s.Invincible = s.Harmless = true;            // Treffer rechnet Blow aus: das Spiel kennt seine Regeln nicht
    }

    public override void Update(Sprite s)
    {
        var m = s.Data<Mind>();
        m.Clock++;
        if (m.Wait > 0) m.Wait--;
        if (m.State != Vanish)
        {
            if (m.Flash > 0) { m.State = Hit; m.X = m.Y = m.FallsBy = m.Z = m.Cape = 0; }
            if (Game.Link.IsCapeOn) m.Cape = m.Cape < 0x30 ? m.Cape + 1 : 0;
        }
        switch (m.State)
        {
            case Idle:
                if (m.Clock % 4 == 0) m.Step = (m.Step + 1) % 9;
                Stand(m);
                if (m.Wait == 0) (m.State, m.Sub, m.Step, m.Wait) = (Chase, 0, 0, 0x30);
                break;
            case Chase: Hunt(s, m); break;
            case Sword: Swing(s, m); break;
            case Spin: Whirl(s, m); break;
            case Thrust: Plunge(s, m); break;
            case Hit: Hurting(s, m); break;
            case Dash: Run(s, m); break;
            case Appear: Drop(s, m); break;
            case Die: Fall(s, m); break;
            case Dodge: Evade(s, m); break;
            case Fire: Throw(s, m); break;
            default: Unseen(s, m); break;
        }
        if (!s.Exists || !s.IsAlive) return;
        if (Recoils(s)) return;
        s.IgnoresProjectiles = m.Safe;
        if (!m.Safe && m.Z >= 0)                                      // in der Luft hat er keinen Koerper
        {
            Blow(s, m);                                               // C5E20: erst Links Schwert, und nur wenn das nicht traf, seine Beruehrung
            if (((s.Slot ^ m.Clock) & 3) == 0 && m.Flash == 0) Strike(s, m, 2, -3, 12, 17);
        }
        (s.VelocityX, s.VelocityY) = (m.X, m.Y);
        m.Walls = s.Step() ? (int)s.WallsHit & 15 : 0;
        m.Z += m.FallsBy;
        s.Z = Math.Max(0, -(m.Z >> 4));
    }

    private static readonly int[] s_recoilRests = { 3, 1, 0, 0 };

    // Rueckstoss wie im Spiel: laeuft aus, haelt an der Wand an, seine Routine wartet so lange
    private static bool Recoils(Sprite s)
    {
        if (s.RecoilTimer <= 0) return false;
        int left = --s.RecoilTimer;
        if ((Game.Memory.frame_counter & s_recoilRests[Math.Min(3, left >> 2)]) != 0) return true;
        (s.VelocityX, s.VelocityY) = (s.RecoilX, s.RecoilY);
        int walls = s.TouchesWall() ? (int)s.WallsHit & 15 : 0;
        if ((walls & 3) != 0) s.RecoilX = 0;
        else if (walls != 0) s.RecoilY = 0;
        else s.Move();
        return true;
    }

    private static readonly bool s_strikes = Game.Launch.Has("GBA_GEGENHIEB");        // Testschalter: er schlaegt zu, sobald Link sich in seiner Naehe dreht

    // Verfolgen: hier entscheidet jeder der vier anders, was er tut
    private void Hunt(Sprite s, Mind m)
    {
        if (m.Clock % 2 == 0) m.Step = (m.Step + 1) % 9;
        Aim(s, m, 0x12);
        Look(s, m);
        int far = Distance2(s);
        if (Game.Link.IsCapeOn && m.Cape >= 0x30) { Hide(s, m, 1); return; }
        if (Game.Memory.link_sword_type is not (0 or 0xFF) && far < 37 * 37 && Game.Memory.button_b_frames is >= 1 and <= 8)
        {
            (m.State, m.Sub, m.Count, m.Wait, m.Safe) = (Dodge, 0, 0, 0x10, true);
            Aim(s, m, 0x14);
            (m.X, m.Y) = (-m.X, -m.Y);
            s.PlaySound(Tones.Whoosh);
        }
        if (s_strikes && m.State == Chase && Game.Memory.button_b_frames >= 0x90 && far < 40 * 40) (m.State, m.Sub, m.Group, m.Step, m.Count) = (Sword, 0, 0x27, 0, 8);
        bool blue = m.Who >= 2;
        if (blue && Game.Memory.link_player_handler_state == 3 && far < 48 * 48) Hide(s, m, 0);
        else if (m.Who != 2 && far > 64 * 64 && Random(m.Who == 0 ? 0x80 : 0x40) == 0) { if (m.Who == 0) StartDash(m); else (m.State, m.Sub, m.Wait, m.Group, m.Step, m.Kind) = (Spin, 0, 0x30, 0x27, 0, 6); }
        else if (blue && far < 37 * 37 && Random(0x20) == 0) (m.State, m.Count, m.Wait, m.Step, m.Way, m.Group, m.Safe, m.Kind) = (Thrust, 0, 5, 0x12, Down, 0x15, true, 9);
        else if (far < 24 * 24)
        {
            int blows = Random(8) + 1;
            (m.State, m.Sub, m.Wait, m.Group, m.Step, m.Count) = (Sword, 0, 0x30, 0x27, 0, blows > 3 ? 1 : blows);
        }
        else return;
        if (m.State is not (Dodge or Chase or Vanish)) m.Safe |= m.State == Thrust;      // schlaegt er aus dem Ausweichen heraus, bleibt er unverwundbar
        Log($"{Name(m)} {m.State switch { Spin => "dreht sich", Thrust => "springt", Sword => $"schlaegt {m.Count}mal", Dash => "rennt", Vanish => "verschwindet", _ => "weicht aus" }}");
    }

    private static string Name(Mind m) => m.Who switch { 0 => "Gruen", 1 => "Rot", 2 => "Blau", _ => "Violett" };

    // Lage der Klinge je Richtung und Bild (17EFA0, 17EFE8)
    private static readonly int[][] s_bladeX = { new[] { 18, 14, 10, 8, 7, 6, 4, -2, -5 }, new[] { -2, 0, 4, 6, 7, 8, 10, 14, 18 }, new[] { -7, -10, -13, -15, -15, -15, -15, -12, -10 }, new[] { 20, 23, 26, 30, 30, 30, 30, 25, 22 } };
    private static readonly int[][] s_bladeY = { new[] { -3, -8, -12, -12, -12, -12, -12, -12, -12 }, new[] { 15, 20, 24, 24, 24, 24, 24, 20, 15 }, new[] { -2, 0, 5, 6, 10, 14, 15, 19, 20 }, new[] { -2, 0, 5, 6, 10, 14, 15, 19, 20 } };

    private void Swing(Sprite s, Mind m)
    {
        if (m.Clock % 2 == 0)
        {
            m.Step++;
            if (m.Step == 1) s.PlaySound(Blade);
            if (m.Step == 8) m.Sub++;
            if (m.Step == 9) m.Step = 0;
        }
        Stand(m);
        Parry(s, m, s_bladeX[m.Way / 2][m.Step], s_bladeY[m.Way / 2][m.Step]);
        if (m.State == Sword && m.Sub == m.Count) Rest(m, 0x10);
    }

    // immer der Hieb der vierten Schwertstufe, gleich welches Schwert Link hat (ROM 68)
    private const SoundEffect Blade = SoundEffect.SwordSwing4;

    // 0-2: Wartezeiten der Drehung (17F060)
    private static readonly int[] s_turnWait = { 3, 5, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 };

    private void Whirl(Sprite s, Mind m)
    {
        if (m.Sub == 0)
        {
            Stand(m);
            if (m.Clock % 2 == 0 && ++m.Step == 9) (m.Sub, m.Step, m.Group, m.Wait) = (1, 0, 2, 0x30);
            return;
        }
        if (m.Sub == 1)
        {
            m.Step = 0;
            Stand(m);
            if (m.Wait != 0) return;
            Aim(s, m, 0x24);
            (m.Sub, m.Group, m.Count, m.Turns, m.Wait, m.Step) = (2, 0xF, 0, 0, s_turnWait[0], s_turn[m.Way / 2][0]);
            return;
        }
        if (m.Count >= 2) Strike(s, m, -10, -10, 40);
        if (m.Walls != 0)
        {
            if (m.Who == 3) Aim(s, m, 0x24);
            else if ((m.Walls & 3) != 0) m.X = -m.X;
            else m.Y = -m.Y;
        }
        if (m.Wait != 0) return;
        if (m.Count == 2) s.PlaySound(SoundEffect.Spin);
        if (++m.Count == 12) (m.Turns, m.Count) = (m.Turns + 1, 2);
        m.Wait = s_turnWait[m.Count] * 2;
        m.Step = s_turn[m.Way / 2][m.Count];
        if (m.Turns == 3) Rest(m, m.Who == 3 ? 0x10 : 0x30);
    }

    private void Plunge(Sprite s, Mind m)
    {
        int height = m.Z >> 4;
        switch (m.Count)
        {
            case 0: case 1: m.Z = m.FallsBy = 0; break;
            case 2: m.FallsBy = -(0x20 + m.Wait); Aim(s, m, 0x30); break;
            case 3: m.X = m.Y = m.FallsBy = 0; break;
            default:
                Stand(m);
                if (height is >= -16 and < 0) { if (height > -5) s.PlaySound(Tones.Bomb); Strike(s, m, 2, 5, 15); }
                if (height != 0) (m.FallsBy, m.Step) = (0x40, 0x15);
                if (height <= 0) break;
                (m.Safe, m.Z, m.FallsBy, m.Step) = (false, 0, 0, 0x16);
                Game.Effects.Tremor();
                break;
        }
        if (m.Wait != 0) return;
        if (++m.Count == 2) s.PlaySound(SoundEffect.Fall);
        if (m.Count == 5) { m.Z = m.FallsBy = 0; Rest(m, m.Who == 2 ? 0x30 : 0x10); return; }
        (m.Wait, m.Step) = (m.Count switch { 1 => 5, 2 => 0x10, 3 => 4, _ => m.Who == 2 ? 0x26 : 0x12 }, 0x12 + m.Count);
    }

    private void Hurting(Sprite s, Mind m)
    {
        (m.Group, m.Step) = (5, 0);
        Stand(m);
        if (--m.Flash == 0x18) s.Health = Math.Max(1, s.Health - m.Harm);
        if (m.Flash > 0) return;
        Log($"{Name(m)} getroffen, Leben {s.Health}");
        if (s.Health >= (m.Who == 3 ? 0x80 : 0xC0)) { Rest(m, 8); return; }
        (m.State, m.Group, m.Sub, m.Step, m.Wait, m.Safe) = (Die, 0x1B, 0, 0, 5, true);
        s.PlaySound(Tones.BossDies);
        if (m.Who == 3) Game.Memory.flag_block_link_menu = 1;
    }

    private static readonly int[] s_falls = { 0, 1, 2, 3, 0, 1, 2, 3, 0, 1, 2, 3, 4, 5, 5 };

    private void Fall(Sprite s, Mind m)
    {
        Stand(m);
        if (m.Wait != 0) return;
        if (++m.Sub < 15) { (m.Step, m.Wait) = (s_falls[m.Sub], m.Sub < 12 ? 5 : m.Sub < 14 ? 3 : 0x30); return; }
        Log($"{Name(m)} besiegt");
        int who = m.Who + 1;
        m.Hidden = true;
        Smoke(s.X, s.Y);
        s.Remove();
        if (who < 4) Next(who, 0x70); else _stage = Circle;
    }

    // rennt erst auf eine Linie vor Link, dann geradeaus bis zur Wand
    private static void StartDash(Mind m) => (m.State, m.Sub, m.Step, m.Group, m.Kind) = (Dash, 0, 0, 2, 7);

    private void Run(Sprite s, Mind m)
    {
        if (m.Clock % 2 == 0) m.Step = (m.Step + 1) % 5;
        if (m.Group != 5 && m.Step == 1 && m.Clock % 2 == 0) s.PlaySound(SoundEffect.DashStep);
        var (wayX, wayY) = m.Way switch { Up => (0, -1), Down => (0, 1), Left => (-1, 0), _ => (1, 0) };
        switch (m.Sub)
        {
            case 0:
                int dx = Game.Link.X - 80 * wayX - s.X, dy = Game.Link.Y - 80 * wayY - s.Y;
                (m.X, m.Y) = BossRules.Toward(dx, dy, 0x18);
                if (dx is >= -6 and <= 5 && dy is >= -6 and <= 5 || m.Walls != 0) (m.Sub, m.X, m.Y) = (1, 48 * wayX, 48 * wayY);
                break;
            case 1:
                if (m.Walls == 0) break;
                s.PlaySound(SoundEffect.Crash);
                Game.Effects.Tremor();
                (m.Sub, m.Wait, m.X, m.Y) = (2, 0x10, -m.X / 2, -m.Y / 2);
                break;
            default:
                (m.Group, m.Step, m.FallsBy) = (5, 0, (8 - m.Wait) * 2);
                if (m.Wait == 0) { Rest(m, 0x30); m.Z = m.FallsBy = 0; }
                break;
        }
    }

    private void Drop(Sprite s, Mind m)
    {
        Stand(m);
        if (m.Sub == 0)
        {
            (m.Z, m.FallsBy) = (-112 * 16, 0);
            if (m.Wait == 0) (m.Sub, m.Wait, m.Hidden, m.Group, m.Step) = (1, 0x30, false, 0x15, 0x14);
        }
        else if (m.Sub == 1)
        {
            m.FallsBy++;
            if (m.Wait == 5) s.PlaySound(SoundEffect.Fall);
            if (m.Z < 16) return;
            s.PlaySound(SoundEffect.Land);
            (m.Z, m.FallsBy, m.Sub, m.Wait, m.Safe) = (0, 0, 2, 0x50, false);
        }
        else
        {
            if (m.Wait <= 0x47) (m.Group, m.Step) = (0xA, 0);
            if (m.Wait == 0) Rest(m, 0x30);
        }
    }

    private void Evade(Sprite s, Mind m)
    {
        if (m.Walls != 0) { Stand(m); m.Sub = 1; }
        if (m.Count == 0) m.FallsBy = -2 * m.Wait;
        else
        {
            if (m.Z >> 4 != 0) m.FallsBy = (0x10 - m.Wait) * 4;
            if (m.Z >= 16) m.Z = m.FallsBy = 0;
        }
        if (m.Wait != 0) return;
        m.Wait = 0x10;
        if (++m.Count < 2) return;
        s.PlaySound(SoundEffect.Land);
        m.Z = m.FallsBy = 0;
        m.Safe = false;
        if (Random(4) == 0 || Game.Launch.Has("GBA_FEUER")) m.Sub = 1;
        if (m.Sub == 0) { Rest(m, 5); return; }
        if (m.Who != 3) StartDash(m);
        else { (m.State, m.Sub, m.Wait, m.Group, m.Step) = (Fire, 0, 0x20, 0x27, 0); Aim(s, m, 0x20); }
        Log($"{Name(m)} kontert");
    }

    private void Throw(Sprite s, Mind m)
    {
        if (m.Step != 5 && m.Clock % 2 == 0)
        {
            m.Step++;
            if (m.Step == 1) s.PlaySound(Blade);
            if (m.Step == 5) Ball(s, m);
        }
        if (m.Wait <= 0xF) Stand(m);
        Strike(s, m, s_bladeX[m.Way / 2][m.Step], s_bladeY[m.Way / 2][m.Step], 8);
        if (m.Wait == 0) Rest(m, 0x10);
    }

    // die Feuerkugel ist die des Spiels (Figur A5)
    private void Ball(Sprite s, Mind m)
    {
        var (dx, dy, vx, vy, way) = m.Way switch { Up => (1, -8, 0, -48, 3), Down => (8, 16, 0, 48, 2), Left => (-8, 8, -48, 0, 1), _ => (16, 8, 48, 0, 0) };
        // erst wenn das Spiel die Figur eingerichtet hat, sonst wird aus ihr wieder ein Zazak
        if (Game.Sprites[(SpriteId)0xA5].Spawn(s.X + dx, s.Y + dy, ball =>
        {
            int k = ball.Slot;
            var memory = Game.Memory;
            memory.sprite_D[k] = (byte)way;
            (ball.X, ball.Y) = (s.X + dx, s.Y + dy);
            (ball.VelocityX, ball.VelocityY, ball.VarB) = (vx, vy, 0x21);
            memory.sprite_flags3[k] |= 0x40;
            memory.sprite_defl_bits[k] = 0x40;
            memory.sprite_flags2[k] = 1;
            memory.sprite_oam_flags[k] = 2;
            memory.sprite_flags4[k] = 0x14;
            memory.sprite_ignore_projectile[k] = 0x14;
            memory.sprite_bump_damage[k] = 0x25;
        }) == null) return;
        s.PlaySound(SoundEffect.EnemyThrow);
        Log("Feuerkugel");
    }

    // er verschwindet: solange Link sich dreht (0) oder unter dem Umhang steckt (1)
    private void Hide(Sprite s, Mind m, int why)
    {
        (m.State, m.Safe, m.Hidden, m.Cape, m.Wait, m.Sub, m.Count, m.X, m.Y) = (Vanish, true, true, 0, 0x30, 0, why, 0, 0);
        (m.Z, m.FallsBy) = (0, 0);
        Smoke(s.X, s.Y + 4);
        s.PlaySound(SoundEffect.PoofIn);
        Log(why == 0 ? "verschwindet vor Links Drehung" : "verschwindet wie Link unter dem Umhang");
    }

    private void Unseen(Sprite s, Mind m)
    {
        if (m.Sub == 0) { if (m.Wait == 0) m.Sub = 1; return; }
        if (m.Sub == 1)
        {
            Aim(s, m, 0x12);
            Look(s, m);
            if (m.Count == 0 ? Game.Memory.link_player_handler_state == 3 : Game.Link.IsCapeOn || ++m.Cape <= 0x30) return;
            (m.Sub, m.Wait) = (2, 0x20);
            Smoke(s.X, s.Y + 4);
            s.PlaySound(SoundEffect.Poof);
            return;
        }
        Stand(m);
        if (m.Wait != 0) return;
        Rest(m, 0xA);
        (m.Cape, m.Hidden) = (0, false);
        Log("wieder da");
    }

    // ---------------------------------------------------------------- Treffer

    // Links Klinge, wie das Spiel sie rechnet: je Richtung 16 Plaetze, dazu die Drehung und der Lauf
    private static readonly int[] s_edgeX = { 0, 2, 0, 0, -8, 0, 2, 0, 2, 2, 1, 1, 0, 0, 0, 0, 0, 2, 4, 4, 0, 0, -4, -4, -6, 2, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 2, 2, 4, 4, 2, 2, 2, 2, 0, 0, 0, 0, 0, 0, 0, 0, -4, -4, -10, 0, 2, 2, 0, 0, 0, 0, 0, 0, 0 };
    private static readonly int[] s_edgeY = { 0, 2, 0, 2, 4, 4, 4, 7, 2, 2, 1, 1, 0, 0, 0, 0, 0, 2, 0, 2, -4, -3, -8, 0, 0, 2, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, -2, 0, -4, 1, 2, 2, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, -2, 0, -4, 1, 2, 2, 1, 1, 0, 0, 0, 0, 0 };
    private static readonly int[] s_edgeWide = { 15, 4, 8, 8, 8, 8, 12, 8, 4, 4, 6, 6, 0, 0, 0, 0, 0, 4, 16, 12, 8, 8, 12, 11, 12, 4, 6, 6, 0, 0, 0, 0, 0, 8, 8, 8, 10, 14, 15, 4, 4, 4, 6, 6, 0, 0, 0, 0, 0, 8, 8, 8, 10, 14, 15, 4, 4, 4, 6, 6, 0, 0, 0, 0, 0 };
    private static readonly int[] s_edgeHigh = { 15, 4, 8, 2, 12, 8, 12, 8, 4, 4, 6, 6, 0, 0, 0, 0, 0, 4, 8, 4, 12, 12, 12, 4, 8, 4, 6, 4, 0, 0, 0, 0, 0, 8, 8, 8, 8, 8, 12, 4, 4, 4, 6, 6, 0, 0, 0, 0, 0, 8, 8, 8, 8, 8, 12, 4, 4, 4, 6, 6, 0, 0, 0, 0, 0 };
    private const int NoBlow = 1 << 0 | 1 << 1 | 1 << 2 | 1 << 7 | 1 << 8 | 1 << 11 | 1 << 12;      // Bilder des Schlags ohne Treffer

    private static Box? Edge()
    {
        var memory = Game.Memory;
        int x = Game.Link.X, y = Game.Link.Y, frames = memory.button_b_frames, way = memory.link_direction_facing / 2 & 3;
        if (memory.link_sword_type is 0 or 0xFF || memory.player_oam_y_offset == 0x80 || (memory.link_item_in_hand & 0xA) != 0 || (memory.link_position_mode & 0x10) != 0) return null;
        if (memory.link_is_running != 0) return new Box(x + new[] { 0, 0, -8, 8 }[way], y + new[] { -8, 16, 8, 8 }[way], 16, 16);
        if (frames >= 0x80) return new Box(x - 14, y - 10, 44, 45);
        if (frames > 12 || (NoBlow >> frames & 1) != 0) return null;
        int i = way * 16 + frames + 1;
        return new Box(x + (sbyte)(s_edgeX[i] + memory.player_oam_x_offset), y + (sbyte)(s_edgeY[i] + memory.player_oam_y_offset), s_edgeWide[i], s_edgeHigh[i]);
    }

    // nur Schwerter: Stufe 3 schlaegt 4 und dreht 8, Stufe 4 schlaegt und dreht 8 und sticht 4, Stufe 2 nur beim Drehen 4
    private static int Harm()
    {
        int level = Math.Clamp((int)Game.Memory.link_sword_type, 1, 4), frames = Game.Memory.button_b_frames;
        int strong = frames >= 0x80 ? level + 1 : frames >= 9 && Game.Memory.link_is_running == 0 ? Math.Max(1, level - 1) : level;
        return strong switch { >= 4 => 8, 3 => 4, _ => 0 };
    }

    private static bool Reaches(Sprite s) => Edge() is { } edge && edge.Overlaps(new Box(s.X + 2, s.Y - 3, 12, 17));

    // Links Schwert gegen ihn. Stehen sich beide gegenueber, haelt sein Schild (C620C), ausser waehrend er selbst schlaegt
    private void Blow(Sprite s, Mind m)
    {
        if (m.Flash > 0 || Game.Link.Floor != s.Floor || !Reaches(s)) return;
        bool blocked = (Game.Memory.link_direction_facing & 6) == (m.Way ^ 2);
        int harm = blocked ? 0 : Harm();
        Push(s, Game.Memory.button_b_frames is < 9 or >= 0x80 ? 0x50 : 0x40, 0xF);
        Back(s, 0x20);
        Game.Memory.link_incapacitated_timer = 0x10;
        Game.Memory.set_when_damaging_enemies = 0x10;
        if (harm > 0) Wound(s, harm);
        else { s.PlaySound(SoundEffect.Tink); Log($"{Name(m)} {(blocked ? "wehrt ab" : "spuert das Schwert nicht")} (Stufe {Game.Memory.link_sword_type}, Schlagbild {Game.Memory.button_b_frames})"); }
    }

    /// <summary>Ein Treffer: er blitzt 29 Bilder lang grau, nach fuenf davon zaehlt der Schaden.</summary>
    internal bool Wound(Sprite s, int harm)
    {
        var m = s.Data<Mind>();
        if (m.Safe || m.Flash > 0) return false;
        (m.Flash, m.Harm) = (0x1D, harm);
        s.PlaySound(SoundEffect.EnemyHit);
        return true;
    }

    private static readonly int[] s_stun = { 6, 6, 6, 12, 6, 6, 6, 15 }, s_back = { 15, 15, 24, 15, 15, 19, 15, 15 };

    // Klinge gegen Klinge, dann Links Klinge gegen ihn, dann seine gegen Link (C4740)
    private void Parry(Sprite s, Mind m, int x, int y)
    {
        var memory = Game.Memory;
        if (Game.Link.Floor != s.Floor || (memory.link_incapacitated_timer | memory.link_auxiliary_state) != 0 || m.Flash > 0) return;
        if (memory.button_b_frames < 0x80 && Edge() is { } edge && edge.Overlaps(new Box(s.X + x, s.Y + y, 8, 8)))
        {
            bool held = memory.button_b_frames >= 9;
            Push(s, held ? 0x20 : 0x18, s_back[Random(8)]);
            Back(s, held ? 8 : 0x10);
            memory.link_incapacitated_timer = (byte)s_stun[Random(8)];
            memory.set_when_damaging_enemies = 0x90;
            s.PlaySound(SoundEffect.Tink);
            Log("Klingen treffen sich");
            Deeds.Tell("clash", m.Who);
            return;
        }
        // C47BC: trifft Link ihn mitten im Hieb, wird nur er zurueckgestossen und Link nicht. Deshalb dreht sich die Wirbelattacke dabei weiter
        if (Reaches(s))
        {
            if (Harm() is > 0 and var harm) { Push(s, memory.button_b_frames is < 9 or >= 0x80 ? 0x50 : 0x40, 0xF); Wound(s, harm); Log("mitten im Hieb getroffen"); }
            return;
        }
        Strike(s, m, x, y, 8);
    }

    private static readonly Dictionary<int, int[]> s_harm = new() { [5] = new[] { 16, 8, 4 }, [6] = new[] { 32, 16, 8 }, [7] = new[] { 32, 24, 16 }, [9] = new[] { 64, 48, 24 } };

    // seine Waffe gegen Link; der Schild hilft nicht (C5FA4)
    private void Strike(Sprite s, Mind m, int x, int y, int size, int high = 0)
    {
        var memory = Game.Memory;
        if (((s.Slot ^ m.Clock) & 1) != 0 || Game.Link.Floor != s.Floor) return;
        if (!new Box(s.X + x, s.Y + (m.Z >> 4) + y, size, high == 0 ? size : high).Overlaps(new Box(Game.Link.X + 4, Game.Link.Y + 8, 8, 8))) return;
        if ((memory.countdown_for_blink | memory.link_disable_sprite_damage) != 0) return;
        memory.link_incapacitated_timer = 0x13;
        Back(s, 0x18);
        memory.link_auxiliary_state = 1;
        memory.link_give_damage = (byte)s_harm[m.Kind][Math.Min(2, (int)memory.link_armor)];
        Log($"{Name(m)} trifft Link mit {memory.link_give_damage}");
    }

    private static void Back(Sprite s, int speed)
    {
        var (x, y) = BossRules.Toward(Game.Link.X - s.X, Game.Link.Y - s.Y, speed);
        var memory = Game.Memory;
        (memory.link_actual_vel_x, memory.link_actual_vel_y) = ((byte)x, (byte)y);
        memory.link_actual_vel_z = memory.link_actual_vel_z_copy = (byte)(speed / 2);
        memory.link_z_coord = 0;
    }

    private static void Push(Sprite s, int speed, int frames)
    {
        var (x, y) = BossRules.Toward(s.X - Game.Link.X, s.Y - Game.Link.Y, speed);
        (s.RecoilX, s.RecoilY, s.RecoilTimer) = (x, y, frames);
    }

    // ---------------------------------------------------------------- Ablauf im Raum: Schwerter, vier Kaempfe, Ende

    private const int Wait = 0, Fly = 1, Fight = 2, Circle = 3, Unite = 4, Over = 5;
    private int _stage, _time, _angle, _radius, _x0, _y0;
    private readonly (double X, double Y, double Z, int Wait)[] _flying = new (double, double, double, int)[4];
    private static readonly (int X, int Y)[] s_to = { (326, 334), (423, 334), (326, 414), (423, 414) }, s_from = { (328, 339), (423, 339), (328, 414), (423, 414) };

    /// <summary>Solange Link noch nicht weit genug im Raum steht, bleibt die Tuer offen.</summary>
    public bool IsWaiting => _stage == Wait;
    public int Stage => _stage;

    public void Enter(GbaContentsMod.Place p)
    {
        (_x0, _y0) = (Game.Link.X & ~511, Game.Link.Y & ~511);
        _stage = Wait;
        _time = _lost = 0;
        _smoke.Clear();
        Free();
    }

    /// <summary>Link ist nicht mehr im Raum, egal wie er hinauskam: nichts darf ihn noch festhalten.</summary>
    public void Leave()
    {
        Hum(null);
        if (_stage == Wait) return;
        _stage = Wait;
        _smoke.Clear();
        Free();
        Log("verlassen");
    }

    private static void Free() { Game.Memory.flag_is_link_immobilized = 0; Game.Memory.flag_block_link_menu = 0; Game.Memory.link_force_hold_sword_up = 0; Game.Graphics.Grade.Fade = 1; }

    private int _who, _lost;

    private void Next(int who, int wait)
    {
        (_who, _lost) = (who, 0);
        var s = Spawn(_x0 + s_from[who].X, _y0 + s_from[who].Y, null);
        if (s == null) { _ctx.LogWarning("Kein Platz fuer die vier Links."); return; }
        var m = s.Data<Mind>();
        (m.Who, m.Wait) = (who, wait);
        Game.Sound.PlayMusic(Tones.Boss);
        Log($"{Name(m)} kommt");
    }

    // die Wolke des Spiels, in der Figuren verschwinden
    private readonly List<Sprite> _smoke = new();
    private void Smoke(int x, int y)
    {
        var s = Game.Sprites[(SpriteId)0x1C].Spawn(x, y, null);
        if (s == null) return;
        s.Harmless = s.Invincible = true;
        Game.Memory.sprite_state[s.Slot] = 2;
        s.Timer = 0x1F;
        _smoke.Add(s);
    }

    /// <summary>Jedes Bild im Raum. Wahr, wenn alles vorbei ist.</summary>
    public bool Frame()
    {
        foreach (var s in _smoke.ToArray()) if (!s.Exists || s.Timer <= 1) { if (s.Exists) s.Remove(); _smoke.Remove(s); }
        int linkX = Game.Link.X - _x0, linkY = Game.Link.Y - _y0;
        _time++;
        switch (_stage)
        {
            case Wait:
                if (linkY > 383) break;
                for (int i = 0; i < 4; i++) _flying[i] = (linkX, linkY, 0, 0x60 + 0x20 * i);
                (_stage, _time) = (Fly, 0);
                Game.Memory.flag_is_link_immobilized = 1;            // er bleibt sofort stehen
                Log("die Schwerter fliegen los");
                break;
            case Fly:
                Game.Memory.flag_is_link_immobilized = 1;
                FlyOut();
                if (_flying.Any(f => f.Wait > 0)) break;
                Game.Memory.flag_is_link_immobilized = 0;
                _stage = Fight;
                Next(Game.Launch.Has("GBA_FEUER") ? 3 : 0, 0x20);
                break;
            case Fight:
                // war kein Platz fuer den Naechsten oder ist er verschwunden: noch einmal
                if (Game.Actors.OfType<Sprite>().Any(s => s.Exists && s.ModType is FourLinks)) _lost = 0;
                else if (++_lost > 60) Next(_who, 0x20);
                break;
            case Circle:
                if (_angle < 0) { (_angle, _radius, _time) = (0, 0x80, 0); Game.Sound.FadeOutMusic(); }
                Game.Memory.flag_block_link_menu = 1;
                Game.Memory.flag_is_link_immobilized = (byte)(_time < 160 ? 1 : 0);
                if (_time % 2 == 0) { _angle++; if (_radius > 0x28) _radius--; }
                if (_time >= 160 && linkX is >= 369 and <= 383 && linkY is >= 369 and <= 383) Game.Memory.flag_is_link_immobilized = 1; else break;
                if (_angle % 64 != 0) break;
                for (int i = 0; i < 4; i++) { var (x, y) = Around(i); _flying[i] = (x, y, 0, 0); }
                (_stage, _time) = (Unite, 0);
                break;
            case Unite:
                Game.Memory.flag_is_link_immobilized = 1;
                if (_time == 0x20) Play("4F");
                if (_time < 0x20) break;
                for (int i = 0; i < 4; i++) Close(ref _flying[i], linkX, linkY - 16, 6 / 16.0);
                if (_time < 0x80) break;
                (_stage, _time) = (Over, 0);
                Game.Link.Facing = Facing.Down;
                Game.Sound.PlayEffect(SoundEffect.SwordShine);
                Game.Graphics.Sky.Flash(1);
                Log("die Schwerter sind vereint");
                break;
            case Over:
                Game.Memory.flag_is_link_immobilized = 1;
                Game.Memory.link_force_hold_sword_up = 1;        // 1885 in der ROM: er reckt sein eigenes Schwert in die Hoehe
                if (_time % 100 == 5) Log($"haelt hoch: Schwert {Game.Memory.link_sword_type}, schaut {Game.Link.Facing}");
                if (_time == 0x32) Game.Sound.PlayMusic(Tones.Ending);
                if (_time > 0x225) Game.Graphics.Grade.Fade = Math.Max(0, 1 - (_time - 0x225) / 32f);
                if (_time < 0x225 + 40) break;
                Free();
                return true;
        }
        if (_stage is Fly or Circle or Unite && (_stage != Circle || _angle >= 0)) for (int i = 0; i < 4; i++) Sparkle(i);
        if (_stage != Circle) _angle = -1;
        Hum(_stage == Fly ? "d2" : _stage == Circle && _angle >= 0 ? "d1" : null);          // Dauertoene 2 und 1 der ROM (0A3E)
        return false;
    }

    // Toene, die es nur auf dem GBA gibt
    private void Play(string name) { if (!Game.Sound.PlayEffectFile(_ctx, _rom.Sound(name), 0, Loud)) _ctx.LogWarning($"Ton {name} fehlt"); }

    private void Hum(string name)
    {
        if (name == _humming) return;
        _humming = name;
        _hum?.Stop(0.1);
        _hum = name == null ? null : Game.Sound.PlayLoop(_ctx, _rom.Sound(name), Loud, 0, false);
        Log(name == null ? "Dauerton aus" : $"Dauerton {name}{(_hum == null ? " fehlt" : "")}");
    }
    private SoundLoop _hum;
    private string _humming;
    private const float Loud = 0.5f;

    // 1233BC der ROM, dieselbe Routine wie AncillaAdd_SwordChargeSparkle auf dem SNES: jedes Schwert funkelt, solange ein Platz frei ist
    private void Sparkle(int i)
    {
        var (x, y, z, wait) = _flying[i];
        if (_stage == Fly && wait == 0) return;
        if (_stage == Circle) (x, y, z) = (Around(i).X, Around(i).Y, 0);
        int slot = 9;
        while (slot > 0 && Game.Memory.ancilla_type[slot] != 0) slot--;
        if (slot == 0) return;
        int r = Random(256), sx = _x0 + (int)x + 2 + (r >> 5), sy = _y0 + (int)y - 2 - (int)z + (r & 15);
        Game.Memory.ancilla_type[slot] = 0x3C;
        Game.Memory.ancilla_floor[slot] = Game.Memory.link_is_on_lower_level;
        Game.Memory.ancilla_item_to_link[slot] = 0;
        Game.Memory.ancilla_timer[slot] = 4;
        (Game.Memory.ancilla_x_lo[slot], Game.Memory.ancilla_x_hi[slot]) = ((byte)sx, (byte)(sx >> 8));
        (Game.Memory.ancilla_y_lo[slot], Game.Memory.ancilla_y_hi[slot]) = ((byte)sy, (byte)(sy >> 8));
    }

    private static void Close(ref (double X, double Y, double Z, int Wait) f, double x, double y, double speed)
    {
        double dx = x - f.X, dy = y - f.Y, most = Math.Max(Math.Abs(dx), Math.Abs(dy));
        if (most <= speed) (f.X, f.Y) = (x, y);
        else (f.X, f.Y) = (f.X + dx / most * speed, f.Y + dy / most * speed);
    }

    private void FlyOut()
    {
        bool there = true;
        for (int i = 0; i < 4; i++)
        {
            Close(ref _flying[i], s_to[i].X, s_to[i].Y - 16, 0.5);
            there &= _flying[i].X == s_to[i].X && _flying[i].Y == s_to[i].Y - 16;
        }
        if (!there) return;
        for (int i = 0; i < 4; i++)
        {
            ref var f = ref _flying[i];
            if (f.Wait == 0) continue;
            f.Wait--;
            if (f.Wait == 0x41) Play("4E");
            if (f.Wait < 0x40) f.Z += (0x40 - f.Wait) / 16.0;
        }
    }

    private (double X, double Y) Around(int i)
    {
        double a = (i * 16 + _angle) * Math.PI / 32;
        return (373 + Math.Sin(a) * _radius, 368 - Math.Cos(a) * _radius);        // C14C8 der ROM: 0 ist oben, dann im Uhrzeigersinn
    }

    /// <summary>Die fliegenden Schwerter, auch waehrend ein Menue offen ist.</summary>
    public void DrawSwords()
    {
        if (_swords == null || _stage is not (Fly or Circle or Unite) || _stage == Circle && _angle < 0) return;
        for (int i = 3; i >= 0; i--)
        {
            var (x, y, z, wait) = _flying[i];
            if (_stage == Fly && wait == 0) continue;
            if (_stage == Circle) (x, y, z) = (Around(i).X, Around(i).Y, 0);
            int sx = _x0 + (int)Math.Round(x), sy = _y0 + (int)Math.Round(y);
            if (z < 32) { Dark(0x28, sx + 2, false); Dark(0x28, sx + 10, true); }          // 11C858 der ROM: zwei halbe, weiter oben ein kleiner
            else if (z < 64) Dark(0x38, sx + 6, false);
            // Zeichenebene ganz vorn (D01C8 der ROM): vor Link und dem Funkeln; Gruen vor Rot vor Blau vor Lila
            Game.Graphics.DrawWorldInFront(_layers[i], 0, sx, sy - 1 - (int)z, 3);
            void Dark(int ch, int x, bool flip) => Game.Graphics.DrawWorldStanding(Game.Graphics.SpriteChars(ch, 8, 4, flip), 0, x, sy + 32, _y0, 2);
        }
    }
}
