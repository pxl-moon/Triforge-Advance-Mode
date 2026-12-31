using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Was die vier Bosse im Palast anders machen als in ihren eigenen Raeumen. Zahlen und Ablaeufe stehen in der ROM
/// (Europa: Mothula FF1AC, Blind 101024, Arrghus 10D578, Helmasaur-Koenig FCABA). Das Spiel fuehrt den Boss selbst;
/// jedes Verhalten hier laesst es laufen und legt nur die Unterschiede davor oder dahinter.
/// </summary>
internal sealed class BossRules
{
    private const int Biter = 0x13, Fireball = 0x70, Bee = 0x79, Mothula = 0x88, Beam = 0x89, Arrghus = 0x8C, Puff = 0x8D, King = 0x92, Bubble = 0x9A, Blind = 0xCE;

    private readonly ModContext _ctx;
    private readonly Dictionary<int, Behavior> _of;
    private readonly HeadlessLook _headless = new();
    internal bool LooksOn;

    /// <summary>Linke obere Ecke des Raums (Welt).</summary>
    public int Left, Top;

    public BossRules(ModContext ctx)
    {
        _ctx = ctx;
        _of = new()
        {
            [Mothula] = new Moth(this), [Beam] = new MothBeam(), [Bee] = new Swarm(this), [Blind] = new BlindBody(this),
            [Arrghus] = new Cloud(this), [Puff] = new Electric(this), [Bubble] = new OneDive(), [King] = new Helmasaur(this),
        };
        _head = new BlindHead(this);
        Game.Events.Sprites.Damaging.Subscribe(Struck);
    }

    /// <summary>Steht dieser Puschel gerade unter Strom?</summary>
    public bool HasCurrent(Sprite s) => s.Behavior is Electric e && e.Mine(s).Charge > 0;

    /// <summary>Ein neuer Kampf.</summary>
    public void Begin(int left, int top)
    {
        (Left, Top) = (left, top);
        Rounds = Out = Smashed = 0;
        _dying = _struck = false;
    }

    /// <summary>Jedes Bild im Bossraum: wer neu dazugekommen ist, bekommt sein Verhalten.</summary>
    public void Adopt()
    {
        _headless.Gray = LooksOn;
        foreach (var s in All())
        {
            if (s.Behavior != null || !_of.TryGetValue((int)s.GameType, out var rule)) continue;
            if ((int)s.GameType == Blind && s.VarA != 0) { if (s.VarA != 1) Bump(s, 6); if (s.VarA == 2) s.Behavior = _head; continue; }
            if ((int)s.GameType == King && s.VarC >= 0x80) continue;      // ein Splitter der Maske
            s.Behavior = rule;
            if ((int)s.GameType == Blind) s.Look = _headless;
        }
    }

    private static Sprite[] All() => Game.Actors.OfType<Sprite>().Where(s => s.Exists).ToArray();
    private static IEnumerable<Sprite> Of(int type) => All().Where(s => (int)s.GameType == type);
    private static Sprite Spawn(int type, int x, int y, Action<Sprite> set) => Game.Sprites[(SpriteId)type].Spawn(x, y, set);
    private static void Bump(Sprite s, int kind) => Game.Memory.sprite_bump_damage[s.Slot] = (byte)(Game.Memory.sprite_bump_damage[s.Slot] & 0xF0 | kind);
    private static void NoDrop(Sprite s) => Game.Memory.sprite_flags5[s.Slot] &= 0xF0;
    private static void Sound(Sprite s, int third) => s.PlaySound((SoundEffect)(0x200 + third));
    private void Log(string what) { if (Game.Launch.Has("GBA_TEST")) _ctx.Log("BOSSREGEL " + what); }

    // so rechnet das Spiel: die laengere Achse bekommt das Tempo, die kuerzere ihren Anteil
    internal static (int X, int Y) Toward(int dx, int dy, int speed)
    {
        int ax = Math.Abs(dx), ay = Math.Abs(dy), most = Math.Max(ax, ay);
        return most == 0 ? (speed, speed) : (Math.Sign(dx) * (ax * speed / most), Math.Sign(dy) * (ay * speed / most));
    }

