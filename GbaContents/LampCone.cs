using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Der dunkle Raum E9 wie auf dem GBA: eine schwarze Ebene mit einem gerasterten Loch im Schein der Lampe, Karte und Kacheln aus der ROM. Sie deckt
/// Boden, Waende, Gegner und alles Uebrige ab, nur Link steht darueber. Brennen Fackeln, wird sie durchsichtig (Torches.Light); der Kegel bleibt. Mit Triforges HD-Licht zeigt das Spiel stattdessen seinen eigenen weichen Kegel.
/// </summary>
internal sealed class LampCone(GbaCamera camera)
{
    internal const int Size = 96;                                   // der Kegel
    private const int Around = 512, Box = 176, Before = 80;         // so weit reicht das Schwarz; das Feld um Link, 80 Punkte vor ihm beginnend
    private const int InFront = 0x3000, Usual = 0x2000;
    // wo der Kegel zu Link steht: aus den Tabellen und der Rechnung der ROM (Europa 154E9A bis 154EB9, 8B80C), nach Blickrichtung hoch, runter, links, rechts
    private static readonly (int X, int Y)[] s_at = { (-40, -56), (-40, -18), (-60, -34), (-18, -34) };

    // so weit darf seine Ecke im Bild des GBA (240 x 160) wandern: am Bildrand bleibt der Kegel stehen, statt abgeschnitten zu werden (8B80C, Tabellen 154EB2 und 154EBA).
    // hoch und runter gilt das senkrecht, links und rechts waagerecht
    private static readonly (int From, int To)[] s_stays = { (16, 144), (-304, 80), (2, 162), (0, 160) };

    private byte[] _cones;
    private ModImage _around;
    private readonly Dictionary<int, ModImage> _fields = new();   // das Feld um Link, je Bild von ihm
    private bool _raised;
    private int _first = -1;
    private const int LinksPieces = 12;

    /// <summary>Liegt dieser Punkt (im Bild des Spiels) gerade im Schein der Lampe?</summary>
    public bool Lights(int x, int y)
    {
        var m = Game.Memory;
        if (_cones == null || m.link_item_torch == 0) return false;
        int way = m.link_direction_facing >> 1 & 3;
        var (atX, atY) = At(way);
        x -= Game.Link.X - m.BG2HOFS_copy2 + atX; y -= Game.Link.Y - m.BG2VOFS_copy2 + atY;
        return x >= 0 && y >= 0 && x < Size && y < Size && _cones[(way * Size + y) * Size + x] == 0;
    }

    /// <summary>Ist die schwarze Ebene gerade zu sehen? Neben dem Raum ist dann auch alles schwarz.</summary>
    public static bool Shown { get; private set; }

    /// <summary>Zeigt Triforge den Kegel selbst (Lichteffekt an)?</summary>
    public static bool ByGame => PictureSettings.Lights;

    public void Set(byte[] cones)
    {
        _cones = cones; _fields.Clear();
        const int wide = Box + 2 * Around;
        var picture = new uint[wide * wide];
        Array.Fill(picture, 0xFF000000u);
        for (int y = 0; y < Box; y++) Array.Clear(picture, (y + Around) * wide + Around, Box);
        _around = new ModImage(wide, wide, picture);
    }

