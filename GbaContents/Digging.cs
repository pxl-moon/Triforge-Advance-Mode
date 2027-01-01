using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Graben wie auf dem GBA (Europa A3358): Link graebt dort, wo er hinsieht, auch nach oben und unten, mit eigenen Bildern; er ist schneller fertig, und in der Erde liegt manchmal etwas.
/// Das SNES-Spiel kennt nur links und rechts. Den Ablauf behaelt das Spiel: nur nach oben und unten, und wo es selbst nicht graebt (<see cref="DigFields"/>), graebt an seiner
/// Stelle das Werkzeug von Triforge, an der Stelle der ROM.
/// </summary>
internal sealed class Digging
{
    private const int Buttons = 0x3A, Timer = 0x3D, Facing = 0x2F, Step = 0x30D, Tool = 0x300, Mode = 0x37A, Contest = 0x3FC, Kinds = 0xC4A, Across = 0xC04, Down = 0xBFA, Dirt = 0x17, Hidden = 0x1FE00;
    private const int ContestEnd = 0xB18, HeartPiece = 0xEB;

    // ROM 169948, 1699A0: wo die Erde aufgeht; 18112A: die Erdwolke in ihren zwei Haltungen; 16FDF4, 16FE14: die Sterne auf Stein; 16A8A2: wie lange jede Haltung bleibt.
    // Alle nach Richtung geordnet: oben, unten, links, rechts
    private static readonly (int X, int Y)[] s_spots = { (8, -2), (8, 22), (-2, 20), (20, 20) };
    private static readonly (int X, int Y)[] s_dirt = { (0, -6), (-24, 2), (0, 20), (-26, 2) };
    private static readonly (int X, int Y, int Middle)[] s_stars = { (0, -4, 9), (5, 21, 13) };
    private static readonly int[] s_times = { 7, 12, 10 };
    // ROM 16A89C: eine von 32 Stellen hat einen davon; 16A898: beim Mann mit dem Grabespiel; 2A, 0A und 53: je ein Schatz, einmal
    private static readonly byte[] s_finds = { 0xD8, 0xD8, 0xD8, 0xDF, 0xDF, 0xD9 }, s_prizes = { 0xDB, 0xDA, 0xD9, 0xDF };
    private static readonly (int Area, int X, int Y, byte Kind)[] s_treasures = { (0x2A, 15, 16, 0xD9), (0x0A, 15, 20, 0xD9), (0x53, 7, 16, 0xDA) };

    private readonly ModContext _ctx;
    private readonly Func<bool> _byHud;
    private readonly DigFields _fields = new();
    private byte[] _marks;
    private ModImage _picture;
    private int _look, _last, _dirt = -1, _stars = -1, _starX, _starY, _speed;
    private (int X, int Y) _dirtAt, _starsAt;
    private bool _posed, _due, _own;

    public Digging(ModContext ctx, Func<bool> byHud)
    {
        (_ctx, _byHud) = (ctx, byHud);
        Game.Events.Input.Read.Subscribe(e => Before(), HandlerOrder.Last);
        Game.Events.Player.ItemUsing.Subscribe(e => { if (e.Item == ItemId.Flute && Game.Memory.Byte(0xF34C) == 1) Begin(); });
        Game.Events.World.GroundDug.Subscribe(Dug);
        Game.Events.World.AreaEntered.Subscribe(e => _dirt = _stars = -1);
    }

    /// <summary>Die Schalter im Menue: die vier Richtungen und die Funde sind neuer Inhalt, ab Werk an; das Tempo ist ein geaenderter Wert und steht, bis jemand es waehlt, wie das GBA HUD: so bekommt es, wer schon im GBA Mode spielt.</summary>
    public bool FourWays { get => _ctx.Settings.Get("DigFourWays", true); set => _ctx.Settings.Set("DigFourWays", value); }
    public bool Quick { get => _ctx.Settings.Get("DigSpeed", _byHud()); set => _ctx.Settings.Set("DigSpeed", value); }
    public bool Finds { get => _ctx.Settings.Get("DigFinds", true); set => _ctx.Settings.Set("DigFinds", value); }

    public void Set(GbaPack rom) { (_marks, _picture) = (rom.DigPictures(), null); _fields.Set(rom); }

