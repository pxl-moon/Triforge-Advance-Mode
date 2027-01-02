using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Der Holzfaeller und seine zehn Raetsel, die es nur auf dem GBA gibt (Figur F7 im Raum 11F, Europa 1150E4 und 1152E0). Er gibt Link einen Korb, Link faengt
/// die Loesung mit dem Schmetterlingsnetz (C9200) und bringt sie ihm. Fuer die Raetsel 1, 4 und 7 stellt er eine Statue in Links Haus (<see cref="Statues"/>),
/// am Ende lernt Link die Wirbelattacke (<see cref="Hurricane"/>). Ablauf, Orte, Bedingungen und Texte kommen aus der ROM.
/// Eine Bedingung ist anders: im Original muss vorher ein Spiel in Four Swords geschafft sein, das gibt es hier nicht. An seine Stelle tritt auf Wunsch
/// des Nutzers das Master-Schwert: hat Link es gezogen, steht ihm die Welt offen.
/// </summary>
internal sealed class Lumberjack
{
    private const RoomId Hut = (RoomId)0x11F;
    private const int X = 88, Y = 320;                          // Raumliste 80,320 und die 8 Punkte seiner Vorbereitung
    internal const int Learned = 0x0B;
    internal const string Key = "Raetsel";
    private const int Offer = 425, Riddles = 434, Caught = 445, Empty = 1;
    private const int LetGo = 0x30;                             // so lange laesst sich, was Link freigelassen hat, nicht wieder fangen
    // Tabelle 173D22, zu jedem Raetsel die Figur: Huhn, Sandkrabbe, rote Rubine, Fisch, Oktoballon, Schleim, Eichhoernchen, falsches Master-Schwert, Apfel, Wackelpeter
    private static readonly byte[] s_answers = { 0x0B, 0x58, 0xDB, 0xD2, 0x10, 0x8F, 0x5A, 0xE8, 0xAC, 0x0D };

    private readonly ModContext _ctx;
    private readonly Dictionary<Sprite, int> _free = new();
    private readonly Dictionary<int, string> _texts = new();
    private PersonLook _look;
    private ModImage _basket;
    private byte[] _sword;
    private Person _person;
    private Sprite _caught;
    private Action<int> _answered;
    private int _step, _kind, _quiet;
    private bool _talks, _wrong, _german, _set;

    public Lumberjack(ModContext ctx)
    {
        _ctx = ctx;
        Game.Events.Text.Closed.Subscribe(e =>
        {
            _talks = _wrong = false;
            if (_answered == null || e.Answer < 0) return;
            var then = _answered;
            _answered = null;
            then(e.Answer);
        });
        // Der Text hat fuer "falsch" einen eigenen Ton (Europa 129FBC: 40), das Textfeld des SNES-Spiels nur den fuer "richtig"
        Game.Events.Sound.EffectPlaying.Subscribe(e =>
        {
            if (!_wrong || (int)e.Effect != Right || e.Cancel) return;
            e.Cancel = true;
            Game.Sound.PlayEffect(SoundEffect.Error);
            if (Test) _ctx.Log("HOLZFAELLER Ton fuer falsch");
        });
    }

    private const int Right = 0x22D;

    // ---------------------------------------------------------------- was in der Spieldatei steht (ROM 16B5, 16B4, 020023F0)

    /// <summary>0: noch nicht begonnen, 1 bis 10: das Raetsel, 0B: alle geloest.</summary>
    public int Riddle { get => _ctx.FileData.Get(Key, 0); set => _ctx.FileData.Set(Key, value); }
    /// <summary>0: kein Korb, 1: leer, ab 2: was darin ist, in der Reihenfolge der Raetsel.</summary>
    public int Basket { get => _ctx.FileData.Get("Korb", 0); set => _ctx.FileData.Set("Korb", value); }
    public bool Done => Riddle == Learned;

    public void Set(GbaPack rom)
    {
        string language = GbaContentsMod.Language;
        _german = language == "de";
        _look = new PersonLook(rom.Lumberjack(), 16, 26, 1);
        _basket = rom.Basket();
        _sword = rom.OwnSword();
        _texts.Clear();
        for (int n = 424; n < Caught + s_answers.Length; n++) if (rom.Exact(n, language) is { } text) _texts[n] = text;
    }

    // ---------------------------------------------------------------- er selbst