    private void Struck(DamageArgs e)
    {
        var s = e.Sprite;
        if (s.Behavior == _head)
        {
            e.Cancel = true;
            if (e.BySword) Knock(s, s.X - Game.Link.X, s.Y - s.Z - Game.Link.Y - 8);      // gezielt wird dorthin, wo man ihn fliegen sieht
        }
        else if (s.Behavior is Electric && e.BySword && ((Electric)s.Behavior).Mine(s).Charge > 0)
        {
            e.Cancel = true;                                         // ROM C48EE: der Puschel nimmt keinen Schaden, Link bekommt den Schlag
            if (Swords.Shock(s)) Log("Puschel hat Strom");
        }
        else if (s.Behavior is Helmasaur && s.Health is >= 0x20 and < 0xB0 && !e.ByHammer && (!e.BySword || e.Sword == SwordBlow.Beam))
        {
            e.Cancel = true;                                         // ROM FDEB8: solange die zweite Maske noch kommt, bleibt der Pfeil stecken und schadet nicht
            Log("Geschoss ohne Wirkung");
        }
    }

    // ---------------------------------------------------------------- Mothula: teilt sich in drei, nur eine ist echt

    private sealed class Moth(BossRules all) : Behavior
    {
        public sealed class Mind { public bool Ready, Copy; public int Gone; }
        private static readonly byte[] s_wings = { 0, 1, 2, 1 };

        public override void Update(Actor actor)
        {
            var s = (Sprite)actor;
            var m = Data<Mind>(s);
            if (!m.Ready)
            {
                m.Ready = true;
                m.Copy = !s.DiesLikeBoss;
                if (!m.Copy) s.Health = Math.Min(255, s.Health * 4);
                Bump(s, 7);
            }
            // sind beide Kopien besiegt, teilt sie sich wieder
            if (!m.Copy && s.AiState is 2 or 3 && Of(Mothula).Count(o => o.IsAlive) == 1) { if (++m.Gone > 2) Split(s, m); }
            else m.Gone = 0;
            switch (s.AiState)
            {
                case 1:
                    s.RunOriginal();
                    if (s.AiState == 2) { Split(s, m); s.IgnoreShots(1); }
                    break;
                case 2:
                    if (s.Timer == 0 && s.Y - all.Top - 256 <= 0x47) s.VarC = 6;       // oben an der Wand immer auf Link zu
                    s.RunOriginal();
                    if (s.AiState == 3) s.Timer = 0x6F;
                    break;
                case 3:
                    int timer = s.Timer;
                    if (timer is 0x50 or 0x20) s.Timer = timer == 0x50 ? 0x20 : 0x21;  // schiesst frueher, bleibt danach laenger stehen
                    s.RunOriginal();
                    if (timer is 0x50 or 0x20 && s.AiState == 3) s.Timer = timer;
                    if (timer == 0x50) foreach (var beam in Of(Beam).Where(b => b.Behavior == null))
                        if (beam.VelocityX == 0) beam.Remove(); else beam.X = s.X + Math.Sign(beam.VelocityX) * 16;
                    break;
                case 4: Circle(s, m); break;
                case 5:
                    s.Timer4 = 0x10;
                    s.RunOriginal();
                    Flap(s);
                    if (s.Timer == 0) Fly(s);
                    break;
                default: s.RunOriginal(); break;
            }
        }

        private void Split(Sprite s, Mind m)
        {
            m.Gone = 0;
            s.AiState = 4;
            s.Timer = 0xFF;
            all.Log("Mothula teilt sich");
        }

        private static void Fly(Sprite s)
        {
            s.VarG = 0x80;
            s.AiState = 2;
            s.IgnoreShots(0);
            s.Timer = 0x40;
            s.VelocityX = s.VelocityY = 0;
        }

        private static void Flap(Sprite s)
        {
            s.Subtype2++;
            int wing = s.Subtype2 >> 2 & 3;
            if (wing == 0) Sound(s, 2);
            s.Frame = s_wings[wing];
        }