    // ohne eingelesene ROM bleibt alles wie im SNES-Spiel
    private bool Digs => _marks != null && Game.World.IsPlaying && (Game.Memory.Byte(Buttons) & 0x40) != 0 && Game.Memory.Byte(Mode) == 1;
    private static int Way => Game.Memory.Byte(Facing) >> 1;
    private bool Ours => _marks != null && FourWays && Way < 2 && Alone;

    // "Keep The Shovel" graebt selbst nach oben und unten und hat eigene Funde: laeuft sie mit, macht sie beides, und von uns bleiben nur die drei Schaetze
    private bool Alone => !(_other ??= Game.Mods.IsRunning("KeepTheShovel", null));
    private bool? _other;

    /// <summary>Gleich graebt er: schon das erste Bild soll die neue Haltung haben.</summary>
    public void Begin() { if (Ours && Game.World.IsPlaying) Pose(true); }

    // das Spiel haelt beim Graben nach oben und unten die Schaufel nach rechts: in dieser Haltung traegt er nichts, und unser Bild hat sie schon in der Hand
    private void Pose(bool on)
    {
        if (on == _posed) return;
        _posed = on;
        Game.Link.Pose = on ? BodyPose.HoldingUpBothHands : null;
        if (on) { _before = Game.Link.BodyPicture; Game.Link.BodyPicture = _shown = l => _before?.Invoke(l) ?? Body(); }
        else if (Game.Link.BodyPicture == _shown) Game.Link.BodyPicture = _before;
    }
    private Func<LinkShown, ActorPicture> _before, _shown;

    // vor dem Bild, in dem das Spiel graben wuerde
    private void Before()
    {
        if (!Digs) { _last = 0; return; }
        var m = Game.Memory;
        int step = m.Byte(Step);
        if (Quick && step != _last && step is 1 or 2) m.SetByte(Timer, (byte)s_times[step]);
        _last = step;
        if (step != 0 || m.Byte(Timer) != 0 || !Ours && !Beyond()) return;
        // den Schritt selbst tun: dann graebt das Spiel nicht auch noch rechts neben Link
        _last = 1;
        m.SetByte(Step, 1);
        m.SetByte(Tool, 1);
        m.SetByte(Timer, (byte)(1 + (Quick ? s_times[1] : 18)));
        _due = true;
    }

    // nach links und rechts graebt das Spiel selbst, ausser nebenan und am Rand eines Baums
    private bool Beyond()
    {
        if (_marks == null || !FourWays || !Alone || Way < 2 || Game.World.IsIndoors) return false;
        var (dx, dy) = s_spots[Way];
        return _fields.Beyond(Game.Link.X + dx, Game.Link.Y + dy);
    }

    /// <summary>Jedes Bild, nachdem das Spiel gerechnet hat.</summary>
    public void Frame()
    {
        if (!Digs) { Pose(false); _due = false; }
        else if (Ours) Pose(true);
        if (_due) { _due = false; Dig(); }
        Draw();
        _fields.Draw();
    }

    private static readonly bool s_tells = Game.Launch.Has("GBA_ZEIGE");       // Testschalter

    private void Dig()
    {
        var m = Game.Memory;
        int x = Game.Link.X, y = Game.Link.Y, way = Way;
        var (dx, dy) = s_spots[way];
        var spot = new Box(x + dx, y + dy, 1, 1);
        var shovel = Game.Tools.Shovel;
        bool dug = !Game.World.IsIndoors && _fields.Inside(x + dx, y + dy, () =>
        {
            if (!shovel.Finds(spot, null).Any(h => h.Work == ToolWork.Dig)) return false;
            _own = true;
            try { shovel.Use(spot, null, Game.Link); } finally { _own = false; }
            return true;
        });
        if (s_tells) _ctx.Log($"GRAB {way} bei {x + dx:X},{y + dy:X}: Bildschirm {DigFields.Screen(x + dx, y + dy):X2}, Link in {(Game.World.Area is { } here ? (int)here : -1):X2}: {(dug ? "Loch" : "hart")}");
        if (!dug)
        {
            // Stein
            if (way < 2) (_stars, _starsAt, _starX, _starY, _speed) = (0, (x, y), 0, 0, 0);
            m.sound_effect_1 = 5;
            return;
        }
        for (int k = 0; k < 10; k++)
        {
            if (m.Byte(Kinds + k) != Dirt) continue;
            if (way < 2) m.SetByte(Kinds + k, 0);                                                      // die Wolke des Spiels kennt nur rechts
            else for (int i = 0; i < 2; i++) { m.SetByte(Across + 0x14 * i + k, (byte)(x >> 8 * i)); m.SetByte(Down + 0x14 * i + k, (byte)(y >> 8 * i)); }      // sie geht von Links Platz aus
        }
        if (way < 2) (_dirt, _dirtAt) = (0, (x, y));
        Found(x + dx, y + dy, way);
    }