    public void Enter()
    {
        (_person, _caught, _answered) = (null, null, null);
        _talks = _wrong = false;
        _free.Clear();
        if (!_set && Game.Launch.Get("GBA_HOLZ") is { } start)             // Testschalter --GBA_HOLZ=Raetsel,Korb: so weit ist die Aufgabe, dazu Netz und Zauberpulver
        {
            (_set, Riddle, Basket) = (true, int.Parse(start.Split(',')[0]), int.Parse(start.Split(',')[1]));
            (Game.Memory.link_item_bug_net, Game.Memory.link_item_mushroom) = ((byte)(start.EndsWith("ohne") ? 0 : 1), 2);
            Game.Link.Rupees = 100;
            if (Game.Launch.Has("GBA_GANONTOT")) Game.Memory.death_var2 = 0;                // Testschalter: Ganon ist besiegt
        }
        if (Here) Appear();
    }

    /// <summary>Ein geladener Spielstand bringt seine eigenen Figuren mit: er wird neu hingestellt.</summary>
    public void Forget()
    {
        Enter();
    }

    // Ein geladener Augenblick bringt seine Personen mit, aber ohne das, was sie tun, wenn man sie anspricht. Das Spiel meldet den Raum danach als neu betreten
    internal static bool Clear(int x, int y)
    {
        var old = Game.Actors.OfType<Sprite>().Where(s => s.Exists && !s.IsInGameSlot && s.ModType?.Id is null or "GameNpc" && Math.Abs(s.X - x) < 4 && Math.Abs(s.Y - y) < 4).ToArray();
        foreach (var s in old) s.Remove();
        return old.Length > 0;
    }

    private bool Here => _look != null && Game.World.IsIndoors && Game.World.Room == Hut;
    private static (int X, int Y) Place() => ((Game.Link.X & ~511) + X, (Game.Link.Y & ~511) + Y);

    private void Appear()
    {
        var (x, y) = Place();
        Clear(x, y);
        _person = Game.Actors.Spawn(_look, x, y, Facing.Down);
        if (_person == null) { _ctx.LogWarning("Der Holzfaeller hat keinen Platz bekommen."); return; }
        _person.IsSolid = true;
        _person.LooksAtLink = false;
        _person.Stay();
        _person.Talked.Subscribe(Talk);
        _step = First();
        if (Test) _ctx.Log($"HOLZFAELLER da, Schritt {_step}, Raetsel {Riddle}, Korb {Basket}, Netz {Game.Memory.link_item_bug_net}");
    }

    /// <summary>Er hat Raetsel fuer Link: mit Schmetterlingsnetz und Master-Schwert (FF: es liegt gerade beim Schmied, zaehlt also).</summary>
    public static bool IsWelcome => Game.Memory.link_item_bug_net != 0 && Game.Memory.link_sword_type >= 2;

    // ROM 1150E4
    private int First() => Riddle switch
    {
        Learned => 11,
        _ when !IsWelcome => 0,
        0 => 1,
        _ when Basket <= Empty => 6,
        var r when Basket - 2 != r - 1 => 7,
        10 => 8,
        _ => 9,
    };

    // Die Schritte der ROM (Tabelle 17F138)
    private void Talk()
    {
        if (_talks) return;
        switch (_step)
        {
            case 0: Say(424); break;                                        // ohne Netz
            case 1: Ask(Offer, answer => { Say(answer == 0 ? 427 : 426); _step = answer == 0 ? 3 : 1; }); break;
            case 6: Say(Riddles + Riddle); break;
            case 7: Deeds.Tell("wrong"); Say(433); _wrong = true; Basket = Empty; _step = 6; break;
            case 8: Deeds.Tell("riddles"); Say(431); (Riddle, Basket, _step) = (Learned, Empty, 10); break;
            case 9: Say(Riddle is 1 or 4 or 7 ? 430 : 429); Riddle++; Basket = Empty; _step = 5; break;      // 430: die Statue steht jetzt in Links Haus
            case 11: Say(432); break;
        }
        if (Test) _ctx.Log($"HOLZFAELLER spricht, jetzt Schritt {_step}, Raetsel {Riddle}, Korb {Basket}");
    }

    public void Frame()
    {
        if (_look == null) return;
        if (_talks)
        {
            // ein Text, der nie aufging (Link ist gegangen), haelt ihn nicht fuer immer fest
            _quiet = Game.World.IsPlaying ? _quiet + 1 : 0;
            if (_quiet > 300) { _talks = _wrong = false; _answered = null; _caught = null; }
            return;
        }
        if (!Game.World.IsPlaying) return;
        Catch();
        if (!Here || _person == null) return;
        if (!_person.Exists) { Appear(); return; }
        switch (_step)
        {
            case 3: if (Game.Link.ReceivePicture(_basket, 0)) { (Riddle, Basket, _step) = (1, Empty, 4); Deeds.Tell("riddle"); } break;
            case 4: Say(428); _step = 5; break;
            case 5: Say(Riddles + Riddle); _step = 6; break;
            case 10: if (Game.Link.ReceivePicture(OwnSword(), 0)) { Say(434); _step = 11; } break;
        }
    }

