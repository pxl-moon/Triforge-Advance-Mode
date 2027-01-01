using System.Reflection;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Das Textfeld an den Stellen des GBA: unten (Zeilen 94 bis 153 von 160), und weiter oben (54 bis 113), wenn Link in der unteren Haelfte des Bildes steht.
/// Im Bild des GBA auch in seiner Groesse. Das Feld selbst, Rahmen und Schrift bleiben die des Spiels.
/// Ist das Bild breiter als 4:3, steht das obere Feld genau in der Mitte des Bildschirms: das Spiel hat es eine Kachel zu weit rechts und zu hoch, und dort sieht man es.
/// </summary>
internal sealed class Textbox
{
    // Top und Bottom: die zwei Plaetze des Spiels. Away: der Teil der Textebene, den das Spiel nie zeigt; von dort wird das Feld in der Groesse des GBA gezeichnet
    private const ushort Top = 0x6125, Bottom = 0x6244, Middle = 0x6144, MiddleTall = 0x6164, Away = 0x6C44, Blank = 0x387F;
    private const int Columns = 24, Rows = 8, Wide = Columns * 8, High = Rows * 8, Left = 32, Upper = 52, Lower = 92;
    internal const int Letters = 0x7000;           // die Kacheln der Anzeige im Bildspeicher