        private void Circle(Sprite s, Mind m)
        {
            s.Timer4 = 0x10;                                       // solange unverwundbar
            s.RunOriginal();
            if (s.AiState != 4) return;
            int t = s.Timer, dx = all.Left + 0x70 - s.X, dy = all.Top + 256 + 0x90 - s.Y;
            var (x, y) = Toward(dx, dy, t <= 0x1F ? 0x60 : t <= 0x3F ? 0x50 : t <= 0x7F ? 0x40 : 0x30);
            bool near = dx is >= -0x28 and < 0x28 && dy is >= -0x28 and < 0x28;
            s.VelocityX = Math.Clamp(near ? -y : -y + x / 2, -0x7F, 0x7F);
            s.VelocityY = Math.Clamp(near ? x : x + y / 2, -0x7F, 0x7F);
            s.VelocityZ = 0;
            s.Move();
            Flap(s);
            if (t is 0xB0 or 0x50)
                Spawn(Mothula, s.X, s.Y, c =>
                {
                    c.AiState = 5;
                    c.DiesLikeBoss = false;
                    c.Health = 1;
                    c.Timer = t;
                    c.Timer4 = 0x10;
                    c.Z = s.Z;
                    c.Frame = s.Frame;
                    NoDrop(c);
                });
            if (t != 0x10) return;
            Fly(s);
            var live = Of(Mothula).Where(o => o.IsAlive).ToArray();
            var other = live[Game.Random.Next(live.Length)];       // welche ist die echte?
            (s.X, s.Y, s.Z, other.X, other.Y, other.Z) = (other.X, other.Y, other.Z, s.X, s.Y, s.Z);
            all.Log($"Mothula: {live.Length} fliegen");
        }

        // aus einer besiegten Kopie kommen vier Bienen
        public override void Died(Actor actor)
        {
            var s = (Sprite)actor;
            if (!Data<Mind>(s).Copy) return;
            int[] speeds = { 0xF, 5, -5, -0xF, 0x14, 0xA, -0xA, -0x14 };
            for (int i = 0; i < 4; i++)
                Spawn(Bee, s.X, s.Y - s.Z, b =>
                {
                    b.AiState = 1;
                    b.HeadDirection = 0;
                    b.VarA = b.Timer = 0x20;
                    b.Timer5 = 0x60;
                    b.VelocityX = b.VelocityY = speeds[Game.Random.Next(8)] / 4;
                    Bump(b, 5);
                    NoDrop(b);
                });
            all.Log("Mothulas Kopie besiegt, Bienen");
        }
    }

    // die ersten 16 Bilder zielt der Strahl auf Link, und er zieht keine Spur
    private sealed class MothBeam : Behavior
    {
        public override void Update(Actor actor)
        {
            var s = (Sprite)actor;
            if (s.Timer != 0) (s.VelocityX, s.VelocityY) = Toward(Game.Link.X - s.X, Game.Link.Y + 8 - s.Y, 0x10 + (s.Slot & 7));
            byte clock = Game.Memory.frame_counter;
            if (((s.Slot ^ clock) & 3) == 0) Game.Memory.frame_counter = (byte)(clock ^ 2);
            s.RunOriginal();
            Game.Memory.frame_counter = clock;
        }
    }

    // Nach einer Weile kehren die Bienen zur echten Mothula zurueck und verschwinden dort (D0FA0). Die ROM fragt nicht, ob sie noch lebt:
    // nach ihrem Tod fliegen sie an die Stelle, wo sie zuletzt war
    private sealed class Swarm(BossRules all) : Behavior
    {
        public sealed class Mind { public int Age, X, Y; public bool Home; }

        public override void Update(Actor actor)
        {
            var s = (Sprite)actor;
            var m = Data<Mind>(s);
            var moth = Of(Mothula).FirstOrDefault(o => o.DiesLikeBoss);
            if (moth != null) (m.X, m.Y, m.Home) = (moth.X, moth.Y - moth.Z, true);
            if (++m.Age > 0xD8 && m.Home)
            {
                int dx = m.X - s.X, dy = m.Y - s.Y;
                int slack = moth == null ? -2 : 0;      // steht das Ziel still, springt eine Biene (1,5 Punkte je Bild) sonst ewig darueber hin und her
                if (-dx >= slack && -dx <= 0x17 && -dy >= slack && -dy <= 0x17) { all.Log($"Biene zurueck, Mothula {(moth is { IsAlive: true } ? "lebt" : "tot")}"); s.Remove(); return; }
                s.Timer = 2;
                (s.VelocityX, s.VelocityY) = Toward(dx, dy, 0x18);
            }
            s.RunOriginal();
        }
    }

    // ---------------------------------------------------------------- Blind: seine Koepfe muss man auf ihn schlagen

    /// <summary>Runden zu drei Treffern, Koepfe in der Luft, Koepfe in den Koerper geschlagen.</summary>
    public int Rounds { get; private set; }
    public int Out { get; private set; }
    public int Smashed { get; private set; }
    private bool _dying, _struck;
    private readonly BlindHead _head;

