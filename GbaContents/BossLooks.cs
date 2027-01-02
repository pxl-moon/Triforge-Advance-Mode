using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Wie die Bosse im Palast aussehen. Die ROM nimmt dieselben Bilder wie das SNES-Spiel, gibt ihnen dort aber andere Farbreihen
/// (Mothula keine, Blind 101024: 4, Arrghus 10CE2C: 1, Helmasaur-Koenig FC7F0: 3), zeichnet Arrghus' Puschel als Quallen (178148),
/// holt seine Blasentiere aus dem vierten Blatt (17E214) und dem Koenig am Ende ein Auge auf die Stirn (17C1A8).
/// </summary>
internal sealed class BossLooks
{
    private readonly GbaContentsMod _mod;
    private readonly BossRules _rules;
    private readonly Jelly _jelly;
    private readonly Plain _plain = new();
    private readonly Diver _diver = new();

    public BossLooks(GbaContentsMod mod, BossRules rules) { (_mod, _rules) = (mod, rules); s_tell = mod.Tell; _jelly = new(rules); Game.Events.Sprites.Damaging.Subscribe(Struck); }

    // ---------------------------------------------------------------- die Figurenblaetter der vier Bosse, ganz aus der GBA-ROM

    private static readonly int[] s_sheets = { 0x1E, 0x1F, 0x22, 0x2C, 0x38, 0x39, 0x3A, 0x3B, 0x3E, 0x51, 0x52 };
    private readonly Dictionary<int, byte[]> _figures = new(), _before = new();

    public void Set(GbaPack rom)
    {
        _figures.Clear();
        (_light, _dark) = rom.FigureColors();
        s_hit = rom.HitColors();
        foreach (int sheet in s_sheets) _figures[sheet] = rom.FigureSheet(sheet);
    }

    /// <summary>Im Palast gelten die Blaetter der ROM (das Spiel laedt sie mit dem naechsten Raum), draussen wieder die vorigen.</summary>
    private void Sheets(bool on)
    {
        if (on == _before.Count > 0) return;
        foreach (var (number, raw) in _figures)
        {
            var sheet = Game.Graphics.SpriteSheets[(SpriteSheetId)number];
            Unseen.Peek(() =>
            {
                if (on) { _before[number] = sheet.IsChanged ? sheet.Raw.ToArray() : null; if (raw.Length == sheet.Raw.Length) sheet.ReplaceRaw(raw); }
                else if (_before[number] is { } old) sheet.ReplaceRaw(old);
                else sheet.Reset();
            });
        }
        if (!on) _before.Clear();
    }

    // im Palast und im uebrigen Spiel je ein eigener Schalter
    private bool Grays => _mod.Here != null ? _mod.HitGray : _mod.Colors.Hits;
    private static bool s_palace;

    // Auf Wunsch bleiben Bosse und ihre Begleiter im Palast beim bunten Blitzen des SNES-Spiels: dann springen ihre Teile wie dort durch die Farbreihen, und nichts wird grau
    private static bool s_colorful;
    private static bool Colorful(Sprite s) => s_colorful && s_palace && (IsBoss(s) || (int)s.GameType is 0x8D or 0x9A);

    public void Always()
    {
        if (_mod.BossLooksOn && _mod.Here != null) Darken();
        Heat();
        Sheets(_mod.BossLooksOn && (_mod.Here != null || Game.Launch.Has("GBA_TEST")));      // der Selbsttest springt ohne Vorraum hinein
        s_palace = _mod.Here != null;
        s_colorful = !_mod.BossGray;
        Hits(Grays);
        LastEye();
        Above();                                                    // auch in der Pause: gezeichnet wird dort weiter
    }

    // Der Palast gehoert zur Schattenwelt. Das Spiel waehlt die Farbreihen nach der letzten Oberweltkarte: wer per Menue hineinspringt, braechte die der Lichtwelt mit
    private ushort[] _light = new ushort[60], _dark = new ushort[60];
    private void Darken()
    {
        bool changed = false;
        for (int i = 0; i < 60; i++)
        {
            if (_light[i] == _dark[i]) continue;
            int at = 128 + 16 * (1 + i / 15) + 1 + i % 15;
            if (Game.Memory.aux_palette_buffer[at] == _light[i]) Game.Memory.aux_palette_buffer[at] = _dark[i];
            if (Game.Memory.main_palette_buffer[at] == _light[i]) { Game.Memory.main_palette_buffer[at] = _dark[i]; changed = true; }
        }
        if (changed) Game.Memory.flag_update_cgram_in_nmi++;
    }

    // ---------------------------------------------------------------- Farben und Bilder

    private static void Color(Sprite s, int row) { int now = s.OamFlags, next = now & 0xF1 | row << 1; if (now != next) s.OamFlags = next; }
    private static void Wear(Sprite s, ILook look, bool on) { if (on) s.Look = look; else if (s.Look == look) s.Look = null; }

    // Die ROM zeichnet die Figuren im Palast vor Link, auch Mothulas Ringe (Aufnahme 1:26:29). Eigene Bilder legt Triforge hinter ihn: darum zeichnet
    // in seiner Naehe das Spiel selbst, solange nichts umzufaerben ist, und was die Mod dort noch zeichnet, liegt davor
    private static readonly Dictionary<Sprite, int> s_hot = new();
    private static bool Ours(Sprite s) => s_hot.ContainsKey(s) || s.State == SpriteState.Dying || Trio(s) || !Near(s);
    // Mothula zeichnet das Spiel immer an denselben Platz seiner Liste, drei wuerden sich ueberschreiben; Ringe und Bienen gehoeren in ihre Reihenfolge
    private static bool Trio(Sprite s) => (int)s.GameType is 0x88 or 0x89 or 0x79;
    // vorn liegt wie in der Zeichenliste der ROM, wer den hoeheren Platz hat; die Explosionen (Blast) liegen noch davor
    private static double Foot(Sprite s, int screenY) => 250 + s.Slot - screenY;
    private static bool Near(Sprite s)
    {
        if (Trio(s) || IsListed(s)) return true;
        int far = 64, dy = Game.Link.Y - s.Y;
        return Math.Abs(Game.Link.X - s.X) < far && dy > -far - s.Z && dy < far;
    }

