using System.Collections;
using System.Reflection;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die Namenseingabe des GBA (Europa 4A314C): 13 mal 5 Zeichen auf zwei Seiten, darunter ABC, abc, zurueck und Ende. L, R oder SELECT wechseln die Seite, START springt auf Ende, B loescht das letzte
/// Zeichen; gehaltene Richtungen wiederholen nach 28 Bildern alle 8. Ende ohne Namen geht zurueck zur Auswahl. Geschrieben wird der Name vom Spiel: Hier wird nur sein eigener Cursor auf das Feld mit
/// demselben Zeichen gestellt und A gedrueckt (SelectFile.NameFile_DoTheNaming), am Ende START.
/// </summary>
internal sealed class NameEntry(ModContext ctx)
{
    private const int Across = 13, Down = 5, Long = 6, First = 28, Next = 8;
    private static readonly int[] s_under = { 1, 4, 8, 10 };                            // ueber welcher Spalte die vier Knoepfe stehen (2016D62 nach dem Wechsel)
    private const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    public int Column { get; private set; }
    public int Row { get; private set; }
    public int Key { get; private set; }
    public bool Small { get; private set; }
    public string Written { get; private set; } = "";

    /// <summary>Was in einem Feld steht, sagt die Karte der ROM.</summary>
    public Func<bool, int, int, char> Board { get; set; }

    private Dictionary<char, (int Row, int Column)> _cells;
    private readonly Queue<(int At, char Letter)> _typing = new();
    private bool _pressed, _ends;
    private int _held;
    private Buttons _way;

    /// <summary>Hat Triforge die Namenseingabe mit Buchstaben? Mit einer japanischen oder chinesischen ROM hat es eine andere.</summary>
    public bool Ready => Cells.Count > 20;
    public bool Knows(char c) => Cells.ContainsKey(c);

