using Triforge.Api;

namespace GbaContents;

/// <summary>Was Link gerade getan hat. Die Stellen, an denen es geschieht, melden es hier; <see cref="OwnFeats"/> hoert zu.</summary>
internal static class Deeds
{
    public static Action<string, int> Heard;
    public static void Tell(string what, int which = 0) => Heard?.Invoke(what, which);
}

/// <summary>
/// Die eigenen Erfolge der Mod, 27 Stueck (Ideen von pxl_moon und aus der Entwicklung, ERFOLGE.md). Es gibt sie weder auf dem GBA noch auf RetroAchievements.
/// Testhilfen schalten nichts frei, und wo es um die Gegner im Palast geht, muessen sie auch da sein. Die Symbole kommen aus der GBA-ROM.
/// </summary>
internal sealed class OwnFeats
{
    private sealed record Feat(string Id, string Title, string Text, int Icon, int Goal = 0, bool Hidden = false);

    private const int Items = 28, Enough = 20, Signs = 20, Rounds = 20, Fees = 5;
    private const string StolenKey = "EigenGestohlen", ShieldsKey = "EigenSchilde", WaresKey = "EigenWaren", BladesKey = "EigenKlingen", WrongKey = "EigenFalsch", SeenKey = "EigenDabei";

    private static readonly Feat[] s_feats =
    {
        new("own_thriller", "Thriller", "Jump over a tombstone in the graveyard.", 60),
        new("own_shields", "Shield Yourself", "Buy every kind of shield again after a Like Like has run off with yours.", 76, 3),
        new("own_winged", "Winged Goods", "Buy a bee, a fairy and a golden bee.", 45, 3),
        new("own_block", "Move a Block!", "Solve the block puzzle in the rebuilt Ice Palace.", 59),
        new("own_maple", "A Familiar Face", "Meet Maple in the witch's hut.", 13),
        new("own_tree", "Bark and Bite", "Talk to a tree in the Dark World and get a bomb as thanks.", 11),
        new("own_lamp", "Light 'Em Up", "Defeat an enemy with the flame of your lamp.", 26),
        new("own_pots", "Clay Pigeons", "Shatter a row of three pots with a single silver arrow.", 4),
        new("own_signs", "Signing Off", "Cut down 20 signs with your sword, in either world.", 70, Signs),
        new("own_bush", "Flat Plant", "Flatten a bush with the magic hammer.", 28),
        new("own_dive", "Deep Diver", "Dodge an enemy attack by diving.", 64),
        new("own_ticket", "First-Class Ticket", "Call the bird with your flute and fly to Turtle Rock.", 32),
        new("own_rock", "Rock Bottom", "Hit a sparkling rock or skull until it has no more rupees to give.", 201),
        new("own_hero", "True Hero", "Prove yourself to the doorkeeper of the Palace of the Four Sword.", 72),
        new("own_four", "Four of a Kind", "Collect all four swords in the Palace of the Four Sword.", 200, 4),
        new("own_riddles", "Know-It-All", "Solve all ten riddles without a single wrong answer.", 36),
        new("own_giveback", "Give That Back!", "Defeat a Like Like that has your shield before it flies away.", 75),
        new("own_sail", "Smooth Sailing", "Cross the flooded room of the Palace of the Four Sword unhurt.", 64),
        new("own_gap", "Mind the Gap", "Clear the room with the crumbling floor without falling.", 62),
        new("own_dizzy", "Dizzy Spell", "Keep a single Hurricane Spin going for 20 rounds.", 72),
        new("own_guard", "En Garde", "Cross blades with each of the four Links.", 200, 4),
        new("own_trades", "Jack of All Trades", "Use 20 different items at least once.", 9, Enough),
        new("own_paint", "Fresh Coat of Paint", "Bring color to all three little statues in Link's house.", 14),
        new("own_release", "Catch and Release", "Catch an answer to a riddle with your net, then let it go.", 34, 0, true),
        new("own_fees", "No Refunds", "Pay the doorkeeper of the palace five times.", 201, Fees),
        new("own_dash", "Speed Reading", "Cut through a sign at full dash.", 62),
        new("own_throw", "Throw Yourself Into It", "Throw the little statue of Link in his own house.", 60, 0, true),
    };

    private readonly GbaContentsMod _mod;
    private readonly ModContext _ctx;
    private readonly RetroSet _retro;
    private readonly Counters _counters;
    private readonly Func<int, ModImage> _picture;
    private readonly Dictionary<string, ModAchievement> _all = new();
    private bool _ready, _playing, _fell, _sails;
    private int _frame, _shield, _rupees, _paid, _health, _hits;
    private string _room;

