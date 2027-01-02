using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Was Gegner auf dem GBA anders machen als im SNES-Spiel, jeder Punkt mit eigenem Schalter. Das Spiel fuehrt seine Gegner weiter selbst, hier wird nur die eine Stelle geaendert, in der sich die
/// beiden Fassungen unterscheiden. In der Welt von Broadcast Mode ruhen alle.
/// </summary>
internal sealed class EnemyRules
{
    private const int Raven = 0x00, Geldman = 0x4C, GoriyaGreen = 0x83, GoriyaRed = 0x84, Mothula = 0x88, Stalfos = 0xA7;
    private readonly ModContext _ctx;
    private readonly Dictionary<int, (Func<bool> On, Behavior Rule)> _of;
    private int[] _moth;
    private bool _quiet;

    public EnemyRules(ModContext ctx)
    {
        _ctx = ctx;
        // Testschalter: --GBA_STELLEN=Name:1,Name:0 stellt Schalter beim Start
        if (Game.Launch.Has("GBA_STELLEN")) foreach (var p in Game.Launch.Get("GBA_STELLEN").Split(',').Select(p => p.Split(':'))) if (p[0] == "EastSign") ctx.Settings.Set(p[0], int.Parse(p[1])); else ctx.Settings.Set(p[0], p[1] == "1");
        _of = new()
        {
            [Geldman] = (() => Geldmen, new Sand()),
            [GoriyaGreen] = (() => Goriyas, new Goriya()),
            [GoriyaRed] = (() => Goriyas, new Goriya()),
            [Stalfos] = (() => Rising, new Riser()),
            [Raven] = (() => Crows, new Crow()),
        };
        Game.Events.Player.ItemUsing.Subscribe(Using);
    }

    private bool Get(string name, bool fresh) => _ctx.Settings.Get(name, fresh);
    public bool Moth { get => Get("MothulaGold", true); set => _ctx.Settings.Set("MothulaGold", value); }
    public bool Quiet { get => Get("BossDeathQuiet", false); set => _ctx.Settings.Set("BossDeathQuiet", value); }
    public bool Geldmen { get => Get("GeldmenQuick", false); set => _ctx.Settings.Set("GeldmenQuick", value); }
    public bool Goriyas { get => Get("GoriyasWalk", false); set => _ctx.Settings.Set("GoriyasWalk", value); }
    public bool Rising { get => Get("StalfosRising", false); set => _ctx.Settings.Set("StalfosRising", value); }
    public bool Crows { get => Get("CrowsBold", false); set => _ctx.Settings.Set("CrowsBold", value); }

    internal static bool Rests => Abroad.Now;
    private static bool Logs => Game.Launch.Has("GBA_TEST") || Game.Launch.Has("GBA_REGELN");

    /// <summary>
    /// Die Spalte von Mothula in der Schadenstabelle (Europa 17F18C): Klasse 4 (goldenes Schwert, gehaerteter Wirbel) und 5 (goldener Wirbel) richten auf dem GBA Schaden an, im SNES-Spiel keinen.
    /// </summary>
    public void Set(GbaPack rom) => _moth = rom.Wounds(Mothula)?.Select((r, i) => i is 4 or 5 ? r : -1).ToArray();

    public void Frame(bool palace)
    {
        bool rest = Rests;
        foreach (var s in Game.Actors.OfType<Sprite>())
        {
            if (!s.Exists || s.ModType != null || !_of.TryGetValue((int)s.GameType, out var rule)) continue;
            bool on = !rest && rule.On();
            if (on && s.Behavior == null) s.Behavior = rule.Rule; else if (!on && s.Behavior == rule.Rule) s.Behavior = null;
        }
        // im Palast gelten die Wunden der ROM ohnehin ganz (GbaContentsMod.Wounds); beim Verlassen setzt es sie auf die des Spiels zurueck
        var moth = Game.Sprites[(SpriteId)Mothula];
        if (palace || _moth == null) return;
        bool gold = Moth && !rest;
        if (gold && moth.WeaponRows == null) { moth.WeaponRows = _moth; if (Logs) _ctx.Log("MOTHULA goldenes Schwert wirkt: Klasse 4 und 5 -> Reihe " + _moth[4] + ", " + _moth[5]); }
        else if (!gold && moth.WeaponRows is { } rows && rows.SequenceEqual(_moth)) { moth.WeaponRows = null; if (Logs) _ctx.Log("MOTHULA wie im Spiel"); }
    }

    // ROM A26AC: die Abfrage der Taste Y sagt "nicht gedrueckt", solange derselbe Merker gesetzt ist, der auch das Menue sperrt. Ein sterbender Boss setzt ihn (EE8D4), der Raum danach loescht ihn (CF5B0).
    // Im SNES-Spiel kann Link weiterschiessen, und die Pfeile bleiben im sterbenden Lanmola stecken
    private void Using(ItemUsingArgs e)
    {
        if (!Quiet || Rests || e.Cancel || Game.Memory.flag_block_link_menu == 0) { _quiet = false; return; }
        e.Cancel = true;
        if (Logs && !_quiet) _ctx.Log($"GEGENSTAND {e.Item} gesperrt, ein Boss stirbt");
        _quiet = true;
    }

    // ROM EB328: wieder unter dem Sand, wartet der Geldmann gar nicht mehr (im SNES-Spiel 16 Bilder)
    private sealed class Sand : Behavior
    {
        public override void Update(Actor a)
        {
            var s = (Sprite)a;
            int before = s.AiState;
            s.RunOriginal();
            if (before == 4 && s.AiState == 0) s.Timer = 0;
        }
    }

    // ROM EEB04: die Nachahmer fragen nicht das Byte ab, das beim Schieben gesetzt ist, sondern 16F9: das steht nur, solange Links Schwert gerade etwas trifft (16 Bilder, C4E5C, C593C) oder abprallt (C4740, C62D4). Die Zyklopen derselben Nummer haben damit nichts zu tun
    private sealed class Goriya : Behavior
    {
        public override void Update(Actor a)
        {
            var s = (Sprite)a;
            var m = Game.Memory;
            if (s.VarB == 0) { s.RunOriginal(); return; }
            byte drags = m.bitmask_of_dragstate, lent = m.set_when_damaging_enemies;
            m.bitmask_of_dragstate = lent;
            s.RunOriginal();
            if (m.bitmask_of_dragstate == lent) m.bitmask_of_dragstate = drags;
        }
    }

    // ROM ECBD0 und ECEC8: solange das unsichtbare Skelett im Ostpalast erst noch entsteht, geht alles durch es hindurch
    private sealed class Riser : Behavior
    {
        public override void Update(Actor a)
        {
            var s = (Sprite)a;
            bool rising = s.VarA == 0 && s.VarE != 0;
            s.RunOriginal();
            if (s.VarA == 0 && (rising || s.VarE != 0)) s.IgnoresProjectiles = s.VarE != 0 && s.Timer != 0;
        }
    }

    // ROM E6368: im Sturzflug zielt die Kraehe in der einen Welt ofter neu als in der anderen; das GBA fragt genau andersherum. In der Lichtwelt sind die Kraehen damit hartnaeckiger
    private sealed class Crow : Behavior
    {
        public override void Update(Actor a)
        {
            var s = (Sprite)a;
            var m = Game.Memory;
            if (s.AiState != 2) { s.RunOriginal(); return; }
            byte world = m.is_in_dark_world;
            m.is_in_dark_world = (byte)(world == 0 ? 1 : 0);
            s.RunOriginal();
            m.is_in_dark_world = world;
        }
    }
}