    // das Spiel selbst hat gegraben, nach links oder rechts (andere Werkzeuge und Mods melden eine andere Stelle)
    private void Dug(DigArgs e)
    {
        if (_own || !Digs || Game.Memory.Byte(Tool) != 1 || Game.Memory.Byte(Contest) != 0) return;
        if (!Alone) { if (Finds) Buried(e.X + (Way < 2 ? 11 : Way == 2 ? -10 : 12), e.Y + (Way < 2 ? 2 : 0), Way); return; }   // nach oben und unten stellt sie Link fuer diesen Augenblick 19 links und 22 ueber ihre Stelle
        if (e.X != Game.Link.X + 8 || e.Y != Game.Link.Y + 20) return;
        int way = Way < 2 ? 3 : Way;
        Found(Game.Link.X + s_spots[way].X, Game.Link.Y + s_spots[way].Y, way);
    }

    private void Found(int x, int y, int way)
    {
        var m = Game.Memory;
        if (m.Byte(Contest) != 0) { Prize(x, y, way); return; }
        if (!Finds || Buried(x, y, way)) return;
        int luck = Game.Random.Next(32);
        if (luck < s_finds.Length) Out(s_finds[luck], x, y, way);
    }

    /// <summary>Hier liegt einer der drei Schaetze, und Link hat ihn noch nicht.</summary>
    private bool Buried(int x, int y, int way)
    {
        int area = DigFields.Screen(x, y), across = (x & 0x1FF) >> 4, down = (y & 0x1FF) >> 4;
        foreach (var t in s_treasures)
        {
            string key = $"Treasure{t.Area:X2}";
            if (t.Area != area || t.X != across || t.Y != down || _ctx.FileData.Get(key, 0) != 0) continue;
            _ctx.FileData.Set(key, 1);
            Game.Memory.sound_effect_2 = 0x1B;
            // ROM D1724: zehn auf einmal, jeder in seine Richtung
            for (int i = 0; i < 10; i++)
                Out(t.Kind, x, y, Game.Random.Next(32) - 15 + (way == 2 ? -8 : way == 3 ? 8 : 0), Game.Random.Next(32) - 15 + (way == 0 ? -8 : way == 1 ? 8 : 0), 0x18 + Game.Random.Next(8), 0x20);
            _ctx.Log($"Vergrabener Schatz in {area:X2}");
            return true;
        }
        return false;
    }

    // ROM A31FC, im SNES-Spiel dasselbe: was der Mann mit dem Grabespiel versteckt hat. Links und rechts macht es das Spiel selbst
    private void Prize(int x, int y, int way)
    {
        var m = Game.Memory;
        int times = m.Byte(Hidden + 1) + 1 & 0xFF;
        m.SetByte(Hidden + 1, (byte)times);
        if (Game.Link.Y >= ContestEnd) return;
        int luck = Game.Random.Next(8);
        if (luck < 4) Out(s_prizes[luck], x, y, way);
        else if (luck == 4 && times >= 25 && m.Byte(Hidden) == 0 && Game.Random.Next(4) == 0)
        {
            m.SetByte(Hidden, HeartPiece);
            Out(HeartPiece, x, y, way);
        }
    }

    // ROM A30B0: er springt in Links Richtung aus der Erde
    private void Out(byte kind, int x, int y, int way) => Out(kind, x, y, way == 2 ? -22 : way == 3 ? 22 : 0, way == 0 ? -22 : way == 1 ? 22 : 0, kind == 0xD8 ? 0x0C : 0x18, 0x30);          // ROM A3124: ein Herz springt nur halb so hoch