    // das letzte Bild eines Treffers ist noch verfaerbt, obwohl der Zaehler schon steht
    private static void Heat()
    {
        foreach (var (s, left) in s_hot.ToArray()) if (!s.Exists || left <= 1) s_hot.Remove(s); else s_hot[s] = left - 1;
        foreach (var s in Game.Actors.OfType<Sprite>().Where(s => s.Exists && s.HitFlash > 0)) s_hot[s] = 3;
    }

    // Bomben und Pfeile treffen, bevor die Figur in diesem Bild gezeichnet wird: dann muss das Grau schon jetzt bereitstehen
    private void Struck(DamageArgs e)
    {
        if (e.Cancel || _mod.Here == null && !_mod.Colors.Hits || e.BySword || e.ByHammer || e.Sprite is not { Look: null, ModType: null } s) return;
        s_hot[s] = 3;
        if (IsBoss(s) && _mod.Here != null) Wear(s, _plain, _mod.BossLooksOn); else Wear(s, _struck, Grays && (int)s.GameType < 0xD8);
    }

    public void Frame()
    {
        bool on = _mod.BossLooksOn;
        if (Game.Launch.Has("GBA_FARBEN") && Game.Memory.frame_counter == 0)
            for (int row = 0; row < 8; row++) _mod.Tell($"FARBREIHE {row}: " + string.Join(" ", Enumerable.Range(1, 15).Select(i => (int)Game.Memory.main_palette_buffer[128 + 16 * row + i]).Select(c => $"{c & 31},{c >> 5 & 31},{c >> 10 & 31}")));
        foreach (var s in Game.Actors.OfType<Sprite>().Where(s => s.Exists).ToArray())
            switch ((int)s.GameType)
            {
                case 0x13: if (on) Color(s, 4); break;                              // die kleinen Helmasaurier
                case 0x88: Wear(s, _plain, on && Ours(s)); break;
                case 0x8C: if (on) Color(s, 1); Wear(s, _plain, on && Ours(s)); break;
                case 0x92 when s.VarC >= 0x80: if (on) Color(s, 5); Wear(s, _plain, on && Ours(s)); break;                              // Splitter der Maske
                case 0x92: if (on) Color(s, 3); Wear(s, _plain, on); break;
                case 0xCE: if (on && s.VarA is 0 or 2) Color(s, s.VarA == 0 ? 4 : 2); if (!on || s.Look == null || s.Look == _plain) Wear(s, _plain, on); break;
                case 0x8D: Wear(s, _jelly, on); break;
                case 0x9A: Wear(s, _diver, on); break;
            }
        Blast(on);
    }

    // ---------------------------------------------------------------- das Ende: grau, dann die eigenen Farben zwischen den Explosionen

    // C6E98 der ROM: solange ein Treffer nachwirkt, rueckt jedes Teil jedes zweite Bild 2 Punkte zur Seite; bis 20 Bilder vor Schluss (C2CB0) ist es grau.
    // Beim Explodieren zeichnet das Spiel ohne unsere Bilder und spraenge durch alle Farbreihen: dann liegt das letzte graue Bild davor, davor die Explosionen
    private const int LastGray = 0x14;
    private readonly Dictionary<Sprite, (int Left, int X)> _blasts = new();
    private readonly record struct Last(ModImage Image, ModImage Foam, ModImage Turned, int X, int Y);
    private static readonly Dictionary<Sprite, Last> s_last = new();

