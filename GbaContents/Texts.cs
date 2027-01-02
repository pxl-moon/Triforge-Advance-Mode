using System.Text.RegularExpressions;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die Texte des Spiels aus der GBA-ROM. Neue Inhalte (Palast, Holzfaeller, Namen der Orte) nehmen ihre Texte immer von dort; dieser Schalter tauscht auch alle,
/// die es schon auf dem SNES gab. Nur in Sprachen, die in der ROM stehen: sonst bleibt der Text des Spiels.
/// </summary>
internal sealed class Texts(ModContext ctx)
{
    private const int Box = 168;                 // so breit ist eine Zeile im Textfeld

    // Die Bilder im Text: Die ROM nennt den Knopf nach seiner Aufgabe, und Triforge zeigt, wo sie wirklich liegt. Zugeordnet ueber die Texte, die beide Spiele haben.
    private static readonly Dictionary<string, string> s_pictures = new()
    {
        ["44"] = ">", ["47"] = "[Ankh]", ["48"] = "[Waves]", ["49"] = "[Snake]", ["4A"] = "[LinkL][LinkR]", ["5B"] = "[A]", ["5C"] = "[B]", ["5D"] = "[X]", ["5E"] = "[Y]",
        ["4D"] = "[UpL][UpR]", ["62"] = "[DownL][DownR]", ["4F"] = "[LeftL][LeftR]", ["64"] = "[RightL][RightR]", ["14D"] = "[UpL][UpR]", ["14E"] = "[DownL][DownR]", ["14F"] = "[LeftL][LeftR]", ["150"] = "[RightL][RightR]",
        ["52"] = "[1HeartL][1HeartR]", ["54"] = "[2HeartL][1HeartR]", ["55"] = "[3HeartL][3HeartR]", ["57"] = "[4HeartL][4HeartR]",
    };

    private GbaPack _rom;
    private string _language;
    private bool _named;
    private readonly List<int> _mine = new();

    /// <summary>Alle Texte des Spiels vom GBA, nicht nur die der neuen Inhalte.</summary>
    public bool Whole { get => ctx.Settings.Get("TextsWhole", false) || Game.Launch.Has("GBA_TEXTE"); set { ctx.Settings.Set("TextsWhole", value); Apply(); } }

    /// <summary>Die Namen des GBA, in den Texten und im Inventar. Solange niemand umstellt, gehen sie mit den Texten.</summary>
    public bool Named { get => Game.Launch.Has("GBA_NAMEN") ? Game.Launch.Get("GBA_NAMEN") == "1" : ctx.Settings.Get("TextsNames", Whole); set { ctx.Settings.Set("TextsNames", value); Apply(); } }
    private static readonly bool s_test = Game.Launch.Has("GBA_NAMEN");

    public void Set(GbaPack rom)
    {
        _rom = rom;
        // Zeichen, die der Schrift des SNES fehlen; auch die Texte der neuen Inhalte brauchen sie
        if (rom?.Letters(s_more.Select(l => l.Code).ToArray()) is { } more)
            foreach (var (name, letter) in s_more.Zip(more)) if (letter.Width > 0) Game.Texts.AddLetter(name.Letter, letter.Pixels, letter.Width);
        Apply();
    }
    private static readonly (char Letter, int Code)[] s_more = { ('+', 0x2B), ('/', 0x2F), ('¡', 0xA1), ('¿', 0xBF), ('œ', 0x9C) };
    public void Frame()
    {
        if ((Whole || _named) && _language != GbaContentsMod.Language) Apply();
        if (_shown != null) Show();
    }

    // Testschalter: --GBA_ZEIGTEXT=14,35: diese Texte nacheinander oeffnen, alle 90 Bilder weiterblaettern
    private readonly Queue<int> _shown = Game.Launch.Has("GBA_ZEIGTEXT") ? new(Game.Launch.Get("GBA_ZEIGTEXT").Split(',').Select(int.Parse)) : null;
    private int _wait;
    private void Show()
    {
        if (_wait == 0) Game.Events.Input.Read.Subscribe(e => { if (_wait % 90 < 3 && Game.Memory.main_module_index == 14) e.Held = Buttons.A; }, HandlerOrder.First);
        _wait++;
        if (_wait < 900 || _wait is >= 993 and < 1080 || Game.Memory.main_module_index == 14 || !Game.World.IsPlaying || _shown.Count == 0) return;
        int n = _shown.Dequeue();
        ctx.Log($"TEXTE zeigt {n} bei Bild {_wait}: {Game.Texts.Find((MessageId)n)?.Text}");
        Game.Texts.Show((MessageId)n);
        _wait = 993;
    }

    /// <summary>Noch einmal einsetzen: eine Wahl hat sich geaendert.</summary>
    public void Again() => Apply();

