using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Der Raubschleim: die neue Figur F8 der GBA-Fassung. Bilder aus der ROM, Verhalten nach ihrer Routine dort (Europa 114FAC):
/// er schleicht auf Link zu, haelt ihn fest, nimmt den Schild, laeuft damit weg und fliegt davon. Wer ihn vorher besiegt, bekommt ihn zurueck.
/// </summary>
internal sealed class LikeLike : ModSpriteType
{
    private const int Stalks = 0, Holds = 1, Flees = 2, Flies = 3;

    /// <summary>Was er sich merkt (Klasse mit Feldern: so kommt es in Spielstaende).</summary>
    public sealed class Mind { public int State, Wait, Rest, Shield, Angle, Clock, HomeX, HomeY; public bool Sleeps, Away; }

    private readonly ModContext _ctx;
    private ModImage _picture, _struck;
    private readonly List<(int X, int Y, int Floor, int Shield, RoomId? Room, int Wait)> _drops = new();
    private readonly Dictionary<Sprite, (int State, int Shield, int X, int Y, int Floor)> _alive = new();
    private readonly Dictionary<(LinkSprite Look, int Mail), ModImage> _heads = new();
    private bool _swallowed, _hides, _hidden;

    public LikeLike(ModContext ctx)
    {
        _ctx = ctx;
        Game.Events.World.RoomEntered.Subscribe(e => { if (_alive.Values.Any(a => a.State == Holds)) Free(); _drops.Clear(); _alive.Clear(); });
        Game.Events.World.AreaEntered.Subscribe(e => { if (_alive.Values.Any(a => a.State == Holds)) Free(); _drops.Clear(); _alive.Clear(); });
        Game.Events.Frame.Ended.Subscribe(e => { Drop(); Show(); });
    }

    /// <summary>Das Bild des Schilds, den er fallen laesst.</summary>
    public DroppedShield Lost { get; } = new();

    public void Set(ModImage picture, ModImage struck) => (_picture, _struck) = (picture, struck);

    public override string Id => "LikeLike";
    public override int Health => 12;                             // Tabellen der ROM: 0C, Schadensklasse 05
    public override int ContactDamage => 5;
    public override bool StaysOffScreen => true;                  // ROM CC02C: drinnen verschwindet niemand, nur weil er weit weg ist; Tabelle 2A33CF hat fuer ihn 0

    public override void Update(Sprite s)
    {
        var m = s.Data<Mind>();
        m.Clock++;
        if (!Game.World.IsIndoors && Rests(s, m)) { _alive.Remove(s); return; }
        if (m.State == Holds && s.IsHit) Release(s, m, false);
        if (m.Wait > 0) m.Wait--;
        if (m.Rest > 0) m.Rest--;
        if (s.RecoilTimer is 0x0F or 0x0E && Game.Launch.Has("GBA_TEST")) _ctx.Log($"RAUBSCHLEIM gestossen {s.RecoilX},{s.RecoilY} bei {s.X & 511},{s.Y & 511}");
        if (!Recoils(s)) switch (m.State)
        {
            case Stalks: Stalk(s, m); break;
            case Holds: Hold(s, m); break;
            case Flees: Flee(s, m); break;
            default: Fly(s, m); break;
        }
        if (s.Exists) _alive[s] = (m.State, m.Shield, s.X, s.Y, s.Floor); else _alive.Remove(s);
    }

    // Draussen verschwindet eine Figur, sobald sie 64 Punkte aus dem Bild ist, und steht wieder an ihrem Platz, wenn der ins Bild kommt (ROM CC02C, wie im SNES-Spiel).
    // Triforge setzt die einer Mod alle auf einmal: bis dahin schlaeft er dort
    private static bool Rests(Sprite s, Mind m)
    {
        if (m.HomeX == 0) (m.HomeX, m.HomeY, m.Sleeps, m.Away) = (s.X, s.Y, true, true);
        static bool Near(int x, int y) => x - Game.Memory.BG2HOFS_copy2 is >= -64 and < 304 && y - Game.Memory.BG2VOFS_copy2 is >= -64 and < 304;
        if (!m.Sleeps)
        {
            if (Near(s.X, s.Y)) return false;
            (s.X, s.Y, s.Z, s.VelocityX, s.VelocityY, s.VelocityZ, s.Invincible) = (m.HomeX, m.HomeY, 0, 0, 0, 0, false);
            (m.State, m.Wait, m.Rest, m.Shield, m.Angle, m.Sleeps, m.Away) = (Stalks, 0, 0, 0, 0, true, false);
            s.Health = 12;
        }
        bool near = Near(m.HomeX, m.HomeY);
        m.Away |= !near;
        if (near && m.Away) m.Sleeps = false;
        return m.Sleeps;
    }