    private void Out(byte kind, int x, int y, int across, int down, int up, int wait)
    {
        var m = Game.Memory;
        // erst, wenn das Spiel die Figur eingerichtet hat: sonst loescht es die Wartezeit wieder, und Link hat den Fund schon in der Tasche, ehe man ihn sieht
        if (Game.Sprites[(SpriteId)kind].Spawn(x & ~15, y & ~15, s =>
            {
                (s.VelocityX, s.VelocityY, s.VelocityZ) = (across, down, up);
                Game.Memory.sprite_stunned[s.Slot] = 0xFF;
                Game.Memory.sprite_delay_aux4[s.Slot] = (byte)wait;
            }) == null) return;
        m.sound_effect_2 = 0x30;
        if (Game.Launch.Has("GBA_ZEIGE")) _ctx.Log($"FUND {kind:X2} bei {x & ~15:X},{y & ~15:X}");
    }

    // ---------------------------------------------------------------- die Bilder

    private ActorPicture Body()
    {
        int step = Math.Min((int)Game.Memory.Byte(Step), 2);
        return new ActorPicture(Picture().Crop((Way * 3 + step) * GbaRom.DigSide, 0, GbaRom.DigSide, GbaRom.DigSide, false), -GbaRom.DigLeft, 4 - GbaRom.DigTop);          // 4: die ROM zaehlt ab Links Platz, Triforge ab der Oberkante seines Bilds
    }

    // in den Farben, die gerade gelten: Links Rock und die Schaufel
    private ModImage Picture()
    {
        var all = Game.Memory.main_palette_buffer;
        var colors = Enumerable.Range(0, 32).Select(i => (int)all[128 + (i < 16 ? 16 * 7 : 0) + i]).ToArray();
        int look = colors.Aggregate(0, HashCode.Combine);
        if (_picture != null && look == _look) return _picture;
        _look = look;
        static uint Up(int n) => (uint)((n & 31) << 3 | (n & 31) >> 2);
        var picture = new uint[_marks.Length];
        for (int i = 0; i < picture.Length; i++) if (_marks[i] != 0) { int v = colors[_marks[i]]; picture[i] = 0xFF000000 | Up(v >> 10) << 16 | Up(v >> 5) << 8 | Up(v); }
        return _picture = new ModImage(6 * GbaRom.DigSide, GbaRom.DigSide, picture, GbaRom.DigSide, GbaRom.DigSide);
    }

    private void Draw()
    {
        var g = Game.Graphics;
        if (_dirt >= 0)
        {
            // ROM 11D2BC: erst 12, dann 6 Bilder
            int part = _dirt < 12 ? 0 : 1;
            var (dx, dy) = s_dirt[2 * (_dirtWay = _dirt == 0 ? Way : _dirtWay) + part];
            for (int i = 0; i < 2; i++) g.DrawWorldStanding(g.SpriteChars((part == 0 ? 0x40 : 0x50) + i, 8, 2, false), 0, _dirtAt.X + dx + 8 * i, _dirtAt.Y + dy, _dirtAt.Y + 40, 2);
            if (++_dirt == 18) _dirt = -1;
        }
        if (_stars >= 0)
        {
            // ROM 11CF40: zwei Sterne stehen kurz und fliegen dann auseinander, immer schneller
            if (_stars > 2)
            {
                _speed += 4;
                if (_speed > 24) { _stars = -1; return; }
                _starX -= _speed;
                _starY -= _speed;
            }
            var (sx, sy, middle) = s_stars[_stars == 0 ? _starWay = Math.Min(Way, 1) : _starWay];
            int left = _starsAt.X + sx + (_starX >> 4), top = _starsAt.Y + sy + (_starY >> 4), right = 2 * (_starsAt.X + middle) - left - 8;
            g.DrawWorldStanding(g.SpriteChars(_stars > 2 ? 0x91 : 0x90, 8, 2, false), 0, left, top, top + 40, 2);
            g.DrawWorldStanding(g.SpriteChars(_stars > 2 ? 0x91 : 0x90, 8, 2, true), 0, right, top, top + 40, 2);
            _stars++;
        }
    }
    private int _dirtWay, _starWay;
}