    private void Blast(bool on)
    {
        foreach (var gone in _blasts.Keys.Where(s => !on || !s.Exists || s.State != SpriteState.Exploding).ToArray()) _blasts.Remove(gone);
        foreach (var gone in s_last.Keys.Where(s => !s.Exists).ToArray()) s_last.Remove(gone);
        if (!on) return;
        // Triforge laesst eigene Bilder beim Sterben jedes zweite Mal aus; auf dem GBA bleibt der Boss stehen
        if ((Game.Memory.frame_counter & 2) != 0)
            foreach (var (s, last) in s_last.Where(l => l.Key.Exists && l.Key.State == SpriteState.Dying).ToArray())
            { Show(last, s.X + Shake(s), s.Y); Foam(last, s.X + Shake(s), s.Y); }
        if (s_colorful) return;                    // im SNES-Spiel zeichnet das Spiel ihn beim Explodieren selbst
        if (Game.Launch.Has("GBA_TEST")) foreach (var s in Game.Actors.OfType<Sprite>().Where(s => s.Exists && IsBoss(s) && s.State == SpriteState.Exploding && !_blasts.ContainsKey(s))) _mod.Tell($"EXPLODIERT {(int)s.GameType:X} Treffer {s.HitFlash} Zeit {s.Timer} graues Bild {s_last.ContainsKey(s)}");
        var burning = Game.Actors.OfType<Sprite>().Where(s => s.Exists && s.State == SpriteState.Exploding).ToArray();
        var foams = new List<(Last Last, int X, int Y)>();
        bool boss = false;
        foreach (var s in burning)
        {
            if (!IsBoss(s) || (int)s.GameType == 0x92 && s.VarC >= 0x80) continue;
            if (!_blasts.TryGetValue(s, out var b)) b = (s.HitFlash, s.X);
            boss = true;
            if (s_last.TryGetValue(s, out var last))
            {
                if (b.Left >= LastGray) Show(last, s.X, s.Y);
                // so lange zeichnet das Spiel ihn selbst: bis 112 immer, bis 64 jedes zweite Bild
                if (b.Left >= LastGray || s.Timer > 112 || s.Timer > 64 && (s.Timer & 1) != 0) foams.Add((last, s.X, s.Y));
            }
            s.HitFlash = 0;
            s.X = b.X + (b.Left & 1) * 2;
            _blasts[s] = (Math.Max(0, b.Left - 1), b.X);
        }
        // auch solange er noch steht und erst Teile von ihm explodieren (der Schwanz von Helmasaurus)
        if (burning.Length > 0) foreach (var s in Game.Actors.OfType<Sprite>().Where(s => s.Exists && IsBoss(s) && s.State == SpriteState.Dying))
        {
            boss = true;
            if (s_last.TryGetValue(s, out var last)) foams.Add((last, s.X + Shake(s), s.Y));
        }
        if (!boss) return;
        // auf dem GBA liegen die Explosionen immer vor dem Boss (Aufnahme 1:20:12), im SNES-Spiel mal davor, mal dahinter
        foreach (var s in burning.Where(s => !IsBoss(s) && s.Timer > 0).OrderByDescending(s => s.Slot))
        {
            // unten durchsichtig verlaengert: so liegen sie vor dem grauen Bild
            int step = (s.Timer >> 2 ^ 7) & 7;
            var tall = ModImage.Compose(48, 300, s_burst.Skip(step * 4).Take(4).Reverse().Select(p => (Game.Graphics.SpriteChars(p.Tile & 0x1FF, p.Size, 6, false), 0, 0, p.Size, p.Size, p.X + 16, p.Y + 16, (p.Tile & 0x4000) != 0, (p.Tile & 0x8000) != 0)).ToArray());
            Game.Graphics.DrawWorldInFront(tall, 0, s.X - 16, s.Y - 16);
        }
        foreach (var (last, x, y) in foams) Foam(last, x, y);
    }

    private static void Show(Last last, int x, int y) => Game.Graphics.DrawWorldInFront(last.Image, 0, x + last.X, y + last.Y);
    private static void Foam(Last last, int x, int y) { if (last.Foam != null) Game.Graphics.DrawWorldInFront((Game.Memory.frame_counter & 2) == 0 ? last.Foam : last.Turned, 0, x + last.X, y + last.Y); }

    // der Schaum um Arrghus (10D8EC): die ROM nimmt ihn vom Grau aus, er liegt auch vor den Explosionen
    private static bool IsFoam(Sprite s, GamePiece p) => (int)s.GameType == 0x8C && p.Tile == 0xC0;

    // die Bilder der Explosion, wie das Spiel sie zeichnet: acht Schritte zu vier Teilen
    private static readonly (int X, int Y, int Tile, int Size)[] s_burst = { (0, 0, 0x60, 16), (0, 0, 0x60, 16), (0, 0, 0x60, 16), (0, 0, 0x60, 16), (-5, -5, 0x62, 16), (5, -5, 0x4062, 16), (-5, 5, 0x8062, 16), (5, 5, 0xC062, 16), (-8, -8, 0x62, 16), (8, -8, 0x4062, 16), (-8, 8, 0x8062, 16), (8, 8, 0xC062, 16), (-8, -8, 0x64, 16), (8, -8, 0x4064, 16), (-8, 8, 0x8064, 16), (8, 8, 0xC064, 16), (-8, -8, 0x66, 16), (8, -8, 0x4066, 16), (-8, 8, 0x8066, 16), (8, 8, 0xC066, 16), (-8, -8, 0x68, 16), (8, -8, 0x68, 16), (-8, 8, 0x68, 16), (8, 8, 0x68, 16), (-8, -8, 0x6A, 16), (8, -8, 0x406A, 16), (-8, 8, 0x806A, 16), (8, 8, 0xC06A, 16), (-8, -8, 0x4E, 16), (8, -8, 0x404E, 16), (-8, 8, 0x804E, 16), (8, 8, 0xC04E, 16) };

    private static bool IsBoss(Sprite s) => (int)s.GameType is 0x88 or 0x8C or 0x92 or 0xCE;

    // ---------------------------------------------------------------- die uebrigen Gegner

    private readonly Plain _struck = new();
    private static readonly Dictionary<Sprite, Last> s_clouds = new();
    private static readonly Dictionary<Sprite, (int X, int Y)> s_at = new();       // wo sie am Anfang des Bildes steht: dort wird sie gezeichnet, danach rutscht sie weiter