    // ROM C2DAC, dasselbe wie im SNES-Spiel: Schwert und Bumper (D9A94) stossen ihn weg, seine Routine wartet so lange. Nach einem harten Stoss steht er noch kurz
    private static readonly int[] s_pauses = { 3, 1, 0, 0 };
    private static bool Recoils(Sprite s)
    {
        int left = s.RecoilTimer;
        if ((left & 0x7F) == 0) { if (left != 0) s.RecoilTimer = 0; return false; }
        left--;
        if (left == 0 && (s.RecoilX is < -32 or >= 32 || s.RecoilY is < -32 or >= 32)) left = 0x90;
        s.RecoilTimer = left;
        if ((left & 0x80) != 0 || (Game.Memory.frame_counter & s_pauses[Math.Min(3, left >> 2)]) != 0) return true;
        var (x, y) = (s.VelocityX, s.VelocityY);
        (s.VelocityX, s.VelocityY) = (s.RecoilX, s.RecoilY);
        int walls = s.TouchesWall() ? (int)s.WallsHit & 15 : 0;
        if (walls == 0) s.Move();
        else if (walls < 4) s.RecoilX = 0;
        else s.RecoilY = 0;
        (s.VelocityX, s.VelocityY) = (x, y);
        return true;
    }

    /// <summary>Der Schild, den er zuletzt genommen hat, bis zum naechsten Eintritt in den Palast.</summary>
    public int Taken { get; set; }

    /// <summary>Er hat diesen Schild genommen (1 bis 3).</summary>
    public event Action<int> Stole;

    // ROM 114B30: auch wenn Link nach einem Treffer noch blinkt. Ohne Schild (0200233E) packt er nicht zu, in allen drei Fassungen
    private static bool CanGrab(Mind m) => m.Rest == 0 && Game.Memory.link_shield_type != 0 && Game.Memory.link_health_current != 0
        && Game.Memory.flag_is_link_immobilized == 0 && Game.Memory.link_player_handler_state == 0 && Game.World.IsPlaying;

    private void Stalk(Sprite s, Mind m)
    {
        int dx = Game.Link.X - s.X, dy = Game.Link.Y + 8 - s.Y;
        bool can = CanGrab(m);
        if (can && dx is >= -12 and < 12 && dy - 8 is >= -12 and < 12)      // ROM 114B84 und 114BAC
        {
            m.State = Holds;
            m.Wait = 0x7F;
            s.Invincible = true;
            Keep();
            Log("packt zu", s, m);
            return;
        }
        s.CheckContactWithLink();
        bool wall = s.Step();
        if (wall || m.Wait == 0)
        {
            m.Wait = Game.Random.Next(32) + 0x40;
            int way = Game.Random.Next(4);                         // rechts, links, unten, oben
            if (can && Math.Abs(dy) < 16) way = dx >= 0 ? 0 : 1;
            else if (can && Math.Abs(dx) < 16) way = dy >= 0 ? 2 : 3;
            s.VelocityX = way switch { 0 => 6, 1 => -6, _ => 0 };
            s.VelocityY = way switch { 2 => 6, 3 => -6, _ => 0 };
        }
    }