    // ohne Kopf, solange einer fliegt. Die ROM (1020AE) blendet genau ein Teil aus, den Kopf (80 bis 8C); 8E sind die Schultern und bleiben
    private sealed class HeadlessLook : ILook
    {
        public bool Headless, Gray;
        public void Draw(Actor actor, int frame)
        {
            BossLooks.Paint((Sprite)actor, Gray, Headless ? piece => (piece.Tile & 0xF1) == 0x80 && (piece.Tile & 0xF) != 0xE ? null : piece : null);
        }
    }

    private sealed class BlindBody(BossRules all) : Behavior
    {
        public override void Update(Actor actor)
        {
            var s = (Sprite)actor;
            if (s.VarA != 0) { s.RunOriginal(); return; }
            Bump(s, 6);
            int was = s.VarC;
            if (all.Smashed >= 6 && !all._struck)
            {
                // ein Bild lang noch er selbst, ganz und schon grau: dieses Bild bleibt stehen, bis die Explosionen anfangen (BossLooks.Keep)
                all._struck = true;
                s.Invincible = true;
                all._headless.Headless = false;
                s.HitFlash = 0x7F;
                var (x, y) = (s.X, s.Y);
                s.RunOriginal();
                (s.X, s.Y) = (x, y);                                // erst gezeichnet, dann weitergeflogen: sonst laege das graue Bild daneben
                return;
            }
            if (all.Smashed >= 6 && !all._dying)
            {
                // das Ende laeuft wie bei seinem dritten Kopf im Spiel
                all._dying = true;
                s.Invincible = false;
                s.SubpixelZ = 2;
                Game.Memory.sprite_limit_instance = 2;
                s.RecoilTimer = 0xB;
                s.Timer5 = 0;
                all._headless.Headless = false;
                all.Log("Blind besiegt");
                s.RunOriginal();
                return;
            }
            Game.Memory.sprite_limit_instance = 0;                  // sonst stuerbe er nach neun Treffern
            all._headless.Headless = all.Out > 0;
            s.Invincible = all.Out > 0;                             // solange ein Kopf fliegt, ist er unverwundbar
            // solange er sich verwandelt, kann keiner den anderen treffen
            byte safe = Game.Memory.link_disable_sprite_damage;
            if (was <= 1) { s.Invincible = true; Game.Memory.link_disable_sprite_damage = 1; }
            s.RunOriginal();
            Game.Memory.link_disable_sprite_damage = safe;
            if (s.VarC != 6 || was == 6) return;
            // drei Treffer: erst fliegt ein Kopf, dann zwei, dann drei
            all.Rounds++;
            var heads = Of(Blind).Where(h => h.VarA == 2 && h.Behavior == null).Take(1).ToList();      // den ersten hat das Spiel gemacht
            while (heads.Count < all.Rounds && Spawn(Blind, s.X, s.Y, h => { h.VarA = 2; h.Frame = 0; }) is { } more) heads.Add(more);
            for (int i = 0; i < heads.Count; i++) all.SetHead(heads[i], s, 0x30 * (i + 1));
            int n = heads.Count;
            all.Out = n;
            all.Log($"Blind Runde {all.Rounds}: {n} Koepfe");
        }
    }

    private void SetHead(Sprite h, Sprite body, int wait)
    {
        Dress(h);
        h.X = body.X;
        h.Y = body.Y + 0x17;
        h.VelocityX = h.VelocityY = 0;
        h.RecoilTimer = 0;
        h.HitFlash = 0;
        h.Behavior = _head;
        var m = _head.Mine(h);
        (m.Wait, m.State, m.Clock, m.Hold, m.Walls, m.Rest) = (wait, 0, 0, 0, 0, 0);
        // ROM 10235E: jeder Kopf fliegt zuerst zur Mitte des Raums
        Turn(h, body.Y);
        (m.Fresh, m.Side, m.Down) = (true, h.VarG, h.AnimationClock);
    }

    // Einen neuen Kopf richtet das Spiel ein Bild spaeter noch einmal als Koerper ein. Die ROM macht das vorher (10228C), deshalb steht es in
    // seinem ersten eigenen Bild noch einmal hier. Sonst flog er immer nach rechts unten, von ganz unten im Raum aus also hinaus
    private void Dress(Sprite h)
    {
        var g = Game.Memory;
        int k = h.Slot;
        h.VarA = 2;
        g.sprite_flags3[k] = 0x1B;                                  // wie im Spiel (5B), aber das Schwert soll ihn treffen
        g.sprite_oam_flags[k] = 0xB;
        g.sprite_defl_bits[k] = 0;
        g.sprite_flags2[k] = 1;
        g.sprite_flags4[k] = 0;
        g.sprite_flags[k] = 0;
        Bump(h, 6);
        g.sprite_ignore_projectile[k] = 0;
        g.sprite_delay_aux2[k] = 0;
        h.VarC = 0;
        h.HeadDirection = 0;
        h.Z = 0x17;
        h.Health = 0x80;
    }

