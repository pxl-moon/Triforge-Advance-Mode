using System.Collections;
using System.Reflection;
using Microsoft.Xna.Framework;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die Erfolge der GBA-Fassung auf RetroAchievements (Spiel 580) in Triforges eigener Liste: der normale Satz mit 62 und, mit eigenem Schalter, ein Teil des Bonus-Satzes.
/// Titel und Texte sind die von dort, in anderen Sprachen uebersetzt (Languages/*.po). Die Bedingungen sind nach den Texten nachgebaut, und mit einem RA-Konto hat das nichts zu tun. Die Symbole kommen aus der GBA-ROM.
/// Testhilfen schalten nichts frei.
/// </summary>
internal sealed class RetroSet
{
    private sealed record Feat(string Id, string Title, string Text, int Icon, Func<GameMemory, bool> Done);

    // Symbole: die Nummern der Tafel im Menue des GBA (GbaInventory), Crystal der Kristall, dahinter eigene (GbaContentsMod.Emblem)
    private const int Crystal = 190, Blades = 200, Rupee = 201, Heart = 202;
    private const int Eastern = 0, Desert = 1, Hera = 2, Darkness = 3, Swamp = 4, Skull = 5, Thieves = 6, Ice = 7, Mire = 8, Turtle = 9, Castle = 10, Tower = 11;
    // die Bits in F374 und F37A (kDungeonCrystalPendantBit)
    private static readonly int[] s_bits = { 4, 2, 1, 2, 16, 64, 32, 4, 1, 8 };

    private readonly GbaContentsMod _mod;
    private readonly ModContext _ctx;
    private readonly Func<int, ModImage> _picture;
    private readonly Feat[] _normal, _bonus;
    private readonly Dictionary<string, ModAchievement> _all = new();
    private readonly HashSet<string> _got = new();                     // was sich nur in dem Augenblick zeigt, in dem es geschieht
    private bool _ready, _playing;
    private int _frame;

    public RetroSet(GbaContentsMod mod, ModContext ctx, Func<int, ModImage> picture)
    {
        (_mod, _ctx, _picture) = (mod, ctx, picture);
        (_normal, _bonus) = (Normal(), Bonus());
        Game.Events.Game.StateLoaded.Subscribe(_ => _playing = false);
    }

    /// <summary>Der normale Satz. Ab Werk an.</summary>
    public bool On { get => _ctx.Settings.Get("RetroSet", true); set { _ctx.Settings.Set("RetroSet", value); Register(); } }

    /// <summary>Der Bonus-Satz. Ab Werk aus.</summary>
    public bool More { get => Game.Launch.Has("GBA_BONUS") || _ctx.Settings.Get("RetroBonus", false); set { _ctx.Settings.Set("RetroBonus", value); Register(); } }

    /// <summary>Die ROM ist gelesen: erst jetzt gibt es den Inhalt und die Symbole.</summary>
    public void Set() { _ready = true; Register(); }

    /// <summary>Broadcast Mode laesst den Satz in seiner Zukunft ruhen, dann ruhen auch die eigenen Erfolge.</summary>
    internal bool Ready => _ready;

    private void Register()
    {
        if (!_ready) return;
        Put(_normal, On);
        Put(_bonus, More);
    }

    private void Put(Feat[] feats, bool on)
    {
        foreach (var f in feats)
            if (on && !_all.ContainsKey(f.Id)) _all[f.Id] = _ctx.Achievements.Add(f.Id, Say.Of(f.Title), Say.Of(f.Text), 0, false, _picture(f.Icon), 0);
            else if (!on && _all.ContainsKey(f.Id) && Forget(f.Id)) _all.Remove(f.Id);
    }

