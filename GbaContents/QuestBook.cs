using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Zwei Eintraege im Quest-Buch von Triforge (Wunsch des Nutzers, nichts davon ist aus der ROM): die Raetsel des Holzfaellers und der Palast der vier Schwerter,
/// beide als Nebenquest. Sie erscheinen, sobald sie offenstehen. Wie weit sie sind, steht nicht hier: es wird jedes Mal an dem abgelesen, was die Mod ohnehin in der
/// Spieldatei hat. So stimmt das Buch auch fuer Spielstaende, die aelter sind als es selbst.
/// </summary>
internal sealed class QuestBook
{
    private const int DoorX = 0x560, DoorY = 0xF0;                    // die Tuer der Holzfaeller und das Loch in der Pyramide: die Marke schwebt 15 Punkte darueber
    private const int CrackX = 0x8E0, CrackY = 0x7C8;

    private sealed class Entry { public Quest Quest; public Func<bool> Open, Done, Begun; public Action Name; public bool Quiet; }

    private readonly GbaContentsMod _mod;
    private readonly ModContext _ctx;
    private readonly Entry[] _all;
    private bool? _german;
    private static readonly bool Test = Game.Launch.Has("GBA_BUCH");       // Testschalter: das Buch geht nach vier Sekunden auf

    public bool On { get => _ctx.Settings.Get("QuestBook", true); set => _ctx.Settings.Set("QuestBook", value); }

    public QuestBook(GbaContentsMod mod, ModContext ctx, Func<bool> welcome)
    {
        (_mod, _ctx) = (mod, ctx);
        int Solved() => _mod.Lumberjack.Done ? 10 : Math.Max(0, _mod.Lumberjack.Riddle - 1);
        int Swords() => _mod.Bosses.Won ? 4 : _mod.Swords.Count;
        var riddles = Add("Raetsel", QuestGoal.When(null, () => _mod.Lumberjack.Riddle > 0), QuestGoal.When("", Solved, 10));
        var palace = Add("Palast", QuestGoal.When(null, () => _mod.Keeper.Paid || Swords() > 0), QuestGoal.When("", Swords, 4), QuestGoal.When(null, () => _mod.Bosses.Won));
        _all = new[]
        {
            new Entry
            {
                Quest = riddles, Begun = () => _mod.Lumberjack.Riddle > 0, Done = () => _mod.Lumberjack.Done,
                Open = () => _mod.Lumberjack.Riddle > 0 || Lumberjack.IsWelcome,
                Name = () =>
                {
                    Word(riddles, "Die Rätsel des Holzfällers", "The Lumberjack's Riddles",
                        "Einer der Holzfäller stellt Link zehn Rätsel. Die Lösungen fängt er mit dem Schmetterlingsnetz.", "One of the lumberjacks has ten riddles for Link. The answers are caught with the bug-catching net.",
                        ("Besuche das Haus der Holzfäller", "Visit the lumberjacks' house"), ("Löse die Rätsel", "Solve the riddles"));
                    riddles.Steps[1].Goals[0].Text = Two("Gelöst", "Solved");
                    var door = QuestPlace.Outdoors(DoorX, DoorY, false, Two("Haus der Holzfäller", "Lumberjacks' house"));
                    foreach (var step in riddles.Steps) step.Place = door;
                },
            },
            new Entry
            {
                Quest = palace, Begun = () => _mod.Keeper.Paid || Swords() > 0, Done = () => _mod.Bosses.Won,
                Open = () => _mod.IsOpen && (_mod.Keeper.Paid || Swords() > 0 || _mod.Bosses.Won || welcome()),
                Name = () =>
                {
                    Word(palace, "Der Palast der vier Schwerter", "The Palace of the Four Sword",
                        "Eine Öffnung in der Pyramide der Schattenwelt führt in einen Palast, in dem vier Schwerter warten.", "A hole in the pyramid of the Dark World leads to a palace where four swords are waiting.",
                        ("Geh durch die Öffnung in der Pyramide", "Go through the hole in the pyramid"), ("Besiege die Bosse und hole die Schwerter", "Beat the bosses and take the swords"),
                        ("Öffne das Siegel und bestehe den letzten Kampf", "Break the barrier and win the final fight"));
                    palace.Steps[1].Goals[0].Text = Two("Schwerter", "Swords");
                    foreach (var step in palace.Steps) step.Place = QuestPlace.Outdoors(CrackX, CrackY, true, Two("Öffnung in der Pyramide", "Hole in the pyramid"));
                },
            },
        };
        foreach (var e in _all)
        {
            e.Quest.CanStart = () => On && e.Open();
            e.Quest.Finished = _ => { if (!e.Quiet) Tell(e.Quest, "Nebenquest geschafft", "Side quest done", true); };
        }
    }