    private void Turn(Sprite h, int y)
    {
        h.VarG = h.X - Left >= 0x80 ? 1 : 0;
        h.AnimationClock = y - Top - 256 >= 0x80 ? 1 : 0;
    }

    internal bool Hangs(Sprite h) => h.Behavior == _head && _head.Mine(h) is { State: 0, Hold: > 0 and < 0x50 };

    /// <summary>Ein Schwerthieb: der Kopf fliegt von Link weg.</summary>
    public void Knock(Sprite h, int dx, int dy)
    {
        var m = _head.Mine(h);
        if (m.Wait > 0 || m.Rest > 0) return;
        (m.State, m.Walls, m.Rest) = (1, 0, 10);
        (h.VelocityX, h.VelocityY) = Toward(dx, dy, 0x30);
        h.PlaySound(SoundEffect.Tink);
        h.PlaySound(Tones.Knock);
        Log($"Blinds Kopf weggeschlagen {h.VelocityX},{h.VelocityY}");
    }

    private sealed class BlindHead(BossRules all) : Behavior
    {
        public sealed class Mind { public int State, Wait, Clock, Hold, Walls, Rest, Side, Down; public bool Fresh; }
        public Mind Mine(Actor a) => Data<Mind>(a);

        public override void Update(Actor actor)
        {
            var s = (Sprite)actor;
            var m = Data<Mind>(s);
            if (m.Fresh)
            {
                m.Fresh = false;
                all.Dress(s);
                (s.VarG, s.AnimationClock) = (m.Side, m.Down);
            }
            if (m.Rest > 0) m.Rest--;
            // mit laufender Uhr zeichnet und dreht das Spiel den Kopf nur; der Flug steht hier. Weggeschlagen dreht er sich nicht
            var g = Game.Memory;
            int k = s.Slot;
            var (turn, look) = (g.sprite_subtype[k], s.HeadDirection);
            if (m.Wait == 0 && m.State == 0 && m.Hold == 0 && all.Smashed > 0 && (m.Clock + 1 & 0x7F) == 0) Spit(s);
            else { s.Timer = 2; s.RunOriginal(); }
            if (m.State == 1) (g.sprite_subtype[k], s.HeadDirection) = (turn, look);
            // der Hieb wirkt sofort: das Spiel liesse ihn erst zurueckprallen und meldete den Treffer sechs Bilder spaeter
            if (s.RecoilTimer > 0 && (g.button_mask_b_y & 0x80) != 0) { s.RecoilTimer = 0; all.Knock(s, s.X - Game.Link.X, s.Y - s.Z - Game.Link.Y - 8); }
            if (m.Wait > 0) { m.Wait--; return; }
            var body = Of(Blind).FirstOrDefault(b => b.VarA == 0 && b.IsActive);
            if (body == null) { s.Remove(); return; }
            s.CheckContactWithLink();
            if (m.State == 1) { Thrown(s, m, body); return; }
            if (m.Hold > 0) { m.Hold--; return; }
            m.Clock++;
            if ((m.Clock & 0x7F) == 0 && all.Smashed == 0) { m.Hold = 0x58; return; }     // der erste bleibt stehen: die Gelegenheit
            // die Wende kommt nur genau auf ihrer Linie; wer dahinter ist und weiter hinaus will, kehrt sofort um
            int fx = s.X - all.Left, fy = s.Y - all.Top - 256;
            if (fx > 0xA0 && (s.VarG & 1) == 0 || fx < 0x50 && (s.VarG & 1) == 1) s.VarG++;
            if (fy > 0xB8 && (s.AnimationClock & 1) == 0 || fy < 0x48 && (s.AnimationClock & 1) == 1) s.AnimationClock++;
            int right = s.VarG & 1, a = s.AnimationClock & 1;
            if (s.VelocityX != (right == 0 ? 0x10 : -0x10)) s.VelocityX += right == 0 ? 1 : -1;
            if ((s.X - all.Left & 0xFE) == (right == 0 ? 0x98 : 0x58)) s.VarG++;
            if (s.VelocityY != (a == 0 ? 0xC : -0xC)) s.VelocityY += a == 0 ? 1 : -1;
            if ((s.Y - all.Top & 0xFE) == (a == 0 ? 0xB0 : 0x50)) s.AnimationClock++;
            s.VelocityZ = 0;
            s.Move();
        }