    private void Apply()
    {
        foreach (int n in _mine) Game.Texts.Find((MessageId)n)?.Reset();
        _mine.Clear();
        (_language, _named) = (GbaContentsMod.Language, Named);
        if (Game.Launch.Get("GBA_TEXTE") == "log") Check();
        var all = Whole ? _rom?.Messages(_language) : null;
        if (_rom == null || all == null && !_named) return;
        var kept = new List<int>();
        int named = 0;
        for (int n = 0; n < (all?.Length ?? Game.Texts.GameCount); n++)
        {
            if (n == RebuiltRooms.Message && ctx.Settings.Get("HoulihanFix", true)) continue;              // mit Chris Houlihans Namen, den nennt nur das SNES
            if (Game.Texts.Find((MessageId)n) is not { IsChanged: false } message) continue;       // was eine andere Mod schon geaendert hat, bleibt ihres
            string text = all == null ? message.Original : Written(all[n]);
            // Fragen und eingesetzte Zahlen wertet das Spiel selbst aus. Weichen sie ab, bleibt der Text des Spiels: so beim Speichern, wo das GBA einen dritten Punkt hat
            bool own = all == null;
            if (Frame(text) != Frame(message.Original)) { kept.Add(n); (text, own) = (message.Original, true); }
            if (own == _named && Names.Change(text, n, _language, _named, Wide, Box) is var other && other != text)
            {
                if (s_test) ctx.Log($"NAMEN {n}: {other}{(Regex.Split(other, @"\[(?:1|2|3|Scroll|Waitkey|Choose\d?)\]").Max(Wide) is > Box and var most ? $" ZU BREIT {most}" : "")}");
                (text, named) = (other, named + 1);
            }
            if (text == message.Original) continue;
            message.Text = text;
            _mine.Add(n);
        }
        ctx.Log($"Texte aus der ROM ({_language}): {(all == null ? 0 : _mine.Count)}, vom Spiel geblieben: {string.Join(" ", kept)}; Namen vom {(_named ? "GBA" : "SNES")}, dafuer umgestellt: {named}");
    }

    private static string Written(string text) => Regex.Replace(text, @"\[Bild (\w+)\]", p => s_pictures.GetValueOrDefault(p.Groups[1].Value, "")).Replace("…", "[...]");
    private static string Frame(string text) => string.Concat(Regex.Matches(text, @"\[(Choose\d?|Selchg|Item|NextPic|Number \d+)\]").Select(p => p.Value));

    private static int Wide(string line) => Regex.Replace(line, @"\[(Name|Speed|Wait|Sound|Window|Position|Color|ScrollSpd|Number|NextPic|Selchg|Item)[^\]]*\]", "") is { Length: > 0 } bare ? 8 * Regex.Matches(bare, @"\[[^\]]*\]").Count + (Regex.Replace(bare, @"\[[^\]]*\]", "") is { Length: > 0 } plain ? Game.Texts.Picture(plain, 0xFFFFFFFF).Width : 0) : 0;

    // Testschalter: jede Sprache der ROM auf fehlende Buchstaben und zu breite Zeilen pruefen
    private void Check()
    {
        const System.Reflection.BindingFlags all_ = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        int Ask(string name, char c) => typeof(TextRegistry).GetMethod(name, all_, new[] { typeof(char) }) is { } how ? (int)how.Invoke(how.IsStatic ? null : Game.Texts, new object[] { c }) : 0;
        bool Known(char c) => Ask("AlphabetCode", c) >= 0 || Ask("Letter", c) >= 0;
        int Widest(string text) => Regex.Split(text, @"\[(?:1|2|3|Scroll|Waitkey|Choose\d?)\]").Max(Wide);
        var own = Enumerable.Range(0, Game.Texts.GameCount).Select(n => Game.Texts.Find((MessageId)n)?.Original ?? "").ToArray();
        ctx.Log($"TEXTE Spiel {GbaContentsMod.Language}: breiteste Zeile {own.Max(Widest)}");
        void Put(string name, string[] list) => File.WriteAllLines(ctx.PathOf($"texte_{name}.txt"), list.Select((t, n) => $"{n}\t{t}"));
        Put($"{GbaContentsMod.Language}_snes", own);
        foreach (string language in new[] { "en", "fr", "de", "es", "it" })
        {
            if (_rom?.Messages(language) is not { } all) { ctx.Log($"TEXTE {language}: nicht in der ROM"); continue; }
            var texts = all.Select(Written).ToArray();
            Put($"{language}_gba", texts);
            string missing = string.Concat(texts.SelectMany(t => Regex.Replace(t, @"\[[^\]]*\]", "")).Distinct().Where(c => c != ' ' && !Known(c)).Order());
            var wide = texts.Select((t, n) => (n, Wide: Widest(t))).Where(t => t.Wide > Box).ToArray();
            ctx.Log($"TEXTE {language}: breiteste Zeile {texts.Max(Widest)}, breiter als {Box}: {string.Join(" ", wide.Take(30).Select(t => $"{t.n}={t.Wide}"))}; fehlende Buchstaben '{missing}' in {string.Join(" ", texts.Select((t, n) => (t, n)).Where(t => Regex.Replace(t.t, @"\[[^\]]*\]", "").Intersect(missing).Any()).Select(t => t.n))}; Aufbau anders: {string.Join(" ", texts.Select((t, n) => (t, n)).Where(t => Frame(t.t) != Frame(own[t.n])).Select(t => t.n))}; unbekannt: {string.Join(" ", texts.SelectMany(t => Regex.Matches(t, @"\[\?[^\]]*\]").Select(p => p.Value)).Distinct())}");
        }
    }
}