    // welches Zeichen in welchem Feld des SNES-Spiels steht
    private Dictionary<char, (int Row, int Column)> Cells
    {
        get
        {
            if (_cells != null) return _cells;
            _cells = new();
            try
            {
                var game = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "Triforge.Game");
                Type T(string name) => game.GetType("Triforge.ZeldaGame." + name);
                if (T("SelectFile+Japanese")?.GetProperty("On", All)?.GetValue(null) is true) return _cells;
                object grid = T("SelectFile+NameFileRom").GetField("Usa", All).GetValue(null), script = T("NameLanguages+NameScript").GetProperty("Current", All).GetValue(null);
                var bytes = (byte[])grid.GetType().GetProperty("Bytes", All).GetValue(grid);
                int start = (int)grid.GetType().GetField("RowStart", All).GetValue(grid);
                var tiles = new Dictionary<int, char>();
                foreach (DictionaryEntry one in (IDictionary)script.GetType().GetMethod("TileOfLetter", All).Invoke(script, null))
                    if (one.Key is string { Length: 1 } letter) tiles.TryAdd(Convert.ToInt32(one.Value), letter[0]);
                Dictionary<char, (int, int)> Read(Func<int, int> tile)
                {
                    var found = new Dictionary<char, (int, int)>();
                    for (int row = 0; row < 4; row++)
                        for (int column = 0; column < 32; column++)
                        {
                            int at = (bytes[start + 2 * row] | bytes[start + 2 * row + 1] << 8) + column;
                            if (at < bytes.Length && tiles.TryGetValue(tile(bytes[at]), out char letter)) found.TryAdd(letter, (row, column));
                        }
                    return found;
                }
                // je nach Fassung der ROM steht im Feld die Kachel selbst oder ihre Nummer ohne die Luecken zwischen den Zeilen
                var (direct, wide) = (Read(c => c), Read(c => (c & 0xF0) * 2 + (c & 15)));
                _cells = direct.Count > wide.Count ? direct : wide;
            }
            catch (Exception e) { ctx.Log("Namenseingabe: " + (e.InnerException ?? e).Message); }
            if (KlangTest.On) ctx.Log("NAMENSFELD kennt " + string.Concat(_cells.Keys.Order()));
            return _cells;
        }
    }

    public void Begin() { (Column, Row, Key, Small, Written, _pressed, _ends, _held, _way) = (0, 0, 0, false, "", false, false, 0, 0); _typing.Clear(); }

    /// <summary>Was schon dasteht, wenn das Bild erst mitten in der Eingabe angeht: weg damit, sonst bliebe es hinter dem neuen Namen stehen.</summary>
    public void Wipe(int at) { if (Knows(' ')) _typing.Enqueue((at, ' ')); }

    public void Read(InputArgs e, Buttons held, Buttons fresh)
    {
        e.Held = Buttons.None;
        if (_pressed) { _pressed = false; return; }                                     // zwischen zwei Druecken eine Pause
        if (_typing.TryDequeue(out var next)) { Press(e, next.At, next.Letter); return; }
        if (_ends) { _ends = false; e.Held = Buttons.Start; return; }
        var way = held & (Buttons.Up | Buttons.Down | Buttons.Left | Buttons.Right);
        if (way != _way) (_way, _held) = (way, 0);
        if (way != 0 && (_held == 0 || _held > First && (_held - First - 1) % Next == 0)) Move(way);
        _held++;
        if ((fresh & (Buttons.L | Buttons.R | Buttons.Select)) != 0) { Small = !Small; Tick(); }
        if ((fresh & Buttons.Start) != 0) { (Row, Key) = (Down, 3); Tick(); }
        else if ((fresh & Buttons.A) != 0) Choose();
        else if ((fresh & Buttons.B) != 0) Back();
    }

    private static void Tick() => Game.Memory.sound_effect_2 = 0x20;
    private static void Refuse() => Game.Memory.sound_effect_1 = 0x3C;

    private void Move(Buttons way)
    {
        Tick();
        if ((way & (Buttons.Up | Buttons.Down)) != 0)
        {
            int to = (Row + ((way & Buttons.Down) != 0 ? 1 : Down)) % (Down + 1);
            if (to == Down) Key = Column < 3 ? 0 : Column < 6 ? 1 : Column < 9 ? 2 : 3;
            else if (Row == Down) Column = s_under[Key];
            Row = to;
        }
        else if (Row == Down) Key = Key + ((way & Buttons.Right) != 0 ? 1 : 3) & 3;
        else Column = (Column + ((way & Buttons.Right) != 0 ? 1 : Across - 1)) % Across;
    }

    private void Choose()
    {
        if (Row == Down)
        {
            switch (Key)
            {
                case 0 or 1: Small = Key == 1; Tick(); break;
                case 2: Back(); break;
                default:
                    if (Written.Trim() != "") { _ends = true; if (KlangTest.On) ctx.Log($"NAME fertig: {Written}"); }
                    else
                    {
                        // nichts geschrieben: wie auf dem GBA zurueck, ohne dass ein Spielstand entsteht. srm_var1 nennt noch den zuletzt gespielten; beim Verlassen von Modul 4 haelt Triforge den
                        // fuer neu angelegt und beginnt dessen Optionen und die Daten aller Mods leer (GameFileWatch.Watch, ModHooks.AfterFrame). Mit 0 ist es keiner
                        if (Inner.Method("SelectFile", "ReturnToFileSelect", 0) == null) break;
                        Game.Memory.srm_var1 = 0;
                        Inner.Method("SelectFile", "ReturnToFileSelect", 0).Invoke(null, null);
                        Game.Memory.irq_flag = 255;
                    }
                    break;
            }
            return;
        }
        char c = Board(Small, Column, Row);
        if (Written.Length >= Long || !Knows(c)) { Refuse(); return; }
        _typing.Enqueue((Written.Length, c));
        Written += c;
    }

    private void Back()
    {
        if (Written == "") return;
        if (!Knows(' ')) { Refuse(); return; }
        Written = Written[..^1];
        _typing.Enqueue((Written.Length, ' '));
    }

    private void Press(InputArgs e, int at, char letter)
    {
        var m = Game.Memory;
        (m.selectfile_var5, m.selectfile_var3) = ((byte)Cells[letter].Row, (byte)Cells[letter].Column);
        (m.selectfile_var4, m.selectfile_var9, m.selectfile_var11) = ((byte)at, 0, 0);
        e.Held = Buttons.A;
        _pressed = true;
    }
}