        // ein Bild lang fuehrt das Spiel den Kopf, damit er seine Feuerkugel spuckt (alle 128 Bilder, dorthin, wohin er gerade schaut)
        private void Spit(Sprite s)
        {
            var was = (s.X, s.Y, s.VelocityX, s.VelocityY, s.VarG, s.AnimationClock);
            int before = Game.Launch.Has("GBA_TEST") ? Of(0x55).Count() : 0;
            (s.Timer, s.Subtype2, s.SubpixelZ) = (0, 0x1F, 4);
            s.RunOriginal();
            (s.X, s.Y, s.VelocityX, s.VelocityY, s.VarG, s.AnimationClock) = was;
            if (Game.Launch.Has("GBA_TEST")) all.Log($"Kopf spuckt: Feuerkugeln {before} -> {Of(0x55).Count()}");
        }

        private void Thrown(Sprite s, Mind m, Sprite body)
        {
            s.VelocityZ = 0;
            int x = s.VelocityX, y = s.VelocityY;
            s.Move();
            bool wall = s.TouchesWall();
            int rx = s.X - all.Left, ry = s.Y - all.Top - 256;
            bool side = wall && (s.WallsHit & (WallSides.Left | WallSides.Right)) != 0 || rx is < 0x10 or > 0xE0, high = wall && !side || ry is < 0x18 or > 0xD8;
            if (side || high)
            {
                if (side) x = rx < 0x80 ? Math.Abs(x) : -Math.Abs(x);
                if (high) y = ry < 0x80 ? Math.Abs(y) : -Math.Abs(y);
                (s.VelocityX, s.VelocityY) = (x, y);
                if (++m.Walls < 3) return;
                // nach dem dritten Abprall fliegt er wieder von allein
                (m.State, m.Clock) = (0, 0);
                (s.VelocityX, s.VelocityY) = (x / 4, y / 4);
                all.Turn(s, s.Y);
                return;
            }
            if (body.VarC is 0 or 1 or 6 or 7 || !s.Touches(body)) return;
            body.Invincible = false;
            body.RecoilX = x;
            body.RecoilY = y;
            body.RecoilTimer = 0xF;
            body.HitFlash = 0x20;
            body.PlaySound(SoundEffect.BossHit);
            all.Out--;
            all.Smashed++;
            all.Log($"Kopf in Blind geschlagen: {all.Smashed} von 6, {all.Out} noch in der Luft");
            s.Remove();
        }
    }

    // ---------------------------------------------------------------- Arrghus: Strom, Blasen und Sturmlauf

    private sealed class Cloud(BossRules all) : Behavior
    {
        public sealed class Mind { public bool Ready; public int Step, Clock; }

        public override void Update(Actor actor)
        {
            var s = (Sprite)actor;
            var m = Data<Mind>(s);
            if (!m.Ready) { m.Ready = true; s.Health = Math.Min(255, s.Health * 4); Bump(s, 7); }
            if (s.AiState != 5)
            {
                int before = s.AiState;
                s.RunOriginal();
                // das Spiel setzt nur die halbe Lage ueber Link; hier liegt die Raummitte zwischen zwei Haelften
                if (before == 3 && s.AiState == 4) (s.X, s.Y) = (Game.Link.X, Game.Link.Y);
                if (s.AiState == 5) Swim(s, m, "gelandet");
                return;
            }
            if (m.Step == 1) (s.VelocityX, s.VelocityY) = Toward(all.Left + 0x7C - s.X, all.Top + 256 + 0x30 - s.Y, 0x30);
            if (m.Step == 2 && m.Clock > 0)
            {
                if (--m.Clock == 0x10) (s.VelocityX, s.VelocityY) = Toward(Game.Link.X - s.X, Game.Link.Y + 8 - s.Y, 0x40);
                s.Timer = Math.Max(1, m.Clock);
            }
            bool moves = s.Timer == 0;
            var (x, y) = (s.VelocityX, s.VelocityY);
            s.RunOriginal();
            if (s.AiState != 5 || !moves) return;
            switch (m.Step)
            {
                case 0:                                              // schwimmt und prallt ab, alle 64 Bilder eine Blase
                    if ((Game.Memory.frame_counter & 0x3F) == 0) Blow(s);
                    if (--m.Clock <= 0) { m.Step = 1; all.Log("Arrghus schwimmt nach oben"); }
                    break;
                case 1:
                    if (s.X - all.Left - 0x7C is >= 0 and <= 0x1F && s.Y - all.Top - 256 - 0x30 is >= 0 and <= 0x1F || --m.Clock < -300)
                    {
                        (m.Step, m.Clock) = (2, 0x20);
                        s.VelocityX = s.VelocityY = 0;
                    }
                    break;
                default:                                             // auf Link zu, bis eine Wand kommt
                    if ((Game.Memory.frame_counter & 7) == 0) Blow(s);
                    if ((x, y) != (s.VelocityX, s.VelocityY)) Swim(s, m, "Sturm vorbei");
                    break;
            }
        }