    private void Hold(Sprite s, Mind m)
    {
        Keep();
        // ROM 9F500, Tabelle 169872: das Steuerkreuz dreht ihn (rechts, links, unten, oben)
        int pad = Game.Memory.joypad1H_last & 15;
        if (pad != 0) Game.Memory.link_direction_facing = (byte)((pad >> 1) switch { 0 => 6, 1 => 4, 2 => 2, _ => 0 });
        s.X = Game.Link.X;
        s.Y = Game.Link.Y + 8;
        // jeder neue Knopfdruck kuerzt die Zeit
        if (((Game.Memory.filtered_joypad_H & 0xCF) | (Game.Memory.filtered_joypad_L & 0xF0)) != 0 && m.Wait > 0) m.Wait--;
        if (m.Clock % 32 == 0) s.PlaySound(Tones.Dig);
        if (m.Wait == 0) Release(s, m, true);
    }

    private void Release(Sprite s, Mind m, bool steals)
    {
        if (steals && Game.Memory.link_shield_type != 0)
        {
            Taken = m.Shield = Game.Memory.link_shield_type;
            Game.Memory.link_shield_type = 0;
            Stole?.Invoke(m.Shield);
            m.State = Flees;
            m.Wait = 0xFF;
            s.PlaySound(SoundEffect.CaneMagic);
        }
        else
        {
            m.State = Stalks;
            m.Rest = 0xBF;
        }
        s.Invincible = false;
        Free();
        Log(steals ? "hat den Schild" : "laesst los", s, m);
    }

    // Links neuer Zustand 1F der ROM: er kann nichts tun und ist nicht zu verletzen. Triforge kennt den Zustand nicht, diese zwei Merker leisten dasselbe
    private static void Keep() => Game.Memory.flag_is_link_immobilized = Game.Memory.link_disable_sprite_damage = 1;
    private static void Free() => Game.Memory.flag_is_link_immobilized = Game.Memory.link_disable_sprite_damage = 0;

    // Festgehalten zeichnet die ROM von Link nur den Kopf, vor dem Raubschleim (A4BEC: Haltung 5, Ebene 3; A52AC: ohne Schwert, Schild und Schatten; A62F2: ohne Koerper)
    private void Swallow()
    {
        _swallowed = true;
        if (!_hides) { _hidden = Game.Link.IsHidden; _hides = true; }
        Game.Link.IsHidden = true;
        var look = Game.Graphics.Link.Current ?? Game.Graphics.Link.Original;
        int mail = Game.Memory.link_armor & 3;
        if (!_heads.TryGetValue((look, mail), out var heads)) _heads[(look, mail)] = heads = Heads(look, mail);
        Game.Graphics.DrawWorldStanding(heads, Game.Memory.link_direction_facing >> 1 & 3, Game.Link.X, Game.Link.Y, Game.Link.Y + 25, 3);
    }