    // Gegenstaende 53 bis 57: Link haelt sein eigenes Schwert hoch, in dessen Farben
    private ModImage OwnSword()
    {
        int left = Game.Memory.link_sword_type is > 1 and < 0xFF ? 16 : 0;
        return new ModImage(16, 16, Enumerable.Range(0, 256).Select(i => Own(13, _sword[(i >> 4) * 32 + left + (i & 15)])).ToArray(), 16, 16);
    }

    /// <summary>Eine Farbe aus den Farbreihen, wie sie das Spiel gerade geladen hat (Reihe 13: Figurenreihe 5 mit dem Schwert, 15: Link).</summary>
    internal static uint Own(int row, int color)
    {
        if (color == 0) return 0;
        int c = Game.Memory.aux_palette_buffer[row * 16 + color];
        static uint Up(int v) => (uint)((v & 31) << 3 | (v & 31) >> 2);
        return 0xFF000000 | Up(c >> 10) << 16 | Up(c >> 5) << 8 | Up(c);
    }

    // ---------------------------------------------------------------- das Netz

    // ROM C9200, aufgerufen von jeder der zehn Figuren: nur solange ein Raetsel offen ist, und wenn das Netz sie trifft (C5724, dasselbe wie im SNES-Spiel)
    private void Catch()
    {
        foreach (var (sprite, left) in _free.ToArray()) if (left > 1 && sprite.Exists) _free[sprite] = left - 1; else _free.Remove(sprite);
        var m = Game.Memory;
        if (Riddle is 0 or Learned || (m.link_position_mode & 16) == 0 || m.player_oam_y_offset == 0x80) return;
        var net = new Box(Game.Link.X + (sbyte)m.player_oam_x_offset, Game.Link.Y + (sbyte)m.player_oam_y_offset, 15, 15);
        foreach (var s in Game.Actors.OfType<Sprite>())
        {
            int kind = s.ModType != null ? -1 : Array.IndexOf(s_answers, (byte)s.GameType);
            if (kind >= 0 && Game.Launch.Has("GBA_HOLZ")) _ctx.Log($"NETZ {net.X & 511},{net.Y & 511} bei {(int)s.GameType:X2} {s.HitBox.X & 511},{s.HitBox.Y & 511},{s.HitBox.Width},{s.HitBox.Height} Z{s.Z} Zustand {s.State} Stock {s.Floor}/{Game.Link.Floor} trifft {s.HitBox.Overlaps(net)} darf {CanCatch(s)}");
            if (kind < 0 || s.State != SpriteState.Active || _free.ContainsKey(s) || s.Floor != Game.Link.Floor || !s.HitBox.Overlaps(net) || !CanCatch(s)) continue;
            (_caught, _kind) = (s, kind);
            Ask(Caught + kind, Keep);
            if (Test) _ctx.Log($"NETZ faengt {(int)s.GameType:X2} auf Platz {s.Slot}");
            return;
        }
    }

    // Was die ROM je Figur noch verlangt
    private static bool CanCatch(Sprite s) => (int)s.GameType switch
    {
        0x0B => s.HeadDirection == 0 && Game.Memory.is_in_dark_world == 0,          // das Huhn nicht als verwandelte Frau
        0x58 => s.RecoilTimer == 0,
        0x0D => s.RecoilTimer == 0 && s.HeadDirection != 0,                         // der Buzzblob erst, wenn das Zauberpulver ihn verwandelt hat
        0x8F => (s.OamFlags & 1) == 0,                                              // nur der Schleim, den das Zauberpulver aus einem Gegner macht
        0xAC => s.AiState != 0,                                                     // der Apfel, sobald er vom Baum gefallen ist
        _ => true,
    };

    private void Keep(int answer)
    {
        var s = _caught;
        _caught = null;
        if (s is not { Exists: true }) return;
        if (answer != 0) { _free[s] = LetGo; Deeds.Tell("release"); return; }
        Basket = _kind + 2;
        s.Remove();
        if (Test) _ctx.Log($"KORB hat jetzt {Basket}");
    }

    // ---------------------------------------------------------------- Texte