    // Dieselbe Regel gilt auf dem GBA fuer jede Figur: alles, was sie zeichnet, ist nach einem Treffer grau, auch ihr Schatten und die ersten
    // Bilder der Todeswolke (Aufnahme 1:15:47); danach hat sie sofort wieder ihre eigenen Farben
    private static bool s_hitGray;
    private void Hits(bool on)
    {
        s_hitGray = on;
        foreach (var gone in s_clouds.Keys.Where(s => !s.Exists || s.State != SpriteState.Dying && s.HitFlash < LastGray).ToArray()) s_clouds.Remove(gone);
        foreach (var gone in s_at.Keys.Where(s => !s.Exists).ToArray()) s_at.Remove(gone);
        foreach (var s in Game.Actors.OfType<Sprite>().Where(s => s.Exists && s.ModType == null && (int)s.GameType < 0xD8).ToArray())
        {
            s_at[s] = (s.X, s.Y);
            bool dying = s.State == SpriteState.Dying, own = s.Look == _jelly || s.Look == _diver;       // Arrghus' Begleiter behalten ihr Bild bis zuletzt
            if (s.Look != null && s.Look != _struck && !own) continue;
            bool gate = _mod.Here != null && (int)s.GameType == 0x40, mine = (on || gate) && !own && (s_palace ? !IsBoss(s) : (int)s.GameType != 0x40);      // die Sperre bleibt auch unter der Wolke zu sehen
            if (!own) Wear(s, _struck, mine && ((int)s.State is 9 or 10 or 11 && (gate || (s_palace ? Ours(s) : s_hot.ContainsKey(s))) || dying && (gate || IsGray(s))));
            if (!mine && !own || !dying) continue;
            if (!IsGray(s) && !Colorful(s)) s.HitFlash = 0;
            // waehrend eine Figur vergeht, laesst Triforge ein Look nur in jedem zweiten Bilderpaar zeichnen: dazwischen steht das letzte Bild
            if ((own || gate || IsGray(s)) && (Game.Memory.frame_counter & 2) != 0 && s_clouds.TryGetValue(s, out var last))
            {
                if (gate) Game.Graphics.DrawWorldStanding(last.Image, 0, s.X + Shake(s) + last.X, s.Y + last.Y, s.Y + 8);      // Link und sein Schwert stehen davor
                else Show(last, s.X + Shake(s), s.Y);
            }
        }
    }

    // das graue Bild eines sterbenden Bosses, solange wir es noch zeichnen
    internal static void Keep(Sprite s, Func<GamePiece, GamePiece?> change)
    {
        if (s.HitFlash == 0 && s.State != SpriteState.Dying) return;
        var pieces = Pieces(s).Select(p => change == null ? p : change(p)).Where(p => p != null).Select(p => p.Value).Reverse().ToArray();
        if (pieces.Length == 0) { if (!IsBoss(s)) s_clouds.Remove(s); return; }
        // der Zaun der Sperre wechselt alle zwei Bilder: im gemerkten Bild steht er schon andersherum
        if ((int)s.GameType == 0x40) pieces = pieces.Select(p => (p.Tile & 0xFF) == 0xE6 ? p with { FlipY = !p.FlipY } : p).ToArray();
        int x0 = pieces.Min(p => p.X), y0 = pieces.Min(p => p.Y), w = pieces.Max(p => p.X + p.Size) - x0, h = pieces.Max(p => p.Y + p.Size) - y0;
        bool gray = !Colorful(s) && (IsGray(s) || IsBoss(s) && s.State != SpriteState.Dying);       // Mothulas Kopien sterben ungetroffen, in ihren eigenen Farben
        ModImage Put(int high, bool foam, bool turn = false) => pieces.All(p => IsFoam(s, p) != foam) ? null : ModImage.Compose(w, high, pieces.Where(p => IsFoam(s, p) == foam).Select(p =>
        {
            var part = Game.Graphics.SpriteChars(p.Tile, p.Size, p.Palette, false);
            return (gray && !foam ? part.Recolor(Gray(p.Palette)) : part, 0, 0, p.Size, p.Size, p.X - x0, p.Y - y0, p.FlipX ^ turn, p.FlipY);
        }).ToArray());
        var (x, y) = s_at.TryGetValue(s, out var at) ? at : (s.X, s.Y);
        // der Schaum ist nach unten durchsichtig verlaengert: so liegt er auch vor den Explosionen
        (IsBoss(s) ? s_last : s_clouds)[s] = new Last(Put(h, false), Put(420, true), Put(420, true, true), Game.Memory.BG2HOFS_copy2 + x0 - x, Game.Memory.BG2VOFS_copy2 + y0 - y);
    }

    // die Qualle zeichnet ihren Koerper selbst: im gemerkten Bild gehoert er hinter die Todeswolke
    private static void Under(Sprite s, (ModImage Image, int X, int Y)[] body)
    {
        if (s.HitFlash == 0 && s.State != SpriteState.Dying) return;
        var (x, y) = s_at.TryGetValue(s, out var at) ? at : (s.X, s.Y);
        var all = body.Select(b => (b.Image, X: b.X - x, Y: b.Y - y)).ToList();
        if (s_clouds.TryGetValue(s, out var last)) all.Add((last.Image, last.X, last.Y));
        int x0 = all.Min(a => a.X), y0 = all.Min(a => a.Y);
        s_clouds[s] = new Last(ModImage.Compose(all.Max(a => a.X + a.Image.Width) - x0, all.Max(a => a.Y + a.Image.Height) - y0, all.Select(a => (a.Image, 0, 0, a.Image.Width, a.Image.Height, a.X - x0, a.Y - y0, false, false)).ToArray()), null, null, x0, y0);
    }