    public OwnFeats(GbaContentsMod mod, ModContext ctx, RetroSet retro, Counters counters, Func<int, ModImage> picture)
    {
        (_mod, _ctx, _retro, _counters, _picture) = (mod, ctx, retro, counters, picture);
        Deeds.Heard = Hear;
        Game.Events.Game.StateLoaded.Subscribe(_ => _playing = false);
        Game.Events.Player.FallHurting.Subscribe(_ => _fell = true);
    }

    /// <summary>Der Schalter im Menue: neuer Inhalt, ab Werk an (<see cref="Presets"/>).</summary>
    public bool On { get => _ctx.Settings.Get("OwnFeats", true); set { _ctx.Settings.Set("OwnFeats", value); Register(); } }

    /// <summary>Die ROM ist gelesen: erst jetzt gibt es den Inhalt und die Symbole.</summary>
    public void Set() { _ready = true; Register(); }

    private void Register()
    {
        if (!_ready) return;
        foreach (var f in s_feats)
            if (On && !_all.ContainsKey(f.Id)) _all[f.Id] = _ctx.Achievements.Add(f.Id, Say.Of(f.Title), Say.Of(f.Text), f.Goal, f.Hidden, _picture(f.Icon), 0);
            else if (!On && _all.ContainsKey(f.Id) && _retro.Forget(f.Id)) _all.Remove(f.Id);
    }

    private static readonly bool s_tells = Game.Launch.Has("GBA_ERFOLGE");        // Testschalter
    private static readonly bool s_safe = Game.Launch.Has("GBA_HERZEN");          // Testhilfe: Link verliert keine Herzen, dann gilt "unhurt" nicht

    private static readonly string[] s_deeds = (Game.Launch.Get("GBA_TAT") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries);
    private int _told;

    private void Give(string id, bool fair = true)
    {
        if (!On || !_all.TryGetValue(id, out var a) || a.IsUnlocked) return;
        if (fair) a.Unlock();
        if (s_tells) _ctx.Log($"ERFOLG {a.Name}{(!fair ? " (Testhilfe, zaehlt nicht)" : a.IsUnlocked ? "" : " (zaehlt nicht)")}");
    }

    // mit Balken: der Stand geht nur vorwaerts
    private void Reach(string id, int count)
    {
        if (!On || !_all.TryGetValue(id, out var a) || a.IsUnlocked || a.Progress >= count) return;
        a.Progress = Math.Min(count, a.Goal);
        if (s_tells) _ctx.Log($"ERFOLG {a.Name}: {a.Progress} von {a.Goal}{(a.IsUnlocked ? ", geschafft" : "")}");
    }

    private void More(string id) { if (_all.TryGetValue(id, out var a)) Reach(id, (int)a.Progress + 1); }

    // mehrere verschiedene Dinge, in beliebiger Reihenfolge
    private void Collect(string id, string key, int bit)
    {
        int all = _ctx.FileData.Get(key, 0) | 1 << bit;
        _ctx.FileData.Set(key, all);
        Reach(id, System.Numerics.BitOperations.PopCount((uint)all));
    }

    private void Hear(string what, int which)
    {
        if (!_ready || !_retro.Ready || Abroad.Now) return;
        var data = _ctx.FileData;
        // gemerkt wird auch, solange die Erfolge aus sind: sonst fehlte spaeter ein Fehler
        switch (what)
        {
            case "stolen": data.Set(StolenKey, 1); return;
            case "riddle": data.Set(WrongKey, 0); return;                                            // das erste Raetsel beginnt
            case "wrong": data.Set(WrongKey, 1); return;
        }
        if (!_playing) return;
        switch (what)
        {
            case "tombstone": Give("own_thriller"); break;
            case "ware": Collect("own_winged", WaresKey, which); break;
            case "block": Give("own_block"); break;
            case "maple": Give("own_maple"); break;
            case "tree": Give("own_tree"); break;
            case "lamp": Give("own_lamp"); break;
            case "pots": if (which >= 3) Give("own_pots", !_retro.Helped); break;
            case "sign": More("own_signs"); if (which != 0) Give("own_dash"); break;
            case "bush": Give("own_bush"); break;
            case "dodge": Give("own_dive"); break;
            case "ticket": Give("own_ticket"); break;
            case "dry": Give("own_rock"); break;
            case "paid": More("own_fees"); break;
            case "hero": Give("own_hero", !_retro.Riddled); break;
            case "sword": if (!_retro.Helped) Reach("own_four", _mod.Swords.Count); break;
            case "riddles": if (data.Get(WrongKey, 0) == 0) Give("own_riddles", !_retro.Riddled); break;
            case "release": Give("own_release"); break;
            case "gotcha": Give("own_giveback"); break;
            case "cleared": if (!_fell) Give("own_gap", !_retro.Helped && !s_safe); break;
            case "round": if (which >= Rounds) Give("own_dizzy", !_retro.Riddled); break;
            case "clash": if (!_retro.Helped) Collect("own_guard", BladesKey, which); break;
            case "paint": Give("own_paint", !_retro.Riddled); break;
            case "throw": Give("own_throw", !_retro.Riddled); break;
        }
    }