    private void Say(int number)
    {
        _talks = true;
        _quiet = 0;
        Game.Texts.Show(_texts.TryGetValue(number, out string text) ? text : Own(number).Text);
        if (Test) _ctx.Log($"HOLZFAELLER Text {number}");
    }

    private void Ask(int number, Action<int> answered)
    {
        if (_texts.ContainsKey(number)) { _answered = answered; Say(number); return; }
        var (text, answers) = Own(number);
        _talks = true;
        _quiet = 0;
        Game.Texts.Ask(text, answers, answer => { _talks = false; answered(answer); });
    }

    // Die Texte der japanischen ROM sind noch nicht lesbar: dafuer kurze eigene Saetze
    private (string Text, string[] Answers) Own(int number)
    {
        string Two(string german, string english) => _german ? german : english;
        string[] yes = { Two("Ja", "Yes"), Two("Nein", "No") }, put = { Two("In den Korb", "Into the basket"), Two("Freilassen", "Let it go") };
        return number switch
        {
            424 => (Two("Du bist noch nicht so weit. Komm wieder, wenn du ein Netz und das Master-Schwert hast.", "You are not ready yet. Come back with a net and the Master Sword."), null),
            Offer => (Two("Ich habe zehn Rätsel für dich. Willst du sie lösen?", "I have ten riddles for you. Will you try them?"), yes),
            426 => (Two("Schade.", "Too bad."), null),
            427 => (Two("Dann nimm diesen Korb. Bring mir darin die Lösung.", "Then take this basket and bring me the answer in it."), null),
            428 => (Two("Fang sie mit deinem Netz.", "Catch it with your net."), null),
            429 => (Two("Richtig! Nun das nächste Rätsel.", "Right! Now for the next riddle."), null),
            430 => (Two("Richtig! Dafür steht jetzt eine Statue in deinem Haus.", "Right! A statue is waiting for you at home."), null),
            431 => (Two("Richtig! Du hast alle Rätsel gelöst. Sammle lange Kraft und drücke B beim Drehen immer wieder.", "Right! That was the last one. Charge your sword for long and press B again and again while you spin."), null),
            432 => (Two("Sammle lange Kraft und drücke B beim Drehen immer wieder.", "Charge your sword for long and press B again and again while you spin."), null),
            433 => (Two("Falsch! Ich leere den Korb. Versuch es noch einmal.[Sound 45]", "Wrong! I will empty the basket. Try again.[Sound 45]"), null),
            434 => (Two("Du hast die Wirbelattacke gelernt! Sie braucht Magie.", "You learned the Hurricane Spin! It takes magic."), null),
            435 => (Two("Es weckt am Morgen das ganze Dorf.", "It wakes the whole village in the morning."), null),
            436 => (Two("Es läuft seitwärts und hat zwei Scheren.", "It walks sideways and has two claws."), null),
            437 => (Two("Rot und zwanzigmal so viel wert wie das Grüne.", "Red, and worth twenty of the green ones."), null),
            438 => (Two("An Land zappelt es, im Wasser ist es zu Hause.", "It wriggles on land and lives in the water."), null),
            439 => (Two("Der Ballon platzt, und viele Kleine springen heraus. Bring mir eins.", "The balloon bursts and many little ones jump out. Bring me one."), null),
            440 => (Two("Mit Zauberpulver wird mancher Gegner zu so etwas Glitschigem.", "Magic powder turns some foes into this slimy thing."), null),
            441 => (Two("Es knabbert Nüsse im Wald.", "It nibbles nuts in the woods."), null),
            442 => (Two("Es sieht aus wie eine Legende, ist aber nicht echt.", "It looks like a legend, but it is not real."), null),
            443 => (Two("Rot und rund fällt es vom Baum.", "Red and round, it falls from a tree."), null),
            444 => (Two("Bestäubt trägt der gelbe Wanderer ein neues Gesicht.", "Dusted, the yellow wanderer wears a new face."), null),
            _ => (Two("Ist das die Lösung?", "Is this the answer?"), put),
        };
    }

    private static readonly bool Test = Game.Launch.Has("GBA_TEST") || Game.Launch.Has("GBA_HOLZ");

    /// <summary>Testhilfe: die richtige Loesung liegt im Korb, ohne Suche.</summary>
    public void Solve() { if (Riddle is > 0 and < Learned) { Basket = Riddle + 1; if (_person is { Exists: true }) _step = First(); } }
    public void Restart() { (Riddle, Basket) = (0, 0); if (_person is { Exists: true }) _step = First(); }
}
