using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die vier Bosse des Palasts. Es sind die des Spiels (Blind, Mothula, Arrghus, Helmasaur-Koenig) an dem Platz, den die ROM nennt;
/// Triforge laesst sie auch ausserhalb ihrer eigenen Raeume kaempfen. Hier steht nur, wer besiegt ist und was sie im Palast anders machen.
/// </summary>
internal sealed class Bosses
{
    private readonly GbaContentsMod _mod;
    private readonly ModContext _ctx;
    private bool _seen;
    private int _gone, _age;
    private ModImage _uncle;
    private string _words;
    private Person _person;
    private int _talk;                                       // 0: er wartet, 1: der Text ist offen, 2: der Kampf laeuft
    internal readonly BossRules Rules;
    internal readonly BossLooks Looks;

    public Bosses(GbaContentsMod mod, ModContext ctx) { (_mod, _ctx) = (mod, ctx); Rules = new BossRules(ctx); Looks = new BossLooks(mod, Rules); }

    /// <summary>Blinds Gestalt und seine Worte aus der ROM.</summary>
    public void Set(GbaPack rom, string language)
    {
        _uncle = rom.Uncle();
        Looks.Set(rom);
        _words = rom.Exact(0x1A7, language) ?? (language == "de" ? "... Du kommst zu spät." : "... You are too late.");
    }

    /// <summary>Er steht noch als Mensch da: die Tuer hinter Link bleibt offen.</summary>
    public bool IsWaiting => _person != null || _mod.Here?.Part.Name == "8A" && _mod.Links.IsWaiting;

    private static string Key(string part) => "Boss" + part;
    public bool IsBeaten(string part) => !_mod.Enemies || _ctx.FileData.Get(Key(part), 0) != 0;
    /// <summary>Der Endkampf ist jedes Mal wieder da; hier bleibt stehen, dass er einmal gewonnen wurde. Aeltere Spielstaende kennen nur den Eintrag des Raums.</summary>
    public bool Won => _ctx.FileData.Get(WonKey, 0) != 0 || _ctx.FileData.Get(Key("8A"), 0) != 0;
    private const string WonKey = "PalastGeschafft";
    public void Beat(string part, bool beaten = true) => _ctx.FileData.Set(Key(part), beaten ? 1 : 0);

    /// <summary>Nach dem Lesen der ROM: die Raeume, in denen Bosse anders kaempfen als zu Hause.</summary>
    public void Prepare()
    {
        var rules = Game.Rules.Bosses;
        var blind = _mod.Of("ECb").Id;
        var moth = _mod.Of("ADb").Id;
        rules.BlindAtOnce = r => r == blind;
        rules.MothulaNoSpikes = r => r == moth;
    }

    private static IEnumerable<Sprite> Parts => Game.Actors.OfType<Sprite>().Where(s => s.Exists && s.Kind == ActorKind.Boss);

    public void Enter(GbaContentsMod.Place p)
    {
        _seen = false; _gone = _age = _talk = 0;
        _person = null;
        if (p.Part.Name == "8A" && _mod.Enemies) { if (Won) _ctx.FileData.Set(WonKey, 1); Beat("8A", false); _mod.Links.Enter(p); return; }      // der Endkampf ist jedes Mal da
        if (!Palace.BossRooms.Contains(p.Part.Name) || !IsBeaten(p.Part.Name)) return;
        foreach (var part in Parts.ToArray()) part.Remove();
    }

    public void Frame(GbaContentsMod.Place p)
    {
        string name = p.Part.Name;
        // der Onkel sitzt schon da, waehrend das Bild aufgeht: sonst ist einen Augenblick lang Blind zu sehen
        if (name == "ECb" && _mod.BossRulesOn && !IsBeaten(name) && _talk == 0 && Game.Memory.main_module_index == 7 && Game.Memory.submodule_index == 0xF)
        {
            if (_person == null) Rules.Begin((Game.Link.X & ~511) + p.Part.X, Game.Link.Y & ~511);
            foreach (var part in Parts.ToArray()) part.Remove();
            Uncle(p);
        }
        if (!Palace.BossRooms.Contains(name) || !Game.World.IsPlaying) return;
        if (name == "8A") { if (_mod.Enemies && !IsBeaten(name) && _mod.Links.Frame()) End(); return; }
        if (++_age < 4 && IsBeaten(name)) { Enter(p); return; }
        // der Herzcontainer faellt im Palast nicht: nach dem Boss geht es zum Schwert
        foreach (var heart in Game.Actors.OfType<Sprite>().Where(s => s.Exists && s.SpriteType == Game.Sprites[SpriteId.HeartContainer]).ToArray()) heart.Remove();
        if (IsBeaten(name)) return;
        if (_mod.BossRulesOn)
        {
            if (_age <= 1) Rules.Begin((Game.Link.X & ~511) + p.Part.X, Game.Link.Y & ~511);
            if (name == "ECb" && !Uncle(p)) return;
            Rules.Adopt();
        }
        Rules.LooksOn = _mod.BossLooksOn;
        Looks.Frame();
        if (Parts.Any()) { _seen = true; _gone = 0; return; }
        if (!_seen || ++_gone < 60) return;
        Beat(name);
        _mod.Play(Tones.Palace);
        if (Game.Launch.Has("GBA_TEST")) _ctx.Log($"BOSS {name} besiegt");
    }