    /// <summary>Jedes Bild.</summary>
    public void Frame()
    {
        var m = Game.Memory;
        if (m.main_module_index is <= 5 or 20) { _playing = false; return; }
        if (!_ready || !On || !_retro.Ready || Abroad.Now) { _playing = false; return; }         // in der Welt einer anderen Mod zaehlt nichts, danach wird neu verglichen
        if (!_playing) { _playing = true; Begin(m); }
        // Testschalter: --GBA_TAT=Name:Zahl,... meldet alle 20 Bilder die naechste Tat, ohne dass Link sie tut
        if (s_deeds.Length > 0 && ++_told % 20 == 0 && _told / 20 <= s_deeds.Length) { var deed = s_deeds[_told / 20 - 1].Split(':'); Hear(deed[0], deed.Length > 1 ? int.Parse(deed[1]) : 0); }
        Shields(m);
        Palace(m);
        if (++_frame % 64 == 0) Reach("own_trades", Enumerable.Range(0, Items).Count(i => _counters.Of(i) > 0));
    }

    // Gerade geladen. Was der Spielstand schon kennt, zaehlt beim ersten Mal nachtraeglich
    private void Begin(GameMemory m)
    {
        (_shield, _rupees, _paid, _room, _fell, _sails) = (m.link_shield_type, m.link_rupees_goal, 1000, _mod.Here?.Part.Name, true, false);
        // mitten in den Raetseln aus einer aelteren Fassung: ob schon etwas falsch war, weiss dann niemand
        if (_ctx.FileData.Get(WrongKey, -1) < 0) _ctx.FileData.Set(WrongKey, _mod.Lumberjack.Riddle > 0 && !_mod.Lumberjack.Done ? 1 : 0);
        if (_ctx.FileData.Get(SeenKey, 0) != 0 || _retro.Helped) return;
        _ctx.FileData.Set(SeenKey, 1);
        Reach("own_four", _mod.Swords.Count);
        if (_mod.Keeper.Paid && _mod.Keeper.Fair) Give("own_hero", !_retro.Riddled);
    }

    // Schilde, egal in welchem Laden: er ist besser als eben noch, und jemand hat dafuer gerade Rubine genommen
    private void Shields(GameMemory m)
    {
        int shield = m.link_shield_type, rupees = m.link_rupees_goal;
        _paid = _rupees - rupees >= 50 ? 0 : _paid + 1;
        if (shield > _shield) _rises = 120;
        else if (_rises > 0) _rises--;
        if (_rises > 0 && _paid < 120 && Game.World.IsIndoors && _mod.Here == null && shield is > 0 and <= 3)
        {
            _rises = 0;
            if (_ctx.FileData.Get(StolenKey, 0) != 0) Collect("own_shields", ShieldsKey, shield);
        }
        (_shield, _rupees) = (shield, rupees);
    }
    private int _rises;

    // Der Wasserraum (unten hinein, oben zu Arrghus hinaus) und der Raum mit dem einstuerzenden Boden
    private void Palace(GameMemory m)
    {
        const string Flooded = "DD", Beyond = "CDb", Hall = global::GbaContents.Palace.Hall;
        string room = _mod.Here?.Part.Name;
        if (room != _room)
        {
            if (room == Beyond && _room == Flooded && _sails) Give("own_sail", !_retro.Helped && !s_safe);
            (_sails, _fell) = (room == Flooded && _room == Hall, false);
            _room = room;
        }
        else if (m.link_health_current < _health || m.number_of_times_hurt_by_sprites > _hits) _sails = false;
        (_health, _hits) = (m.link_health_current, m.number_of_times_hurt_by_sprites);
    }
}