    // nach dem Grau springt das Spiel weiter durch die Farbreihen: die Teile behalten die, die sie ohne Treffer haben
    private static readonly Dictionary<(int Type, int Row, int Tile), int> s_rows = new();
    // So weit verschiebt das Spiel die Farbreihe gerade: Trefferzaehler + 1, die letzten drei Bits. Es merkt sich das im Rang der Figur;
    // Arrghus setzt den beim Schwimmen aber selbst neu, dann hilft nur der Zaehler (und fuer das letzte Bild der davor)
    private static readonly Dictionary<Sprite, (int At, int Now, int Before)> s_flash = new();
    private static int Moved(Sprite s)
    {
        int now = s.HitFlash, at = Game.Memory.frame_counter, told = Game.Memory.Get_sprite_obj_prio(s.Slot) >> 1 & 7;
        (int At, int Now, int Before) last = s_flash.TryGetValue(s, out var l) ? l.At == at ? l : (at, now, l.Now) : (at, now, 0);
        s_flash[s] = last;
        if (told != 0) return told;
        int moved = now > 0 ? now + 1 & 7 : last.Before == 1 ? 1 : 0;
        // Helmasaurus dreht seine Farben gar nicht: haben alle bekannten Teile ihre gewohnte Reihe, ist nichts verschoben
        if (moved != 0)
        {
            int type = (int)s.GameType, own = s.OamFlags >> 1 & 7, known = 0, same = 0;
            foreach (var p in Game.Graphics.GamePieces) if (s_rows.TryGetValue((type, own, p.Tile), out int row)) { known++; if (row == p.Palette) same++; }
            if (known > 0 && same == known) return 0;
        }
        if (s_pieces && moved != 0) s_tell?.Invoke($"FARBREIHE {(int)s.GameType:X}#{s.Slot} {s.State} F{now} verschoben {moved}, im Rang steht 0: " + string.Join(" ", Game.Graphics.GamePieces.Take(6).Select(p => $"{p.Tile:X}/{p.Palette}")));
        return moved;
    }

    private static Func<GamePiece, GamePiece?> Steady(Sprite s, Func<GamePiece, GamePiece?> inner)
    {
        // so weit verschiebt das Spiel die Farbreihe gerade; im letzten Bild noch einmal, obwohl der Zaehler schon 0 ist
        int type = (int)s.GameType, own = s.OamFlags >> 1 & 7, moved = Moved(s);
        if (moved == 0) { foreach (var p in Game.Graphics.GamePieces) s_rows[(type, own, p.Tile)] = p.Palette; return inner; }
        return p => { var q = p with { Palette = s.State == SpriteState.Dying && p.Size == 8 ? p.Palette : s_rows.TryGetValue((type, own, p.Tile), out int row) ? row : p.Palette == (own ^ moved) ? own : p.Palette }; return inner == null ? q : inner(q); };
    }

    private static readonly bool s_pieces = Game.Launch.Has("GBA_TEILE");
    private static Action<string> s_tell;
    private static int Shake(Sprite s) => Colorful(s) ? 0 : (s.HitFlash & 1) * 2;
    private static bool IsGray(Sprite s) => s.HitFlash >= LastGray && !Colorful(s);

    // ---------------------------------------------------------------- Aufblitzen

    // Getroffen wechselt eine Figur auf dem GBA in die Farbreihe 8 (43B548), statt durch die uebrigen zu springen: Farbe 5, die Umrisse, ist darin
    // dunkelgrau, jede andere hellgrau. In der Aufnahme sind beide heller, weil das GBA alle Farben aufhellt
    private static uint[] s_hit = new uint[16];
    internal static Func<uint, uint> Gray(params int[] rows)
    {
        var lines = rows.Distinct().Select(row => (int)Game.Memory.main_palette_buffer[128 + 16 * row + 5]).ToArray();
        return c => s_hit[lines.Any(l => Recolor.Red(c) >> 3 == (l & 31) && Recolor.Green(c) >> 3 == (l >> 5 & 31) && Recolor.Blue(c) >> 3 == (l >> 10 & 31)) ? 5 : 1];
    }

    /// <summary>Dasselbe fuer ein Bild der Farbreihe row, Farbe fuer Farbe.</summary>
    internal static Func<uint, uint> Struck(int row)
    {
        var own = Enumerable.Range(0, 16).Select(i => (int)Game.Memory.main_palette_buffer[128 + 16 * row + i]).ToArray();
        return c =>
        {
            int at = Array.IndexOf(own, (int)(Recolor.Red(c) >> 3 | Recolor.Green(c) >> 3 << 5 | Recolor.Blue(c) >> 3 << 10), 1);
            return s_hit[at > 0 ? at : 1];
        };
    }

    /// <summary>Das Bild, das das Spiel gezeichnet hat; blitzt die Figur auf, grau.</summary>
    internal static void Paint(Sprite s, bool gray, Func<GamePiece, GamePiece?> change)
    {
        if (s_pieces && (s.State == SpriteState.Dying || (int)s.GameType == 0x8C && s.HitFlash > 0)) s_tell?.Invoke($"TEILE {(int)s.GameType:X}#{s.Slot} {s.State} F{s.HitFlash} B{Game.Memory.frame_counter & 3} O{s.OamFlags:X} V{Game.Memory.Get_sprite_obj_prio(s.Slot):X}: " + string.Join(" ", Game.Graphics.GamePieces.Select(p => $"{p.Tile:X}/{p.Size}/{p.Palette}@{p.X},{p.Y}")));
        bool colorful = Colorful(s);
        if (gray) { if (!colorful) change = Steady(s, change); if (s_palace || !IsBoss(s)) Keep(s, change); }
        int shake = gray ? Shake(s) : 0;
        if (shake != 0) { var inner = change; change = p => (inner == null ? p : inner(p)) is { } q ? q with { X = q.X + shake } : null; }
        if (IsListed(s) && (!gray || colorful && s.State != SpriteState.Dying || s.HitFlash == 0 && s.State != SpriteState.Dying && !s_hot.ContainsKey(s)) && GiveBack(change)) { Eye(s); return; }
        // auch die uebrigen Gegner an ihren Platz, solange sie nicht grau sind: der kleine Helmasaurier kommt vor dem Maul des grossen heraus (Aufnahme 1:46:38)
        if (Simple(s) && !IsGray(s) && s.State != SpriteState.Dying && GiveBack(change)) return;
        if (s_palace && (int)s.GameType != 0x40 && Near(s)) { Front(s, change, gray && IsGray(s)); return; }
        if (gray && IsGray(s))
        {
            if (Simple(s) && s_boss && Picture(s, change, true) is { } own) s_grays.Add((own.Image, own.X, own.Y, First()));
            var pieces = Game.Graphics.GamePieces.ToArray();
            GamePiece? Changed(GamePiece p) => change == null ? p : change(p);
            new Recolor(Gray(pieces.Select(p => Changed(p) ?? p).Select(p => p.Palette).ToArray())) { Piece = p => IsFoam(s, p) ? null : Changed(p) }.Draw(s, 0);
            if (pieces.Any(p => IsFoam(s, p))) Game.Graphics.DrawGamePicture(p => IsFoam(s, p) ? Changed(p) : null);
        }
        else if (change == null) Game.Graphics.DrawGamePicture();
        else Game.Graphics.DrawGamePicture(change);
    }