    // nach dem Endkampf folgt der Abspann der Schattenwelt. Geht er in dieser Fassung von Triforge nicht, steht Link wieder im Eingang
    private void End()
    {
        Beat("8A");
        _ctx.FileData.Set(WonKey, 1);
        _ctx.Log("PALAST geschafft");
        if (!_mod.Ending.Start()) _mod.Go(Palace.Entrance, 15, 26);
    }

    private const int UncleX = 0x78, UncleY = 0x158;        // im Raum, wie in der ROM

    // Blind steht erst in der Gestalt von Links Onkel da und rührt sich nicht. Nach seinen Worten faellt die Tuer zu, und er verwandelt sich
    private bool Uncle(GbaContentsMod.Place p)
    {
        if (_talk == 2) return true;
        int x = Rules.Left + UncleX, y = Rules.Top + UncleY;
        if (_person == null)
        {
            foreach (var part in Parts.ToArray()) part.Remove();
            _person = Game.Actors.Spawn(new PersonLook(new ModImage(16, 24, new uint[16 * 24], 16, 24), 16, 24, 1), x, y + 3, Facing.Down);                          // so bleibt Link wie auf dem GBA 17 Pixel unter ihm stehen
            if (_person == null) { _ctx.LogWarning("Blinds Gestalt hat keinen Platz bekommen."); Fight(x, y); return true; }
            _person.IsSolid = true;
            _person.LooksAtLink = false;
            _person.Stay();
            _person.Talked.Subscribe(() => { if (_talk == 0) { _talk = 1; Game.Texts.Show(_words); } });
        }
        if (_talk == 0) return false;
        _person.Remove();
        _person = null;
        Fight(x, y);
        return true;
    }

    private void Fight(int x, int y)
    {
        _talk = 2;
        var blind = Game.Sprites[(SpriteId)0xCE];
        blind.Spawn(x + 0x10, y + 0x28, s => { s.VarA = 1; s.VarC = 0; s.Frame = 0xF; s.Timer = 0x2F; s.Harmless = true; Game.Memory.sprite_ignore_projectile[s.Slot] = 9; });
        Last(blind, x, y - 8);
        Game.Sound.PlayEffect(Tones.Bomb);
        _mod.Play(Tones.Boss);
        if (Game.Launch.Has("GBA_TEST")) _ctx.Log("BOSS Blind verwandelt sich");
    }

    // In der ROM sitzt er auf Platz 0. Neue Figuren bekommen den hoechsten freien Platz, und vorn liegt, wer den hoeheren hat: auf Platz 14 laegen seine
    // Koepfe und Feuerkugeln unter ihm (Original: 1:19:31, der Kopf liegt vor dem Umhang). Darum erst die Plaetze davor fuellen, dann wieder leeren
    private void Last(SpriteType type, int x, int y)
    {
        var all = new List<Sprite>();
        while (type.Spawn(x, y, null) is { } next)
        {
            if (next.Slot >= 16) { next.Remove(); break; }
            all.Add(next);
            if (next.Slot == 0) break;
        }
        var last = all.OrderBy(s => s.Slot).FirstOrDefault();
        foreach (var other in all) if (other != last) other.Remove();
        if (Game.Launch.Has("GBA_TEST")) _ctx.Log($"BOSS auf Platz {last?.Slot}");
    }

    /// <summary>Auch waehrend ein Text offen ist.</summary>
    public void Draw(GbaContentsMod.Place p)
    {
        if (p.Part.Name == "8A") _mod.Links.DrawSwords();
        if (_person == null || p.Part.Name != "ECb") return;
        Game.Graphics.DrawWorldStanding(_uncle, 0, Rules.Left + UncleX - 8, Rules.Top + UncleY, Rules.Top + UncleY + 25);
    }
}