    // Nicht Teil der Mod-Schnittstelle: Triforge kennt kein Abmelden. Was erreicht ist, bleibt in der Spieldatei und ist beim Wiedereinschalten sofort da.
    // Fehlt der Zugriff nach einem Update, verschwinden sie erst beim naechsten Start
    internal bool Forget(string id)
    {
        const BindingFlags any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var book = Type.GetType("Triforge.Engine.Achievements.AchievementBook, Triforge.Engine");
        if (book?.GetField("s_byId", any)?.GetValue(null) is not IDictionary known || book.GetField("s_all", any)?.GetValue(null) is not IList all) return false;
        string key = known.Keys.Cast<string>().FirstOrDefault(k => k.EndsWith("." + id, StringComparison.Ordinal) && !k.StartsWith("game.", StringComparison.Ordinal) && k.StartsWith(_ctx.Mod.Id, StringComparison.Ordinal));
        if (key == null) return false;
        all.Remove(known[key]);
        known.Remove(key);
        return true;
    }

    // ---------------------------------------------------------------- jedes Bild

    public void Frame()
    {
        var m = Game.Memory;
        bool playing = m.main_module_index is > 5 and not 20;
        if (!playing) { _playing = false; return; }
        if (!_ready || _all.Count == 0) return;
        if (!_playing) { _playing = true; Begin(m); }
        Watch(m);
        if (++_frame % 8 != 0) return;
        if (_frame is 160 or 320 && Game.Launch.Has("GBA_BONUSWECHSEL")) { More = !More; _ctx.Log($"ERFOLG Bonus-Satz {(More ? "an" : "aus")}, angemeldet {_all.Count}"); }      // Testschalter: den Bonus-Satz im Spiel ein- und wieder ausschalten
        if (_frame == 80 && Game.Launch.Has("GBA_BOGEN")) _mod.Sheet(Game.Launch.Get("GBA_BOGEN"));      // Testschalter: alle Symbole nebeneinander, 20 je Reihe
        foreach (var f in On ? _normal : Array.Empty<Feat>()) Look(f, m);
        foreach (var f in More ? _bonus : Array.Empty<Feat>()) Look(f, m);
    }

    private void Look(Feat f, GameMemory m)
    {
        if (!_all.TryGetValue(f.Id, out var a) || a.IsUnlocked || !f.Done(m)) return;
        a.Unlock();
        if (s_tells) _ctx.Log($"ERFOLG {f.Title}{(a.IsUnlocked ? "" : " (zaehlt nicht)")}");
    }
    private static readonly bool s_tells = Game.Launch.Has("GBA_ERFOLGE");        // Testschalter

    private static bool Own(string id) => Game.Achievements["game." + id]?.IsUnlocked == true;        // dasselbe Ziel in Triforges eigenem Satz
    private bool Got(string id) => _got.Contains(id);
    private static int Saved(GameMemory m, int at) => m.Byte(0xF300 + at);

    // ---------------------------------------------------------------- was man im Augenblick sehen muss

    private const string SwingKey = "ErfolgOhneHieb", RiddleKey = "ErfolgRaetselhilfe", HelpKey = "ErfolgPalasthilfe", FairKey = "ErfolgPalast", LightKey = "ErfolgWenigAusruestung";
    private const int Unknown = 0, Kept = 1, Broken = 2;
    private int _shield, _rupees, _paid, _won, _progress, _module, _throws, _pause, _thrown, _carried;
    private string _fight;
    private bool _hurt, _inPalace, _beaten;
    private int _health, _hits;