    private static bool Simple(Sprite s) => !IsBoss(s) && !Trio(s) && (int)s.GameType is not (0x40 or 0x8D or 0x9A);

    // alle Teile als ein Bild
    private static (ModImage Image, int X, int Y, int Priority)? Picture(Sprite s, Func<GamePiece, GamePiece?> change, bool gray)
    {
        var pieces = Pieces(s).Select(p => change == null ? p : change(p)).Where(p => p != null).Select(p => p.Value).Reverse().ToArray();
        if (pieces.Length == 0) return null;
        int x0 = pieces.Min(p => p.X), y0 = pieces.Min(p => p.Y);
        var image = ModImage.Compose(pieces.Max(p => p.X + p.Size) - x0, pieces.Max(p => p.Y + p.Size) - y0, pieces.Select(p =>
        {
            var part = Game.Graphics.SpriteChars(p.Tile, p.Size, p.Palette, false);
            return (gray && !IsFoam(s, p) ? part.Recolor(Gray(p.Palette)) : part, 0, 0, p.Size, p.Size, p.X - x0, p.Y - y0, p.FlipX, p.FlipY);
        }).ToArray());
        return (image, x0, y0, pieces.Max(p => p.Priority));
    }

    // dasselbe vor Link
    private static void Front(Sprite s, Func<GamePiece, GamePiece?> change, bool gray)
    {
        if (Picture(s, change, gray) is not var (image, x0, y0, priority)) return;
        Game.Graphics.DrawWorld(image, 0, Game.Memory.BG2HOFS_copy2 + x0, Game.Memory.BG2VOFS_copy2 + y0, new PictureStyle { InFront = true, FootY = Foot(s, y0), Priority = priority });
        if (IsListed(s) || (int)s.GameType == 0x88) s_covered.Add((x0, y0, image.Width, image.Height, First()));
    }

    private sealed class Plain : ILook { public void Draw(Actor actor, int frame) { var s = (Sprite)actor; bool gate = (int)s.GameType == 0x40; Paint(s, !gate || s_hitGray, gate ? Swords.Slowly : (int)s.GameType == 0x88 ? OneShadow() : null); } }

    // FFD5E der ROM: im Palast hat Mothula einen einzigen kleinen Schatten, sonst wie im SNES-Spiel neun nebeneinander
    private static Func<GamePiece, GamePiece?> OneShadow()
    {
        static bool Is(GamePiece p) => (p.Tile & 0x1FF) == 0x6C;
        var all = Game.Graphics.GamePieces.Where(Is).Select(p => p.X).Order().ToArray();
        return all.Length < 3 ? null : p => Is(p) && p.X != all[all.Length / 2] ? null : p;
    }

    // die Qualle: zwei Haelften, die zweite gespiegelt; unter Strom leuchtet jedes zweite Mal das runde Bild auf
    private sealed class Jelly(BossRules rules) : ILook
    {
        private const int Half = 0x122, Bright = 0x126;
        public void Draw(Actor actor, int frame)
        {
            var s = (Sprite)actor;
            if (Game.Graphics.GamePieces.Where(p => p.Size == 16).Cast<GamePiece?>().FirstOrDefault() is not { } body) return;
            if (rules.HasCurrent(s) && (Game.Memory.frame_counter >> 1 & 2) != 0) { Paint(s, true, p => p.Size == 16 ? p with { Tile = Bright, FlipX = false } : p); return; }
            Paint(s, true, p => p.Size == 16 ? null : p);
            int ch = Half + (s.Frame == 1 ? 1 : 0), x = s.X + Shake(s), y = s.Y - s.Z;
            // die Quallen haengen vor dem Boss, nicht hinter ihm (Aufnahme 1:30:55)
            int foot = Game.Actors.OfType<Sprite>().FirstOrDefault(b => b.Exists && (int)b.GameType == 0x8C) is { } boss ? Math.Max(y + 16, boss.Y + 40) : y + 16;
            var parts = new List<(ModImage, int, int)>();
            for (int half = 0; half < 2; half++)
                for (int low = 0; low < 2; low++)
                {
                    int row = s.HitFlash > 0 && !Colorful(s) ? s.OamFlags >> 1 & 7 : body.Palette;
                    var image = Game.Graphics.SpriteChars(ch + low * 16, 8, row, half == 1);
                    if (IsGray(s)) image = image.Recolor(Gray(row));
                    if (Near(s)) Game.Graphics.DrawWorld(image, 0, x + half * 8, y + low * 8, new PictureStyle { InFront = true, FootY = Foot(s, y + low * 8 - Game.Memory.BG2VOFS_copy2), Priority = body.Priority });
                    else Game.Graphics.DrawWorldStanding(image, 0, x + half * 8, y + low * 8, foot, body.Priority);
                    parts.Add((image, x + half * 8 - Shake(s), y + low * 8));
                }
            Under(s, parts.ToArray());
        }
    }