    // hoch, runter, links, rechts: Kacheln 1500, 1480, 14C0 und 14C0 auf Links Bogen (Tabellen 16C8E4, 16AF6C, 2A629C), links gespiegelt
    private static ModImage Heads(LinkSprite look, int mail)
    {
        var picture = new uint[64 * 16];
        for (int way = 0; way < 4; way++)
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    int from = way == 2 ? 15 - x : x, tile = way switch { 0 => 0x1500, 1 => 0x1480, _ => 0x14C0 } + (from >> 3) * 0x20 + (y >> 3) * 0x200;
                    int color = look.PixelIndex(tile, from & 7, y & 7);
                    if (color != 0) picture[y * 64 + way * 16 + x] = look.Color((MailColor)mail, color);
                }
        return new ModImage(64, 16, picture, 16, 16);
    }

    private void Show()
    {
        if (_hides && !_swallowed) { Game.Link.IsHidden = _hidden; _hides = false; }
        _swallowed = false;
    }

    private void Flee(Sprite s, Mind m)
    {
        // beim Loslassen steht er genau auf Link, dann laeuft er nach oben links
        var (x, y) = BossRules.Toward(Game.Link.X - s.X, Game.Link.Y + 8 - s.Y, 0x10);
        (s.VelocityX, s.VelocityY) = (-x, -y);
        s.CheckHitByLink();
        s.Step();
        if (m.Clock % 16 == 0) s.PlaySound(SoundEffect.DashStep);
        if (m.Wait != 0) return;
        m.State = Flies;
        s.VelocityX = s.VelocityY = s.VelocityZ = 0;
        s.PlaySound(SoundEffect.Fall);
        Log("fliegt davon", s, m);
    }

    private void Fly(Sprite s, Mind m)
    {
        // ohne Schwerkraft: das Tempo waechst bis 40, in Sechzehnteln
        if (m.Angle < 0x40) m.Angle += 2;
        s.Z += (m.Angle + (m.Clock & 15)) / 16;
        if (s.Z < 0xE0) return;
        Log("ist weg", s, m);
        s.Remove();
    }

    public override void Draw(Sprite s)
    {
        if (_picture == null) return;
        var m = s.Data<Mind>();
        if (m.Sleeps) return;
        int frame = (s.Slot + m.Clock >> (m.State == Stalks ? 4 : 2) ^ 1) & 1;
        s.DrawPriority = m.State == Flies ? 3 : 2;
        if (m.State == Holds) Swallow();
        // getroffen: erst grau, dann wieder die eigenen Farben, dabei wackelt er (siehe BossLooks)
        var image = s.HitFlash >= 0x14 ? _struck : _picture;
        int x = s.X + (s.HitFlash & 1) * 2, y = s.Y - s.Z;
        // Figuren liegen auf dem GBA vor Link, auch wenn er weiter unten steht; nur von der unteren Ebene aus dahinter
        // Stirbt er, liegt die Wolke vor ihm: die zeichnet das Spiel, und davor laege unser Bild sonst
        if (s.Floor > Game.Link.Floor || !s.IsAlive) Game.Graphics.DrawWorld(image, frame, x, y, s.DrawPriority);
        else Game.Graphics.DrawWorldInFront(image, frame, x, y, s.DrawPriority);
    }

    // der gestohlene Schild ist eine Figur des Spiels (E6): sie gibt genau den zurueck, den er genommen hat
    private void Drop()
    {
        // wer stirbt, laeuft nicht mehr durch Update: hier faellt es auf
        foreach (var (s, was) in _alive.ToArray())
        {
            if (s.IsAlive) continue;
            _alive.Remove(s);
            if (was.State == Holds) Free();
            if (Game.Launch.Has("GBA_TEST")) _ctx.Log($"RAUBSCHLEIM nicht mehr da, Zustand {s.State}, hatte Schild {was.Shield}, zuletzt {was.X & 511},{was.Y & 511}");
            if (was.Shield != 0) Deeds.Tell("gotcha");
            if (was.Shield != 0) _drops.Add((was.X, was.Y, was.Floor, was.Shield, Game.World.Room, 30));      // so lange dauert die Wolke
        }
        // nach einem geladenen Spielstand liegt er wieder da, aber ohne unser Bild; fuer den Spiegelschild hat das Spiel keins
        foreach (var s in Game.Actors.OfType<Sprite>().Where(s => s.Exists && (int)s.GameType == DroppedShield.Figure && s.Subtype == 3 && s.Look == null)) s.Look = Lost;
        for (int i = _drops.Count - 1; i >= 0; i--)
        {
            var d = _drops[i];
            if (d.Room != Game.World.Room) { _drops.RemoveAt(i); continue; }
            if (d.Wait > 0) { _drops[i] = d with { Wait = d.Wait - 1 }; continue; }
            _drops.RemoveAt(i);
            var shield = Game.Sprites[SpriteId.FighterShield].Spawn(d.X, d.Y);
            if (shield == null) { Game.Memory.link_shield_type = (byte)d.Shield; _ctx.LogWarning("Kein Platz fuer den Schild: Link hat ihn gleich wieder."); continue; }
            shield.Subtype = d.Shield;
            shield.Look = Lost;
            shield.Floor = d.Floor;
            _ctx.Log($"Raubschleim laesst Schild {d.Shield} fallen");
        }
    }

    private void Log(string what, Sprite s, Mind m)
    {
        if (Game.Launch.Has("GBA_TEST")) _ctx.Log($"RAUBSCHLEIM {what} bei {s.X & 511},{s.Y & 511} Schild Link {Game.Memory.link_shield_type} er {m.Shield}");
    }
}