    /// <summary>Gerade geladen: was schon da ist, zaehlt nicht als eben geschafft.</summary>
    private void Begin(GameMemory m)
    {
        _got.Clear();
        (_shield, _rupees, _paid, _won, _progress, _module) = (Saved(m, 0x5A), m.link_rupees_goal, 1000, Won(m), m.sram_progress_indicator, m.main_module_index);
        (_throws, _pause, _thrown, _carried, _fight) = (0, 0, 0, 0, null);
        _inPalace = _mod.Here != null;
        _beaten = _mod.Bosses.IsBeaten("8A");
        var data = _ctx.FileData;
        if (data.Get(SwingKey, Unknown) == Unknown) data.Set(SwingKey, m.link_sword_type == 0 && m.sram_progress_indicator == 0 && m.link_health_capacity == 24 ? Kept : Broken);
        if (s_tells) _ctx.Log($"ERFOLG Spielbeginn: Hiebe {(data.Get(SwingKey, Unknown) == Kept ? "noch keine" : "schon oder unbekannt")}, Schwert {m.link_sword_type}, Stand {m.sram_progress_indicator}, Herzen {m.link_health_capacity}");
        if (data.Get(FairKey, -1) < 0) data.Set(FairKey, _mod.Bosses.Won ? 1 : 0);
    }

    private static int Won(GameMemory m) => Saved(m, 0x74) & 7 | (Saved(m, 0x7A) & 127) << 8;
    private static bool Has(int won, int dungeon) => dungeon < Darkness ? (won & s_bits[dungeon]) != 0 : dungeon <= Turtle && (won >> 8 & s_bits[dungeon]) != 0;

    private void Watch(GameMemory m)
    {
        var data = _ctx.FileData;
        // Free Protection from Fire: drinnen wird aus dem ersten Schild der zweite, und niemand hat dafuer Rubine genommen. Einen gestohlenen zurueckzubekommen zaehlt nicht
        int shield = Saved(m, 0x5A), rupees = m.link_rupees_goal;
        _paid = _rupees - rupees >= 50 ? 0 : _paid + 1;
        if (shield == 2 && _shield == 1 && _paid > 300 && Game.World.IsIndoors && _mod.Here == null) _got.Add("red_shield");
        if (shield != 0) _shield = shield;
        _rupees = rupees;

        // Dungeons: in dem Augenblick, in dem Amulett oder Kristall dazukommt
        int won = Won(m), progress = m.sram_progress_indicator, module = m.main_module_index;
        for (int d = 0; d <= Turtle; d++) if (Has(won, d) && !Has(_won, d) && Bare(m, d)) _got.Add("bare" + d);
        if (progress >= 3 && _progress < 3 && Bare(m, Castle)) _got.Add("bare" + Castle);
        if (module == 24 && _module != 24) { _got.Add("ganon_shows"); if (Bare(m, Tower)) _got.Add("bare" + Tower); }
        (_won, _progress, _module) = (won, progress, module);

        // ein Hieb: 1 bis 8 zaehlt das Spiel nur beim Schlagen, nicht beim Sturmlauf und nicht beim Halten
        if (m.link_sword_type is > 0 and < 5 && m.button_b_frames is >= 1 and <= 8 && m.link_is_running == 0 && data.Get(SwingKey, Broken) == Kept) { data.Set(SwingKey, Broken); if (s_tells) _ctx.Log("ERFOLG erster Hieb"); }

        Boomerang(m);
        Stone(m);
        if (m.link_sword_type == 0 && progress == 0 && !Game.World.IsIndoors && Game.World.Area is { } area && (int)area < 0x40 && !s_guarded.Contains((int)area)) _got.Add("guards");
        Palace(data);
    }

    // Am Anfang stehen Wachen an den Ausgaengen von Schloss, Links Haus und dem Gebiet links davon (Figur 3F der Stufe 0)
    private static readonly int[] s_guarded = { 0x1B, 0x1C, 0x23, 0x24, 0x2B, 0x2C };

    // viermal hintereinander kommt er zu Link zurueck, ohne lange Pause dazwischen
    private void Boomerang(GameMemory m)
    {
        int k = -1;
        for (int i = 0; i < 10 && k < 0; i++) if (m.ancilla_type[i] == 5) k = i;
        if (k >= 0) { (_thrown, _pause) = (1, 0); return; }
        if (_thrown == 1)
        {
            _thrown = 0;
            if (Game.World.IsPlaying && ++_throws >= 4) _got.Add("boomerang_love");
            if (s_tells) _ctx.Log($"ERFOLG Bumerang zurueck, {_throws}");
        }
        else if (++_pause > 300) _throws = 0;
    }