    private sealed class Diver : ILook
    {
        // Seine Bilder liegen in Blatt 22: im Sumpfpalast der dritte Platz, hier der vierte. Die ROM zaehlt dafuer 10 weiter (auf dem GBA
        // liegen die Plaetze 3 und 4 nebeneinander: 8A C8 88 C0 -> 9A D8 98 D0), das SNES 40
        public void Draw(Actor actor, int frame) =>
            Paint((Sprite)actor, true, p => (p.Tile & 0x1C0) == 0x180 ? p with { Tile = p.Tile + 0x40 } : p);
    }

    private static bool IsKing(Sprite s) => (int)s.GameType == 0x92 && s.VarC < 0x80;
    private static bool OpenEye(Sprite s) => s_palace && IsKing(s) && s.VarC >= 3 && (s.State == SpriteState.Dying || s.Health <= 0x0B);

    // 17C1A8 der ROM: das Auge bei 0, 8. Es haengt am Koerperteil bei -8, 32 und geht so mit ihm mit
    private const int Brow = 0x1A0, EyeTile = 0x1E6, EyeRow = 6;
    private static int s_brow = -1;      // die gewohnte Farbreihe dieses Koerperteils

    // die Teile, die das Spiel gezeichnet hat; am Ende vorn dazu das Auge
    private static IEnumerable<GamePiece> Pieces(Sprite s)
    {
        IEnumerable<GamePiece> all = Game.Graphics.GamePieces.ToArray();
        if (!OpenEye(s)) return all;
        var body = all.FirstOrDefault(p => (p.Tile & 0x1FF) == Brow && p.Size == 16);
        if (body.Size == 0) return all;
        if (s.IsAlive && s.HitFlash == 0 && !s_hot.ContainsKey(s)) s_brow = body.Palette;
        int row = Colorful(s) && s_brow >= 0 ? EyeRow ^ body.Palette ^ s_brow : EyeRow;      // blitzt der Koenig bunt, springt das Auge mit ihm durch die Farbreihen
        return all.Prepend(body with { Tile = EyeTile, Palette = row, X = body.X + 8, Y = body.Y - 24, FlipX = false, FlipY = false });
    }

    // Solange sie nicht aufblitzen, zeichnet das Spiel den Koenig und Blind an ihrem Platz in seiner Zeichenliste: Link liegt unter ihnen, Pfeile,
    // Feuerbaelle und Blinds fliegende Koepfe darueber (Aufnahme 1:46:31, 1:47:23, 1:19:31)
    private static bool IsListed(Sprite s) => IsKing(s) || (int)s.GameType == 0xCE;

    // die Zeichenliste des Spiels: 128 Teile zu 4 Byte (x, y, Kachel, Merkmale), dazu Groesse und Bildrand. F0 als Hoehe heisst: nicht da
    private const int List = 0x800, Sizes = 0xA20;
    private const byte Unused = 0xF0;

    // Traegt eine Figur ein eigenes Bild, nimmt Triforge ihren Teilen nur die Hoehe: am Rest sind ihre Plaetze wiederzufinden. Null, wenn einer fehlt
    private static int[] Places()
    {
        var m = Game.Memory;
        var all = Game.Graphics.GamePieces.ToArray();
        var places = new int[all.Length];
        int i = 0;
        for (int n = 0; n < all.Length; n++, i++)
        {
            var p = all[n];
            int flags = (p.FlipY ? 0x80 : 0) | (p.FlipX ? 0x40 : 0) | p.Priority << 4 | p.Palette << 1 | p.Tile >> 8 & 1;
            for (; i < 128; i++)
            {
                int at = List + i * 4;
                if (m.Byte(at + 1) == Unused && m.Byte(at) == (p.X & 0xFF) && m.Byte(at + 2) == (p.Tile & 0xFF) && m.Byte(at + 3) == flags) break;
            }
            if (i == 128) return null;
            places[n] = i;
        }
        return places;
    }

    // ab hier in der Zeichenliste liegt die Figur, die gerade gezeichnet wird; ohne Fund lieber nichts darueber zeichnen
    private static int First() => Places() is { Length: > 0 } places ? places[0] : 0;

    // die Teile wieder an ihren Platz, geaendert oder ganz weggelassen, wie es das eigene Bild will
    private static bool GiveBack(Func<GamePiece, GamePiece?> change)
    {
        if (Places() is not { } places) return false;
        var m = Game.Memory;
        var all = Game.Graphics.GamePieces.ToArray();
        for (int n = 0; n < all.Length; n++)
        {
            if ((change == null ? all[n] : change(all[n])) is not { } p) continue;
            int at = List + places[n] * 4;
            m.SetByte(at, (byte)p.X);
            m.SetByte(at + 1, (byte)p.Y);
            m.SetByte(at + 2, (byte)p.Tile);
            m.SetByte(at + 3, (byte)((p.FlipY ? 0x80 : 0) | (p.FlipX ? 0x40 : 0) | p.Priority << 4 | p.Palette << 1 | p.Tile >> 8 & 1));
        }
        return true;
    }