        private void Swim(Sprite s, Mind m, string why)
        {
            (m.Step, m.Clock) = (0, 0xC0);
            s.VelocityX = s.VelocityY = 0x20;
            if (Game.Random.Next(2) == 0) s.VelocityX = 0x40; else s.VelocityY = 0x40;
            all.Log($"Arrghus {why}, Leben {s.Health}");
        }

        private static void Blow(Sprite s)
        {
            if (BossRules.Of(Bubble).Count() >= 8) return;
            Spawn(Bubble, s.X, s.Y, b =>
            {
                (b.VarA, b.VarB, b.VarC, b.HeadDirection) = (s.X & 255, s.X >> 8, s.Y & 255, s.Y >> 8);
                NoDrop(b);
                Bump(b, 5);
            });
        }
    }

    // ROM 10DD46: beim Abreissen steht ein Puschel mit halber Wahrscheinlichkeit 128 Bilder unter Strom. Danach nicht wieder, bis er am Boss war:
    // solange er lose ist, wird die Wartezeit jedes Bild neu gesetzt, ablaufen kann sie nur am Boss
    private sealed class Electric(BossRules all) : Behavior
    {
        public sealed class Mind { public bool Ready; public int Wait, Charge, Step; }      // Step wie in der ROM: 0 am Boss, 1 lose, 2 geladen
        public Mind Mine(Actor a) => Data<Mind>(a);

        public override void Update(Actor actor)
        {
            var s = (Sprite)actor;
            var m = Data<Mind>(s);
            if (!m.Ready)
            {
                m.Ready = true;
                s.Health = Math.Min(255, s.Health * 4);
                Bump(s, 7);
                m.Wait = Again;
            }
            if (m.Wait > 0) m.Wait--;
            if (m.Charge > 0) m.Charge--;
            int color = s.OamFlags;
            if (s.Look == null && m.Charge > 0 && (Game.Memory.frame_counter & 4) != 0) s.OamFlags = color & ~0xE | 2;       // flackert
            int shown = s.OamFlags;
            s.RunOriginal();
            if (s.Exists && s.OamFlags == shown) s.OamFlags = color;
            if (s.AiState == 0) { m.Step = 0; return; }
            if (m.Step == 0) m.Step = 1;
            if (m.Step == 1 && m.Wait == 0) { if (Game.Random.Next(2) == 0 || Game.Launch.Has("GBA_STROM")) { (m.Charge, m.Step) = (0x80, 2); all.Log($"Puschel #{s.Slot} geladen"); } else { m.Wait = Again; all.Log($"Puschel #{s.Slot} lose ohne Strom"); } }
            else if (m.Charge == 0) (m.Wait, m.Step) = (Again, 1);
        }

        private static int Again => Game.Random.Next(64) + 0x80;
    }

    // Arrghus' Blasen: ein Sprung, dann sind sie weg
    private sealed class OneDive : Behavior
    {
        public sealed class Mind { public bool Jumped; }

        public override void Update(Actor actor)
        {
            var s = (Sprite)actor;
            var m = Data<Mind>(s);
            if (s.AiState >= 3) m.Jumped = true;
            s.RunOriginal();
            if (m.Jumped && s.AiState == 0) s.Remove();
        }
    }

    // ---------------------------------------------------------------- Helmasaur-Koenig: die Maske waechst nach

    private sealed class Helmasaur(BossRules all) : Behavior
    {
        public sealed class Mind { public bool Ready; public int Stage, Flash; }