    /// <summary>Jedes Bild; dark: Link ist in einem dunklen Raum, den die Mod selbst verdunkelt. light: so viele Sechzehntel scheinen hindurch.</summary>
    // first: ab diesem Platz der Bilderliste stehen Links zwoelf Teile (-1: er wird, wie im Raum E9, an seinem Vorrang erkannt); hole: mit dem Kegel
    public void Frame(bool dark, int light, int first = -1, bool hole = true)
    {
        _first = first;
        var m = Game.Memory;
        int module = (int)m.main_module_index;
        Shown = dark && _cones != null && !(module == 14 && m.submodule_index is 3 or 7);          // 3 und 7: Karten
        if (Shown)
        {
            // die Ebene liegt vor allem, was das Spiel zeichnet; Link bleibt darin ausgespart
            // (DrawScreenInFront: vor jedem Mod-Bild, egal wo dessen Fuss steht; springende Gegner stehen mit ihrem Schatten weiter unten)
            int x = Game.Link.X - Before - m.BG2HOFS_copy2, y = Game.Link.Y - Before - m.BG2VOFS_copy2;
            var field = Field(m.link_item_torch == 0 || !hole ? 4 : m.link_direction_facing >> 1 & 3, x, y);
            if (light == 0)
            {
                Game.Graphics.DrawScreenInFront(_around, x - Around, y - Around);
                Game.Graphics.DrawScreenInFront(field, x, y);
            }
            else if (light < 16)                                     // halb durchsichtig zeichnet Triforge nur mit einem Stil
            {
                var style = new PictureStyle { Opacity = (16 - light) / 16.0, Priority = 3, InFront = true, FootY = 4096 };
                Game.Graphics.DrawScreen(_around, 0, x - Around, y - Around, style);
                Game.Graphics.DrawScreen(field, 0, x, y, style);
            }
        }
        // daran ist Link in der Bilderliste zu erkennen: nur er steht ganz vorn
        if (dark && first < 0 && m.oam_priority_value == Usual) { m.oam_priority_value = InFront; _raised = true; }
        else if ((!dark || first >= 0) && _raised) { if (m.oam_priority_value == InFront) m.oam_priority_value = Usual; _raised = false; _fields.Clear(); }
    }

    // wo der Kegel zu Link steht. Gerechnet wird mit dem Bild des GBA, auch wenn das eigene groesser ist: dann steht er im Raum an derselben Stelle
    private (int X, int Y) At(int way)
    {
        var m = Game.Memory;
        var (x, y) = s_at[way];
        var (from, to) = s_stays[way];
        int inX = Game.Link.X - m.BG2HOFS_copy2 - 8, inY = Game.Link.Y - camera.Top + 1;
        if (way < 2) y = Math.Clamp(inY + y, from, to) - inY; else x = Math.Clamp(inX + x, from, to) - inX;
        return (Math.Clamp(x, -Before, Box - Before - Size), Math.Clamp(y, -Before, Box - Before - Size));
    }

    // das Feld um Link: schwarz bis auf den Kegel (way 4: ohne Lampe, kein Kegel) und Links eigene Bildpunkte. left, top: seine Ecke im Bild
    private ModImage Field(int way, int left, int top)
    {
        var m = Game.Memory;
        var pieces = new List<(int X, int Y, int Size, int Flags, uint[] Own)>();
        var key = new HashCode();
        for (int i = 0; i < 128; i++)
        {
            int at = 0x800 + i * 4, flags = m.Byte(at + 3), up = m.Byte(at + 1), more = m.Byte(0xA20 + i);
            if ((_first < 0 ? (flags & 0x30) != 0x30 : i < _first || i >= _first + LinksPieces) || up == 240) continue;
            int px = m.Byte(at) - ((more & 1) << 8) - left, py = (up >= 240 ? up - 256 : up) - top, size = (more & 2) != 0 ? 16 : 8;
            if (px <= -size || py <= -size || px >= Box || py >= Box) continue;
            var own = Game.Graphics.SpriteChars(m.Byte(at + 2) | (flags & 1) << 8, size, flags >> 1 & 7, false).GetPixels();
            pieces.Add((px, py, size, flags, own));
            key.Add((px, py, flags >> 6)); foreach (uint c in own) key.Add(c >> 24);
        }
        var (atX, atY) = way < 4 ? At(way) : default;
        key.Add((way, atX, atY));
        int name = key.ToHashCode();
        if (_fields.TryGetValue(name, out var ready)) return ready;
        if (_fields.Count > 200) _fields.Clear();
        var picture = new uint[Box * Box];
        Array.Fill(picture, 0xFF000000u);
        if (way < 4)
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    if (_cones[(way * Size + y) * Size + x] == 0) picture[(y + Before + atY) * Box + x + Before + atX] = 0;
        foreach (var p in pieces)
        {
            for (int i = 0; i < p.Own.Length; i++)
            {
                if (p.Own[i] >> 24 == 0) continue;
                int x = i % p.Size, y = i / p.Size;
                if ((p.Flags & 0x40) != 0) x = p.Size - 1 - x;
                if ((p.Flags & 0x80) != 0) y = p.Size - 1 - y;
                x += p.X; y += p.Y;
                if (x >= 0 && y >= 0 && x < Box && y < Box) picture[y * Box + x] = 0;
            }
        }
        return _fields[name] = new ModImage(Box, Box, picture);
    }
}