    // ein gehobener Stein (nicht Busch, Krug oder Schild) ist weg, ohne dass Link ihn geworfen hat
    private void Stone(GameMemory m)
    {
        const int Lifted = 0xEC, Held = 10;
        int now = 0;
        for (int k = 0; k < 16; k++)
            if (m.sprite_type[k] == Lifted && m.sprite_state[k] == Held && m.sprite_C[k] is 1 or 5 or 6 or 7) now = k + 1;
        if (s_tells && _frame % 30 == 0) for (int k = 0; k < 16; k++) if (m.sprite_state[k] == Held) _ctx.Log($"ERFOLG getragen: Platz {k}, Art {m.sprite_type[k]:X2}, Sorte {m.sprite_C[k]}, Stein {now}");
        if (now == 0 && _carried > 0)
        {
            int k = _carried - 1;
            if (m.sprite_state[k] == 0 || m.sprite_type[k] != Lifted) _got.Add("rock");
            if (s_tells) _ctx.Log($"ERFOLG Stein weg, Zustand {m.sprite_state[k]}, Art {m.sprite_type[k]:X2}");
        }
        _carried = now;
    }

    // ---------------------------------------------------------------- moeglichst wenig Ausruestung
    // Was RetroAchievements genau verlangt, steht nirgends. Unsere Regel: nichts, was fuer diesen Dungeon und die Wege davor nicht noetig ist

    private static bool Bare(GameMemory m, int dungeon)
    {
        int won = Won(m), hearts = 3 + System.Numerics.BitOperations.PopCount((uint)won & 0x7F07);
        bool Went(int d) => d == dungeon || Has(won, d);
        bool none(int at) => Saved(m, at) == 0;
        return none(0x5B) && m.link_sword_type <= (dungeon <= Hera ? 1 : 2) && Saved(m, 0x5A) <= 1 && m.link_health_capacity <= 8 * hearts
            && Enumerable.Range(0, 4).Count(i => !none(0x5C + i)) <= 1 && none(0x70) && none(0x71) && none(0x7B)
            && Saved(m, 0x40) < 3 && none(0x41) && none(0x44) && none(0x47) && none(0x4D) && none(0x51) && none(0x52)
            && (none(0x48) || Went(Mire)) && (none(0x49) || Went(Turtle)) && (none(0x4E) || dungeon != Eastern)
            && (Saved(m, 0x54) < 2 || Went(Ice) || Went(Mire) || Went(Turtle) || dungeon == Tower);
    }

    // ---------------------------------------------------------------- der Palast

    /// <summary>Der Tuersteher hat Link durchgelassen. fair: wegen Ganon und der Raetsel, nicht wegen der Testhilfe.</summary>
    public void Admitted(bool fair) { _ctx.FileData.Set(HelpKey, fair ? 0 : 1); _ctx.FileData.Set(LightKey, Kept); }

    /// <summary>Ein Sprung aus den Testhilfen.</summary>
    public void Jumped() => _ctx.FileData.Set(HelpKey, 1);

    /// <summary>Ein Raetsel aus den Testhilfen; von vorn angefangen gilt es wieder.</summary>
    /// <summary>Im Palast zaehlt gerade nichts: eine Testhilfe war im Spiel, oder die Gegner sind aus.</summary>
    internal bool Helped => _ctx.FileData.Get(HelpKey, 0) != 0 || !_mod.Enemies;

    /// <summary>Eine Loesung fuer den Holzfaeller kam aus den Testhilfen.</summary>
    internal bool Riddled => _ctx.FileData.Get(RiddleKey, 0) != 0;