    // Nicht Teil der Mod-Schnittstelle: fehlt der Zugriff nach einem Update, bleibt das Feld in der Groesse des Spiels
    private static readonly Assembly s_game = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Triforge.Game");
    private static object Field(Type type, object of, string name) => type?.GetField(name, BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(of);
    internal static ushort[] Screen => Field(s_game?.GetType("Triforge.ZeldaGame.ZeldaRtl"), null, "Env") is { } env ? Field(env.GetType(), env, "vram") as ushort[] : null;

    private readonly ModContext _ctx;
    private readonly ModHudPart _part;
    private readonly ushort[] _last = new ushort[Columns * Rows * 9];
    private ModImage _picture;
    private bool _low;

    internal const string Place = "GbaContents.Textbox:C0,T73";

    public Textbox(ModContext ctx)
    {
        _ctx = ctx;
        _part = Game.Ui.Hud.AddPart("GbaContents.Textbox", Say.Two("Textfeld", "Text box"), Left, Upper, Wide, Lower - Upper + High);
    }

    /// <summary>Der Schalter im Menue: das obere Feld in die Mitte, sobald das Bild breiter ist als 4:3.</summary>
    public bool Centered { get => _ctx.Settings.Get("TextCenter", true); set => _ctx.Settings.Set("TextCenter", value); }
    private ushort Above => !Centered || !Hud.IsWide ? Top : Game.Graphics.View.Current.Taller ? MiddleTall : Middle;

    /// <summary>Jedes Bild. <paramref name="whole"/>: das Bild ist genau der Bildschirm des GBA.</summary>
    public void Frame(bool whole, bool palace)
    {
        var m = Game.Memory;
        bool open = m.main_module_index == 14 && m.submodule_index == 2 && (whole || palace || Above != Top);
        if (open && m.text_render_state < 2 && m.text_incremental_state == 0 && m.text_msgbox_topleft is Top or Bottom) Put(whole, palace);
        _part.Shown = open && m.text_msgbox_topleft == Away;
        if (_part.Shown) Draw(); else _picture = null;
    }

    private void Put(bool whole, bool palace)
    {
        var m = Game.Memory;
        if (!whole && !palace) { if (m.text_msgbox_topleft == Top) m.text_msgbox_topleft = Above; return; }
        int up = m.BG2VOFS_copy2;
        bool usual = m.text_msgbox_topleft == ((ushort)(m.link_y_coord - up) < 120 ? Bottom : Top);       // sonst verlangt der Text selbst seinen Platz
        // wo Link auf dem GBA stuende: die Mitte des Bildes folgt ihm bis an den Rand
        int middle = Math.Clamp(m.link_y_coord + 1, up + 80, up + 224 - 1 - 80);
        _low = usual ? m.link_y_coord - (middle - 80) < 92 : m.text_msgbox_topleft == Bottom;
        if (!whole || Screen is not { } screen) { m.text_msgbox_topleft = _low ? Bottom : Above; return; }
        for (int i = 0; i < Rows * 32; i++) screen[Away - 4 + i] = Blank;
        m.text_msgbox_topleft = Away;
        if (Game.Launch.Has("GBA_STORY")) _ctx.Log($"Textfeld {(_low ? "unten" : "oben")}, Link {m.link_y_coord - up} im Bild");
    }

    private void Draw()
    {
        var screen = Screen;
        if (screen == null) return;
        // jede Kachel: ihr Eintrag und ihre acht Zeilen
        bool changed = _picture == null, any = false;
        for (int c = 0, n = 0; c < Columns * Rows; c++)
        {
            ushort tile = screen[Away + c / Columns * 32 + c % Columns];
            any |= tile != Blank;
            for (int i = 0; i < 9; i++, n++)
            {
                ushort v = i == 0 ? tile : screen[Letters + (tile & 0x3FF) * 8 + i - 1];
                if (_last[n] != v) { _last[n] = v; changed = true; }
            }
        }
        if (!any) return;
        if (changed)
        {
            var picture = new uint[Wide * High];
            for (int c = 0; c < Columns * Rows; c++)
            {
                int tile = _last[c * 9];
                for (int y = 0; y < 8; y++)
                {
                    int bits = _last[c * 9 + 1 + ((tile & 0x8000) != 0 ? 7 - y : y)];
                    for (int x = 0; x < 8; x++)
                    {
                        int at = (tile & 0x4000) != 0 ? x : 7 - x, color = bits >> at & 1 | (bits >> at + 8 & 1) << 1;
                        if (color != 0) picture[(c / Columns * 8 + y) * Wide + c % Columns * 8 + x] = Color(Game.Memory.Get_main_palette_buffer((tile >> 10 & 7) * 4 + color));
                    }
                }
            }
            _picture = new ModImage(Wide, High, picture);
        }
        Game.Graphics.DrawHud(_picture, 0, Left, _low ? Lower : Upper);
    }

    internal static uint Color(int v)
    {
        uint Up(int n) => (uint)((n & 31) << 3 | (n & 31) >> 2);
        return 0xFF000000 | Up(v >> 10) << 16 | Up(v >> 5) << 8 | Up(v);
    }

    /// <summary>Testlauf: alle Eintraege der Bilderliste mit dieser Kachel.</summary>
    internal static string Pieces(int tile)
    {
        var ram = Enumerable.Range(0, 0xA00).Select(i => Game.Memory.Byte(i)).ToArray();
        return string.Join(" ", Enumerable.Range(0, 128).Where(i => ram[0x800 + i * 4 + 2] == tile).Select(i => $"{i}:{ram[0x800 + i * 4]},{ram[0x800 + i * 4 + 1]}/{ram[0x800 + i * 4 + 3]:X}"));
    }

    /// <summary>Testlauf: ein Gegenstand auf L, R oder X.</summary>
    internal static void Carry(int slot, byte item)
    {
        if (Field(s_game?.GetType("Triforge.ZeldaGame.Ram"), null, "g_ram") is not byte[] ram) return;
        ram[1612] |= 2;
        ram[slot] = item;
    }

    /// <summary>Welchen Gegenstand L, R oder X tragen (Triforges zusaetzliche Knoepfe).</summary>
    internal static bool Carries(InputArgs e, int item)
    {
        var pressed = e.Pressed;
        // hat der Gegenstand auf X eine eigene Taste (Bit 4096), ist X nur die Karte
        if (((int)pressed & 4096) != 0) pressed |= Buttons.X; else if ((e.MapButton & Buttons.X) != 0) pressed &= ~Buttons.X;
        if (Field(s_game?.GetType("Triforge.ZeldaGame.Ram"), null, "g_ram") is not byte[] ram) return false;
        if ((ram[1612] & 2) == 0) return false;
        return (pressed & Buttons.X) != 0 && ram[1622] == item || (pressed & Buttons.L) != 0 && ram[1623] == item || (pressed & Buttons.R) != 0 && ram[1624] == item;
    }
}
