using System.Reflection;

namespace GbaContents;

/// <summary>
/// Das fertige Bild des Spiels, nachdem es Bilderliste und Farben uebertragen hat und bevor es gezeichnet wird. Was hier geaendert wird, gilt fuer genau dieses eine Bild, das Spiel selbst
/// merkt nichts davon. Triforges Schnittstelle hat dafuer keinen Weg; fehlt das Innere nach einem Update, sind die Felder null und die Teile, die es brauchen, bleiben aus.
/// </summary>
internal static class Ppu
{
    private const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly PropertyInfo s_env = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Triforge.Game")?.GetType("Triforge.ZeldaGame.Nmi")?.GetProperty("Env", All);
    private static object s_last;
    private static FieldInfo s_ppu;

    /// <summary>Die Bilderliste: je Eintrag zwei Worte (X und Y, Kachel und Merkmale), dahinter ab 100h die Zusatzbits.</summary>
    public static ushort[] Oam { get { Find(); return s_oam; } }
    public static ushort[] Colors { get { Find(); return s_colors; } }

    /// <summary>Der Bildspeicher (Worte): die Kacheln der Hintergruende ab 2000h, je 16 Worte.</summary>
    public static ushort[] Video { get { Find(); return s_video; } }
    private static ushort[] s_oam, s_colors, s_video;

    /// <summary>Die Werte der Karten-Ebene (Mode 7): a, b, c, d, Mitte X, Mitte Y, Versatz X, Versatz Y.</summary>
    public static Array Plane { get { Find(); return s_plane; } }
    private static Array s_plane;

    private static void Find()
    {
        object env = s_env?.GetValue(null);
        if (env == null) return;
        s_ppu ??= env.GetType().GetField("ppu", All);
        object ppu = s_ppu?.GetValue(env);
        if (ppu == null || ReferenceEquals(ppu, s_last)) return;
        s_last = ppu;
        s_video = env.GetType().GetField("vram", All)?.GetValue(env) as ushort[];
        s_oam = ppu.GetType().GetField("oam", All)?.GetValue(ppu) as ushort[];
        s_plane = ppu.GetType().GetField("m7matrix", All)?.GetValue(ppu) as Array;
        s_colors = ppu.GetType().GetField("cgram", All)?.GetValue(ppu) as ushort[];
    }

    internal readonly record struct Piece(int Index, int X, int Y, int Tile, int Flags, int Size);

    /// <summary>Die sichtbaren Eintraege; X und Y im Bild, Kachel mit der zweiten Seite.</summary>
    public static IEnumerable<Piece> Pieces(int from = 0, int to = 128)
    {
        if (Oam is not { } oam) yield break;
        for (int i = from; i < to; i++)
        {
            int at = oam[i * 2], what = oam[i * 2 + 1], more = oam[0x100 + i / 8] >> (i & 7) * 2, y = at >> 8;
            if (y == 240) continue;
            yield return new Piece(i, (at & 255) - ((more & 1) << 8), y > 240 ? y - 256 : y, what & 0x1FF, what >> 8, (more & 2) != 0 ? 16 : 8);
        }
    }

    public static void Hide(Piece p) => Oam[p.Index * 2] = (ushort)(Oam[p.Index * 2] & 255 | 240 << 8);
    public static void Tile(Piece p, int tile) => Oam[p.Index * 2 + 1] = (ushort)(Oam[p.Index * 2 + 1] & 0xFF00 | tile & 255);
    public static void Move(Piece p, int right)
    {
        int x = p.X + right;
        if (x <= -p.Size || x >= 256) { Hide(p); return; }          // neben dem Bild
        Oam[p.Index * 2] = (ushort)(Oam[p.Index * 2] & 0xFF00 | x & 255);
        int at = 0x100 + p.Index / 8, bit = 1 << (p.Index & 7) * 2;
        Oam[at] = (ushort)(x < 0 ? Oam[at] | bit : Oam[at] & ~bit);
    }
    public static void Row(Piece p, int row) => Oam[p.Index * 2 + 1] = (ushort)(Oam[p.Index * 2 + 1] & 0xF1FF | row << 9);

    /// <summary>Ein Teil eines Bildes mit den Farben, die gerade gelten.</summary>
    public static Triforge.Api.ModImage Picture(Piece p) => Triforge.Api.Game.Graphics.SpriteChars(p.Tile, p.Size, p.Flags >> 1 & 7, false);
}