    public void Solved(bool helped) => _ctx.FileData.Set(RiddleKey, helped ? 1 : 0);

    private static readonly Dictionary<string, string> s_bosses = new() { ["CDb"] = "arrghus2", ["ADb"] = "mothula2", ["ECb"] = "blind2", ["69b"] = "helmasaur2", ["8A"] = "dark_links" };

    private void Palace(ModFileData data)
    {
        string room = _mod.Here?.Part.Name;
        bool inside = room != null;
        // wer fair von draussen kommt, faengt neu an
        if (inside && !_inPalace && room == global::GbaContents.Palace.Entrance && _mod.Keeper.Fair) { data.Set(HelpKey, 0); if (_mod.Swords.Taken == 0) data.Set(LightKey, Kept); }
        _inPalace = inside;
        if (!inside) { _fight = null; return; }
        bool helped = data.Get(HelpKey, 0) != 0 || !_mod.Enemies;
        if (data.Get(LightKey, Unknown) == Kept && (Game.Memory.link_sword_type > 2 || Saved(Game.Memory, 0x5B) != 0)) data.Set(LightKey, Broken);

        if (s_bosses.TryGetValue(room, out string feat))
        {
            bool done = room == "8A" ? _mod.Links.Stage > 2 : _mod.Bosses.IsBeaten(room);
            bool on = room == "8A" ? _mod.Links.Stage == 2 : !done;
            if (on && _fight != room) { (_fight, _hurt) = (room, Game.Launch.Has("GBA_HERZEN")); Note(); }
            if (_fight == room)
            {
                bool hit = Game.Memory.link_health_current < _health || Game.Memory.number_of_times_hurt_by_sprites > _hits, safe = Game.Link.IsCapeOn || Enumerable.Range(0, 10).Any(i => Game.Memory.ancilla_type[i] == 0x31);
                if (Game.Launch.Has("GBA_UNVERLETZT")) hit = false;          // Testschalter: Treffer zaehlen nicht
                if ((hit || safe) && !_hurt) { _hurt = true; if (s_tells) _ctx.Log($"ERFOLG in {room} nicht mehr moeglich: Herzen {_health}->{Game.Memory.link_health_current}, Treffer {_hits}->{Game.Memory.number_of_times_hurt_by_sprites}, Umhang oder Byrna {safe}"); }
                Note();
                if (done)
                {
                    _fight = null;
                    if (s_tells) _ctx.Log($"ERFOLG Kampf {room} vorbei, getroffen oder geschuetzt: {_hurt}, Testhilfe: {helped}");
                    if (!_hurt && !helped && _mod.BossRulesOn) _got.Add(feat);
                }
            }
        }
        else _fight = null;

        bool beaten = _mod.Bosses.IsBeaten("8A");
        if (beaten && !_beaten && room == "8A" && !helped)
        {
            data.Set(FairKey, 1);
            if (data.Get(LightKey, Unknown) == Kept) _got.Add("hidden_dungeon");
        }
        _beaten = beaten;
    }

    private void Note() => (_health, _hits) = (Game.Memory.link_health_current, Game.Memory.number_of_times_hurt_by_sprites);

    // ---------------------------------------------------------------- die Listen

    private static Func<GameMemory, bool> Item(int at, int least = 1) => m => Saved(m, at) >= least;
    private static bool Ended(GameMemory m) => m.main_module_index == 25;
    private Func<GameMemory, bool> Seen(string id) => _ => Got(id);
    private static Func<GameMemory, bool> Same(string id) => _ => Own(id);
    private static Func<GameMemory, bool> Cleared(int dungeon) => m => Has(Won(m), dungeon);