    private Quest Add(string id, params QuestGoal[] goals)
    {
        var quest = _ctx.AddQuest(id, id);
        foreach (var goal in goals) quest.Step("", goal);
        // Triforges eigene Meldungen gibt es nur auf Englisch, und jeden Schritt braucht es nicht: die Mod sagt selbst Bescheid, einmal am Anfang und einmal am Ende
        (quest.Tells, quest.CanGiveUp) = (false, false);
        // auf der Anzeige steht sie erst, wenn der Spieler das im Buch waehlt
        quest.Started = q => { if (q.IsTracked) q.IsTracked = false; };
        return quest;
    }

    private static string Two(string german, string english) => Say.Two(german, english);
    private static void Word(Quest q, string german, string english, string about, string aboutEnglish, params (string, string)[] steps)
    {
        (q.Name, q.About, q.Group) = (Two(german, english), Two(about, aboutEnglish), Two("Nebenquest", "Side quest"));       // dieselben Woerter nimmt Broadcast Mode
        for (int i = 0; i < steps.Length; i++) q.Steps[i].Text = Two(steps[i].Item1, steps[i].Item2);
    }

    private static void Tell(Quest q, string german, string english, bool great) => Game.Ui.Notifications.Show(null, 0, Two(german, english), q.Name, 0xFFFFFFFF, great, "GbaContents." + q.Id);

    /// <summary>Jedes Bild. Nicht im Abspann: da ist Link nicht im Spiel.</summary>
    public void Frame()
    {
        if (!Game.World.IsPlaying) return;
        if (_german != Say.German) { _german = Say.German; foreach (var e in _all) e.Name(); }
        foreach (var e in _all)
        {
            var q = e.Quest;
            bool open = On && e.Open();
            // ausgeschaltet, eine andere Spieldatei oder von vorn begonnen (Testhilfe): aus dem Buch, beim naechsten Mal wird neu abgelesen
            if (q.State != QuestState.New && (!open || q.State == QuestState.Failed || q.State == QuestState.Done && !e.Done())) q.Reset();
            if (!open || q.State != QuestState.New) continue;
            e.Quiet = e.Done();                                         // schon frueher geschafft: steht gleich als erledigt darin, ohne Meldung
            bool begun = e.Begun() || e.Quiet;
            if (q.Start() && !begun) Tell(q, "Neue Nebenquest", "New side quest", false);
        }
        if (Test && ++_age % 300 == 0) _ctx.Log("BUCH " + string.Join(" | ", _all.Select(e => $"{e.Quest.Name}: {e.Quest.State}, {e.Quest.Current?.Text ?? "-"} {string.Join(",", e.Quest.Current?.Goals.Select(g => $"{g.Has}/{g.Needed}") ?? Array.Empty<string>())}, Anzeige {e.Quest.IsTracked}")));
        if (Test && _age == 240) Game.Ui.Screens.Open(Log());
    }
    private int _age;

    /// <summary>Das Buch: es zeigt die Quests aller Mods.</summary>
    public static QuestLog Log() => new() { Title = Two("Quest-Buch", "Quest book"), Empty = Two("Noch keine Quests.", "No quests yet.") };
}