    // das Auge fehlt dem Spiel: es kommt als eigenes Bild davor
    private static void Eye(Sprite s)
    {
        if (!OpenEye(s) || !s.IsAlive) return;
        var eye = Pieces(s).First();
        if (eye.Tile != EyeTile) return;
        Game.Graphics.DrawWorld(Game.Graphics.SpriteChars(EyeTile, 16, eye.Palette, false), 0, Game.Memory.BG2HOFS_copy2 + eye.X, Game.Memory.BG2VOFS_copy2 + eye.Y, new PictureStyle { InFront = true, FootY = Foot(s, eye.Y), Priority = eye.Priority });
        // seine Teile stehen schon wieder in der Liste und sind nicht mehr zu suchen; der Koenig beginnt immer an Platz 39
        s_covered.Add((eye.X, eye.Y, 16, 16, KingAt));
    }

    // Beim Explodieren zeichnet das Spiel den Koenig ohne unser Bild, also ohne Auge: es kommt dann zu dem Koerperteil, an dem es haengt, und verschwindet mit ihm.
    // In der ROM ist es schon zu, sobald er stirbt (Aufnahme 1:48:10); bis zuletzt offen ist ein Wunsch des Nutzers
    private void LastEye()
    {
        if (!s_palace) return;
        var m = Game.Memory;
        foreach (var s in Game.Actors.OfType<Sprite>().Where(s => s.Exists && s.State == SpriteState.Exploding && IsKing(s) && s.VarC >= 3))
        {
            if (!Colorful(s) && (_blasts.TryGetValue(s, out var b) ? b.Left >= LastGray : s.HitFlash >= LastGray)) continue;       // solange steht noch das graue Bild davor
            for (int i = KingAt; i < 128; i++)
            {
                int at = List + i * 4, x = m.Byte(at), y = m.Byte(at + 1), flags = m.Byte(at + 3), more = m.Byte(Sizes + i), row = flags >> 1 & 7;
                if (y == Unused || (m.Byte(at + 2) | (flags & 1) << 8) != Brow || (more & 2) == 0) continue;
                x |= (more & 1) << 8;
                if (x >= 384) x -= 512;
                if (y > 0xF0) y -= 256;
                (x, y) = (x + 8, y - 24);
                var eye = Game.Graphics.SpriteChars(EyeTile, 16, Colorful(s) && s_brow >= 0 ? EyeRow ^ row ^ s_brow : EyeRow, false);
                Game.Graphics.DrawWorld(eye, 0, m.BG2HOFS_copy2 + x, m.BG2VOFS_copy2 + y, new PictureStyle { InFront = true, FootY = Foot(s, y), Priority = flags >> 4 & 3 });
                s_covered.Add((x, y, 16, 16, KingAt));       // die Explosionen liegen davor
                if (Game.Launch.Has("GBA_TEST")) _mod.Tell($"AUGE beim Explodieren bei {x},{y} Reihe {row} Zeit {s.Timer}");
                break;
            }
        }
    }

    // Unsere Bilder liegen vor allem, was das Spiel zeichnet. Was in seiner Zeichenliste weiter vorn steht als der Boss (Pfeile, Feuerbaelle, Funken,
    // Blinds Koepfe), gehoert aber davor: diese Teile kommen noch einmal darueber
    private const int KingAt = 39;
    private static readonly List<(int X, int Y, int W, int H, int First)> s_covered = new();
    private static readonly List<(ModImage Image, int X, int Y, int First)> s_grays = new();       // wer selbst gerade grau ist, steht nicht in der Liste
    private static bool s_boss;

    private static void Above()
    {
        s_boss = Game.Actors.OfType<Sprite>().Any(s => s.Exists && IsBoss(s));
        var m = Game.Memory;
        foreach (var g in s_grays.Where(g => s_covered.Any(c => g.First < c.First && g.X < c.X + c.W && g.X + g.Image.Width > c.X && g.Y < c.Y + c.H && g.Y + g.Image.Height > c.Y)))
            Game.Graphics.DrawWorld(g.Image, 0, m.BG2HOFS_copy2 + g.X, m.BG2VOFS_copy2 + g.Y, new PictureStyle { InFront = true, FootY = 271 - g.Y, Priority = 3 });
        s_grays.Clear();
        if (s_covered.Count == 0) return;
        var parts = new List<(int X, int Y, int Size, int Tile, int Flags)>();
        for (int i = s_covered.Max(c => c.First) - 1; i >= 0; i--)
        {
            int at = List + i * 4, x = m.Byte(at), y = m.Byte(at + 1), more = m.Byte(Sizes + i), size = (more & 2) != 0 ? 16 : 8, flags = m.Byte(at + 3);
            if (y == Unused) continue;
            x |= (more & 1) << 8;
            if (x >= 384) x -= 512;
            if (y > 0xF0) y -= 256;
            if (s_covered.Any(c => i < c.First && x < c.X + c.W && x + size > c.X && y < c.Y + c.H && y + size > c.Y)) parts.Add((x, y, size, m.Byte(at + 2) | (flags & 1) << 8, flags));
        }
        s_covered.Clear();
        if (parts.Count == 0) return;
        int x0 = parts.Min(p => p.X), y0 = parts.Min(p => p.Y);
        var image = ModImage.Compose(parts.Max(p => p.X + p.Size) - x0, parts.Max(p => p.Y + p.Size) - y0, parts.Select(p =>
            (Game.Graphics.SpriteChars(p.Tile, p.Size, p.Flags >> 1 & 7, false), 0, 0, p.Size, p.Size, p.X - x0, p.Y - y0, (p.Flags & 0x40) != 0, (p.Flags & 0x80) != 0)).ToArray());
        Game.Graphics.DrawWorld(image, 0, m.BG2HOFS_copy2 + x0, m.BG2VOFS_copy2 + y0, new PictureStyle { InFront = true, FootY = 270 - y0, Priority = parts.Max(p => p.Flags >> 4 & 3) });
    }
}