    private Feat[] Normal() => new Feat[]
    {
        new("safe_and_sound", "Safe and Sound", "Smuggle Princess Zelda out of the Hyrule Castle dungeons and to safety at the Sanctuary", 83, m => m.sram_progress_indicator >= 2),
        new("courage", "Courage of Your Convictions", "Obtain the Pendant of Courage from the Eastern Palace", 92, Cleared(Eastern)),
        new("power", "Power of the Earth", "Obtain the Pendant of Power from the Desert Palace", 90, Cleared(Desert)),
        new("wisdom", "Wisdom Atop the Mountain", "Obtain the Pendant of Wisdom from the Tower of Hera", 88, Cleared(Hera)),
        new("dark_world", "Dishonorable Duel", "Enter the Dark World for the first time", 66, m => m.savegame_is_darkworld != 0),
        new("darkness", "Slayer of Darkness", "Free a maiden from the Palace of Darkness", Crystal, Cleared(Darkness)),
        new("swamp", "Swamp Seeker", "Free a maiden from the Swamp Palace", Crystal, Cleared(Swamp)),
        new("skull", "Skull Survivor", "Free a maiden from Skull Woods", Crystal, Cleared(Skull)),
        new("thieves", "Thief in the Night", "Free a maiden from the Thieves' Hideout", Crystal, Cleared(Thieves)),
        new("ice", "Icy Reception", "Free a maiden from the Ice Palace", Crystal, Cleared(Ice)),
        new("mire", "Miserable in the Muck", "Free a maiden from Misery Mire", Crystal, Cleared(Mire)),
        new("turtle", "Slow and Steady Does It", "Free Princess Zelda from Turtle Rock", Crystal, Cleared(Turtle)),
        new("eternal_evil", "Eternal Evil", "Discover the true entity behind the plot to capture all of the maidens", 99, m => Got("ganon_shows") || (m.Byte(0xF280 + 0x5B) & 0x20) != 0),
        new("golden_age", "The Golden Age", "Return the Golden Land to its former glory", 72, Ended),
        new("unbroken", "Unbroken Link", "Beat the game without getting a Game Over screen", 76, Same("never_say_die")),
        new("armos", "Armos Annihilator", "Defeat all of the Armos Knights without being harmed", 1, Same("eastern_flawless")),
        new("lanmolas", "Lanmola Lancer", "Defeat all three Lanmolas without being harmed", 59, Same("desert_flawless")),
        new("moldorm", "Moldorm Mangler", "Defeat Moldorm without being harmed", 66, Same("hera_flawless")),
        new("agahnim", "Agahnim Agonizer", "Defeat Agahnim without being harmed in Hyrule Castle", 70, Same("agahnim_flawless")),
        new("helmasaur", "Kingkiller", "Defeat the Helmasaur King without being harmed", 28, Same("darkness_flawless")),
        new("arrghus", "The Answer to Arrghus", "Defeat Arrghus without being harmed", 9, Same("swamp_flawless")),
        new("mothula", "Mothula Murderer", "Defeat Mothula without being harmed", 16, Same("skull_flawless")),
        new("blind", "Blind, Deaf, and Dumb", "Defeat Blind without being harmed", 60, Same("thieves_flawless")),
        new("kholdstare", "Kholdstare Conquerer", "Defeat Kholdstare without being harmed", 78, Same("ice_flawless")),
        new("vitreous", "Vitreous Vivisector", "Defeat Vitreous without being harmed", 49, Same("mire_flawless")),
        new("trinexx", "Triumph Over Trinexx", "Defeat Trinexx without being harmed", 18, Same("turtle_flawless")),
        new("ganon", "Boar Hunter", "Defeat Ganon without being harmed", 4, Same("ganon_flawless")),
        new("fighting_fit", "Fighting Fit", "Obtain the Fighter's Sword and the Fighter's Shield", 69, m => m.link_sword_type is >= 1 and <= 4 && Saved(m, 0x5A) >= 1),
        new("master_sword", "Master of Hyrule", "Obtain the Master Sword", 70, m => m.link_sword_type is >= 2 and <= 4),
        new("tempered", "Dwarven Craftsmanship", "Obtain the Tempered Sword", 71, m => m.link_sword_type is >= 3 and <= 4),
        new("golden_sword", "Golden Wish", "Obtain the Golden Sword", 72, m => m.link_sword_type == 4),
        new("red_shield", "Free Protection from Fire", "Obtain the Red Shield without spending rupees on it", 75, Seen("red_shield")),
        new("lamp", "Firestarter", "Obtain the Lamp", 26, Item(0x4A)),
        new("bombs", "Demolitionist", "Acquire some Bombs", 11, Item(0x43)),
        new("bottle", "What's Inside?", "Obtain your first Bottle", 41, m => Enumerable.Range(0, 4).Any(i => Saved(m, 0x5C + i) > 0)),
        new("bottles", "All Your Bottles Belong to Us", "Obtain all four Bottles", 42, m => Enumerable.Range(0, 4).All(i => Saved(m, 0x5C + i) > 0)),
        new("net", "The Toughest Shall Now Tremble", "Obtain the Bug Catching Net", 34, Item(0x4D)),
        new("powder", "Magically Delicious", "Obtain the Magic Powder", 14, Item(0x44, 2)),
        new("book", "Ancient Tome", "Obtain the Book of Mudora", 36, Item(0x4E)),
        new("ice_rod", "Rime and Ruin", "Obtain the Ice Rod", 18, Item(0x46)),
        new("flippers", "Overpriced Merchandise", "Obtain the Zora's Flippers", 64, Item(0x56)),
        new("red_boomerang", "Red Goes Faster", "Obtain the Magical Boomerang", 7, Item(0x41, 2)),
        new("mirror", "Mirror World", "Obtain the Magic Mirror", 56, Item(0x53, 2)),
        new("cape", "You Can't See Me", "Obtain the Magic Cape", 53, Item(0x52)),
        new("byrna", "Sorcerer's Protection", "Obtain the Cane of Byrna", 51, Item(0x51)),
        new("bird", "Keeping Your Promise", "Free the bird from the center of Kakariko Village", 32, Item(0x4C, 3)),
        new("ether", "Thunderstruck", "Obtain the Ether Medallion", 22, Item(0x48)),
        new("quake", "Faultline", "Obtain the Quake Medallion", 24, Item(0x49)),
        new("bombos", "Ring of Fire", "Obtain the Bombos Medallion", 20, Item(0x47)),
        new("curse", "A True Curse", "Have a spooky critter curse your magic bar!", 14, Item(0x7B)),
        new("more", "More! More! More!", "Have a maximum bomb capacity of 50 and a maximum arrow capacity of 70 after donating at the Pond of Happiness", 11, m => Saved(m, 0x70) >= 7 && Saved(m, 0x71) >= 7),
        new("rupees_100", "Rupee Hunter", "Have more than 100 rupees", Rupee, m => m.link_rupees_goal > 100),
        new("rupees_400", "Rupee Collector", "Have more than 400 rupees", Rupee, m => m.link_rupees_goal > 400),
        new("rupees_999", "Rupee Hoarder", "Have 999 rupees", Rupee, m => m.link_rupees_goal >= 999),
        new("hearts", "Love the Past, Again", "Have all 20 Heart Containers", Heart, m => m.link_health_capacity >= 160),
        new("riddles", "Riddle of Life", "Complete the Riddle Quest and earn a new move", 72, _ => _mod.Lumberjack.Done && _ctx.FileData.Get(RiddleKey, 0) == 0),
        new("arrghus2", "Eye of the Zombie", "Defeat Arrghus II without being harmed and without using the Cane of Byrna or the Magic Cape", 101, Seen("arrghus2")),
        new("mothula2", "Moth to a Flame", "Defeat Mothula II without being harmed and without using the Cane of Byrna or the Magic Cape", 105, Seen("mothula2")),
        new("blind2", "Green Eyed Monster Girl", "Defeat Blind II without being harmed and without using the Cane of Byrna or the Magic Cape", 107, Seen("blind2")),
        new("helmasaur2", "Ironhead", "Defeat Helmasaur King II without being harmed and without using the Cane of Byrna or the Magic Cape", 103, Seen("helmasaur2")),
        new("dark_links", "Dark Side of Me", "Defeat all of the Dark Links without being harmed and without using the Cane of Byrna or the Magic Cape.", 100, Seen("dark_links")),
        new("four_swords", "Four Swords Are Better Than One", "Complete the Palace of the Four Sword", Blades, _ => _ctx.FileData.Get(FairKey, 0) == 1),
    };