        // 0: Maske ganz, 1 und 2: gesprungen, 3: ab. Zweimal: C0 bis 20, dann 1F bis 0
        private static int Stage(int health) => health switch { >= 0xC0 => 0, >= 0xB8 => 1, >= 0xB0 => 2, >= 0x20 => 3, >= 0x1C => 0, >= 0x14 => 1, >= 0x0C => 2, _ => 3 };
        private static readonly int[] s_same = { 0x30, 0x2C, 0x24, 0x10 };       // so viel Leben haette er im Spiel in dieser Stufe

        public override void Update(Actor actor)
        {
            var s = (Sprite)actor;
            var m = Data<Mind>(s);
            if (!m.Ready) { m.Ready = true; s.Health = Math.Min(255, s.Health * 4); Bump(s, 7); }
            if (s.HitFlash > m.Flash && s.Health is >= 0x20 and < 0xB0 && IsShot())
            {
                // ROM C1A6A: so ein Treffer wird ganz uebersprungen, er blitzt nicht auf und schreit nicht. Das Spiel hat in diesem Bild beides schon gesetzt
                s.HitFlash = m.Flash;
                Game.Memory.sprite_F[s.Slot] = Game.Memory.sprite_give_damage[s.Slot] = 0;
                if ((Game.Memory.sound_effect_2 & 0x3F) == Shout) Game.Memory.sound_effect_2 = 0;
                all.Log("Geschoss bleibt stecken");
            }
            int health = s.Health, stage = Stage(health);
            m.Flash = Math.Max(0, s.HitFlash - 1);
            if (stage != m.Stage) { all.Log($"Helmasaur Stufe {stage}, Leben {health:X}"); m.Stage = stage; }
            if (stage == 0 && s.VarE != 0 && health < 0x20)
            {
                s.VarE = 0;
                health &= 0xFC;
                foreach (var (x, y) in new[] { (16, 0), (0, 16), (-16, 0) }) Burst(s, x, y);
            }
            bool last = health <= 0x0B, bare = stage == 3;
            s.IgnoresProjectiles = false;                            // erst zaehlt nur das Schwert (Struck), am Ende nur Geschosse
            s.SwordClinks = bare && last;
            int before = s.AiState, mouth = s.Timer3;
            bool spits = bare && mouth is 0x40 or 0x20;
            if (bare && mouth == 0x40) s.Timer3 = 0x41;              // kein Feuer, kein Schwanz: kleine Helmasaurier
            s.Health = s_same[stage];
            s.RunOriginal();
            if (!s.Exists) return;
            s.Health = Math.Max(0, health - (s_same[stage] - s.Health));
            if (bare && mouth == 0x40) s.Timer3 = 0x40;
            if (spits && bare) Bite(s);
            if (before == s.AiState || bare || health >= 0x20) return;
            if (s.AiState == 1) { s.VelocityX *= 2; s.VelocityY *= 2; }
            if (s.AiState is 1 or 3) s.Timer >>= 1;
        }

        // Kam der letzte Treffer von einem Geschoss, das in der ROM durch C17D8 geht? 0 Bumerang, 6 und 9 Pfeile, 7 Enterhaken, B und C Feuer- und Eisstab;
        // 1 haben Schwertstrahl, Somaria und Byrna, aber auch ein kleiner Stich mit dem Schwert: dann entscheidet, ob so ein Geschoss da ist
        private const int Shout = 0x21;
        private static bool IsShot()
        {
            int kind = Game.Memory.damage_type_determiner;
            return kind is 0 or 6 or 7 or 9 or 0xB or 0xC || kind == 1 && Enumerable.Range(0, 10).Any(i => Game.Memory.ancilla_type[i] is 0x01 or 0x0C or 0x31);
        }

        private void Bite(Sprite s)
        {
            Spawn(Biter, s.X, s.Y + 0x1C, b =>
            {
                b.Facing = Facing.Right;
                b.VarA = 0x10;
                b.AiState = 1;
                NoDrop(b);
                Bump(b, 6);
            });
            all.Log("Helmasaur spuckt einen kleinen");
        }

        private static void Burst(Sprite s, int x, int y)
        {
            var (ox, oy) = (s.X, s.Y);
            (s.X, s.Y) = (ox + x, oy + y);
            Game.Effects.BossExplosion(s);
            (s.X, s.Y) = (ox, oy);
        }
    }
}

internal static class SpriteFields
{
    /// <summary>Geschosse ignorieren ihn, solange der Wert nicht 0 ist.</summary>
    public static void IgnoreShots(this Sprite s, int ignore) => Triforge.Api.Game.Memory.sprite_ignore_projectile[s.Slot] = (byte)ignore;
}
