using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Der Schriftzug beim Betreten eines Dungeons, Text aus der ROM. Im Original ist er ein gewoehnlicher Text ohne Rahmen (Nummer 405 bis 416): je Bild
/// ein Zeichen, auch die Leerzeichen, mit dem Buchstabenton (Europa 128DF8), am Ende der Abschlusston, und dann bleibt er, bis man eine Taste drueckt
/// (12AC58). Hier haelt ein leeres Textfeld des Spiels an und wartet auf die Taste, darueber stehen die Buchstaben des Spiels in Weiss.
/// </summary>
internal sealed class Nameplate
{
    private const int NewLine = 2, Rest = 16;            // Bilder: ein Zeilenwechsel, und die Ruhe vor dem Abschlusston
    private readonly ModContext _ctx;
    private readonly Dictionary<DungeonId, string> _names = new();
    private string[] _lines;
    private int _time, _wait, _shut, _outside;
    private readonly ModHudPart _part;          // eigenes Teil unter "Anzeige verschieben"
    private const int Wide = 224, Line = 16;

    /// <summary>Im Palast der vier Schwerter: er ist im Original kein Dungeon und hat seinen eigenen Schriftzug.</summary>
    internal Func<bool> InPalace = () => false;

    public Nameplate(ModContext ctx)
    {
        _ctx = ctx;
        _part = Game.Ui.Hud.AddPart("GbaContents.Nameplate", Say.Two("Dungeon-Name", "Dungeon name"), 128 - Wide / 2, 112 - Line, Wide, 2 * Line);
        Game.Events.World.DungeonEntered.Subscribe(e => { if (Dungeons && !InPalace() && _names.TryGetValue(e.Dungeon.Id, out string name)) Show(name); });
    }

    /// <summary>Er steht fertig da und wartet auf eine Taste.</summary>
    internal bool Waits => _lines != null && _wait == 0 && _time > Last && Game.Memory.main_module_index == 14 && Game.Memory.text_wait_countdown2 == 0;
    private int Last => _lines.Sum(l => l.Length + NewLine) - NewLine;

    public bool Dungeons
    {
        get => Game.Launch.Has("GBA_SCHILD") || _ctx.Settings.Get("Nameplates", false);
        set => _ctx.Settings.Set("Nameplates", value);
    }

    // die Texte 405 bis 415 in der Reihenfolge der ROM
    private static readonly DungeonId[] s_order =
    {
        DungeonId.EasternPalace, DungeonId.DesertPalace, DungeonId.TowerOfHera, DungeonId.PalaceOfDarkness, DungeonId.SwampPalace, DungeonId.SkullWoods,
        DungeonId.ThievesTown, DungeonId.IcePalace, DungeonId.MiseryMire, DungeonId.TurtleRock, DungeonId.GanonsTower,
    };

    /// <summary>Nach dem Lesen der ROM.</summary>
    public void Set(GbaPack rom, string language)
    {
        _names.Clear();
        for (int i = 0; i < s_order.Length; i++)
            if (rom.Title(405 + i, language) is { } name) _names[s_order[i]] = name;
        _ctx.Log($"Schriftzuege aus der ROM: {_names.Count}");
    }

    public void Show(string name)
    {
        _lines = name.Split('\n').Select(l => l.TrimEnd()).Where(l => l != "").ToArray();        // die Leerzeichen davor zaehlen als Zeit mit
        _wait = 1;
        _time = _shut = 0;
    }

    /// <summary>Jedes Bild.</summary>
    public void Frame()
    {
        _part.Shown = Dungeons || _lines != null;
        if (Game.Launch.Has("GBA_EINGANG") && Game.World.IsPlaying && !Game.World.IsIndoors && ++_outside == 40)       // Testschalter: durch diesen Eingang (hex) des Spiels
            Game.World.EnterEntrance((EntranceId)Convert.ToInt32(Game.Launch.Get("GBA_EINGANG"), 16));
        if (_lines == null) return;
        if (_wait > 0)
        {
            if (!Game.World.IsPlaying) return;
            if (_wait++ < 4) return;
            _wait = 0;
            Game.Texts.Show("[Window 02] ");
            return;
        }
        if (Game.Memory.main_module_index != 14) { if (_time > 0 || ++_shut > 8) _lines = null; return; }     // weggedrueckt, oder das Feld ging gar nicht auf
        // das Textfeld des Spiels ist sofort fertig: es zaehlt erst, wenn der letzte Buchstabe steht, dann kommt sein Abschlusston
        int last = Last;
        if (_time < last) Game.Memory.text_wait_countdown2 = Rest + 1;
        else if (_time == last) Game.Memory.text_wait_countdown2 = Rest;
        // die Zeilen sind ein Block, seine Mitte ist die Bildmitte; auf der HUD-Ebene bleibt er stehen, wenn Triforges Breitbild-Kamera wandert
        int from = 0, y = 112 - _lines.Length * Line / 2;
        foreach (string line in _lines)
        {
            int said = Math.Clamp(_time - from, 0, line.Length);
            if (said > 0 && _time - from == said && line[said - 1] != ' ') Game.Sound.PlayEffect(SoundEffect.TextLetter);
            string whole = line.Trim(), part = line[..said].TrimStart();
            if (part.Length > 0) Game.Graphics.DrawHud(Game.Texts.Picture(part, 0xFFFFFFFF), 0, 128 - Game.Texts.Picture(whole, 0xFFFFFFFF).Width / 2, y);
            from += line.Length + NewLine;
            y += Line;
        }
        if (_time <= last) _time++;
    }
}