    private Feat[] Bonus() => new Feat[]
    {
        new("slash_free", "Slash-Free Hero", "Beat the game without using the B button. May use dash attacks, but no sword swinging.", 62, m => Ended(m) && NoSwing),
        new("legendary", "Legendary Hero", "Beat the game without dying or using the B button. May use dash attacks, but no sword swinging.", 62, m => Ended(m) && NoSwing && Own("never_say_die")),
        new("bare_eastern", "Eastern Hymn", "Beat the Eastern Palace with the bare minimum equipment.", 92, Seen("bare" + Eastern)),
        new("bare_desert", "Desert Raven", "Beat the Desert Palace with the bare minimum equipment.", 90, Seen("bare" + Desert)),
        new("bare_hera", "Eiffel Tower High", "Beat the Tower of Hera with the bare minimum equipment.", 88, Seen("bare" + Hera)),
        new("bare_castle", "Hyrule's Angel", "Beat Agahnim in Hyrule Castle with the bare minimum equipment.", 70, Seen("bare" + Castle)),
        new("bare_darkness", "A Shout in the Dark", "Beat the Dark Palace with the bare minimum equipment.", Crystal, Seen("bare" + Darkness)),
        new("bare_swamp", "In the Green Swamp", "Beat the Swamp Palace with the bare minimum equipment.", Crystal, Seen("bare" + Swamp)),
        new("bare_skull", "Dragon's Skull", "Beat the Skull Woods with the bare minimum equipment.", Crystal, Seen("bare" + Skull)),
        new("bare_thieves", "Rusty Cage", "Beat the Thieve's Hideout with the bare minimum equipment.", Crystal, Seen("bare" + Thieves)),
        new("bare_ice", "Fire and Ice", "Beat the Ice Palace with the bare minimum equipment.", Crystal, Seen("bare" + Ice)),
        new("bare_mire", "Back in the Swamp", "Beat the Misery Mire with the bare minimum equipment.", Crystal, Seen("bare" + Mire)),
        new("bare_turtle", "Khnoro Aamar Fossil", "Beat Turtle Rock with the bare minimum equipment.", Crystal, Seen("bare" + Turtle)),
        new("bare_tower", "Blood of Ganon", "Beat Ganon's Tower with the bare minimum equipment.", 4, Seen("bare" + Tower)),
        new("hidden_dungeon", "Hidden Dungeon", "Beat the Palace of the Four Swords with the bare minimum equipment.", Blades, Seen("hidden_dungeon")),
        new("boomerang_love", "Boomerang Love", "Have the boomerang come back to you again, and again, and again.", 6, Seen("boomerang_love")),
        new("rock", "Uranium Rock", "Get rid of a rock without throwing it.", 59, Seen("rock")),
        new("guards", "I Fought the Law", "Get past the guards at the beginning of the game before getting your sword.", 74, Seen("guards")),
        new("houlihan", "Dirty Little Secret", "Find the legendary Chris Houlihan room that's inaccessible to most.", Rupee, _ => Game.World.IsIndoors && _mod.Here == null && Game.Memory.dungeon_room_index == 3),
    };

    private bool NoSwing => _ctx.FileData.Get(SwingKey, Unknown) == Kept;
}
