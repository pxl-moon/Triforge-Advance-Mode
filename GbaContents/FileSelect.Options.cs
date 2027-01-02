using Microsoft.Xna.Framework;
using Triforge.Api;
using Part = GbaContents.GbaRom.SelectPart;

namespace GbaContents;

/// <summary>
/// Die Optionen in der Spielstand-Auswahl des GBA (Europa 1072C, der Kasten 12460, die Schilder darin 12788): Rechts auf einem Spielstand oeffnet sie, hoch und runter wechselt zwischen
/// Textgeschwindigkeit und Helligkeit, links und rechts waehlt (drei Stufen im Kreis), A uebernimmt, B verwirft. Jeder Spielstand hat seine eigenen Werte (200B250 + 64 je Platz, Byte 24 und 25); Kopieren nimmt
/// sie mit. Die Helligkeit gilt auch fuer die Auswahl selbst, solange der Zeiger auf dem Spielstand steht (FBDC, Tafeln 138E58). Der Kasten faehrt in 16 Bildern von rechts herein und in 10 wieder hinaus.
/// Hier stehen die Werte in den Einstellungen der Mod; hat ein Spielstand keine eigenen, gelten die aus dem Menue.
/// </summary>
internal sealed partial class FileSelect
{
    private enum Stage { Shut, Coming, Open, Taken, Left }
    private const int In = 16, Out = 10, Text = 0, Light = 1, Usual = 1;
    private static readonly int[] s_from = { 32, 64, 96 }, s_to = { 64, 80, 104 };      // 1393CA und 1393BE: wo der Kasten losfaehrt und steht, je Spielstand

    private Stage _stage;
    private int _time, _row, _of;
    private readonly int[] _picked = new int[2];
    private int _running = -1, _bright = Usual;

    /// <summary>Gibt es gerade nichts anderes als die Optionen zu bedienen? Nach A wartet die Liste, bis der Kasten weg ist, nach B nicht.</summary>
    private bool Choosing => _stage is Stage.Coming or Stage.Open or Stage.Taken;
    /// <summary>Solange die Optionen offen sind, schweigt auf dem GBA die Musik.</summary>
    public bool Quiet => _mine && Choosing;

    private int Kept(int row, int slot) => slot is < 0 or > 2 ? -1 : Math.Clamp(ctx.Settings.Get((row == Text ? "FileText" : "FileLight") + (slot + 1), -1), -1, 2);
    private void Keep(int row, int slot, int value) { if (slot is >= 0 and < 3 && Kept(row, slot) != value) ctx.Settings.Set((row == Text ? "FileText" : "FileLight") + (slot + 1), value); }
    private PerFile Mine(int row) => new(() => Kept(row, _running), v => Keep(row, _running, v));

    private int Value(int row, int slot) => Kept(row, slot) is >= 0 and var own ? own : row == Light ? (int)colors.Base : pace.Usual;

    /// <summary>Jedes Bild: welcher Spielstand laeuft, wie hell die Auswahl ist und wo der Kasten steht.</summary>
    private void Follow()
    {
        var m = Game.Memory;
        int module = m.main_module_index;
        _running = On && _rom != null && module is >= 5 and not 20 && m.srm_var1 is 2 or 4 or 6 ? m.srm_var1 / 2 - 1 : -1;
        if (!_mine || _page != Page.List) _stage = Stage.Shut;
        else if (_stage != Stage.Shut)
        {
            _time++;
            if (_stage == Stage.Coming && _time == In + 3) (_stage, _time) = (Stage.Open, 0);
            if (_stage is Stage.Taken or Stage.Left && _time == Out + 3) _stage = Stage.Shut;
        }
        int slot = Math.Min(Cursor, 3);
        _bright = Choosing ? _picked[Light] : _page == Page.List && slot < 3 && Game.Ui.FileSelect.FileExists(slot + 1) ? Value(Light, slot) : Usual;
    }

    private void Open(int slot)
    {
        (_stage, _time, _of) = (Stage.Coming, 0, slot);
        for (int row = 0; row < 2; row++) _picked[row] = Value(row, slot);
        if (!sounds.Desk(0x3D) | !sounds.Desk(0x44)) Game.Memory.sound_effect_2 = 0x11;
        if (KlangTest.On) ctx.Log($"OPTIONEN auf, Spielstand {slot + 1}: Text {_picked[Text]}, Helligkeit {_picked[Light]}");
    }

    private void Choose(Buttons fresh)
    {
        if (_stage != Stage.Open) return;
        int step = (fresh & Buttons.Right) != 0 ? 1 : (fresh & Buttons.Left) != 0 ? 2 : 0;
        if ((fresh & Buttons.A) != 0)
        {
            for (int row = 0; row < 2; row++) if (_picked[row] != Value(row, _of)) Keep(row, _of, _picked[row]);
            if (!sounds.Desk(0x3E)) Game.Memory.sound_effect_1 = 0x2C;
            Shut(Stage.Taken);
        }
        else if ((fresh & Buttons.B) != 0) Shut(Stage.Left);
        else if ((fresh & (Buttons.Up | Buttons.Down)) != 0) { _row ^= 1; Tick(); }
        else if (step != 0) { _picked[_row] = (_picked[_row] + step) % 3; Tick(); }
    }

    private void Shut(Stage how)
    {
        (_stage, _time) = (how, 0);
        if (!sounds.Desk(0x44)) Game.Memory.sound_effect_2 = 0x12;
        if (KlangTest.On) ctx.Log($"OPTIONEN zu ({how}), Spielstand {_of + 1}: Text {Value(Text, _of)}, Helligkeit {Value(Light, _of)}");
    }

    private void Tick() { if (!sounds.Desk(0x3D)) Game.Memory.sound_effect_2 = 0x20; }

    // ---------------------------------------------------------------- das Bild

    private void PaintOptions(int x, int y, int wide)
    {
        int gone = Math.Max(_time - 2, 0), from = wide + 15, left = x + 88, top = s_to[_of], start = s_from[_of];
        if (_stage == Stage.Coming) { if (gone == 0) return; (left, top) = (from + (left - from) * gone / In, start + (top - start) * gone / In); }
        else if (_stage != Stage.Open) (left, top) = (left + (from - left) * Math.Min(gone, Out) / Out, top + (start - top) * Math.Min(gone, Out) / Out);
        Put(Cached($"Optionen{_row}{_picked[Text]}{_picked[Light]}", Box), left - 8, y + top - 40);
        if (_stage != Stage.Open || _time < 1) return;
        // der Pfeil und die Taste A darunter, die alle 24 Bilder gedrueckt wird
        Put(Piece(236, 32, 8, 8), left + 119, y + top + 18);
        Put(Piece(228, 32, 16, 8), left + 119, y + top + ((_time + 4) % 48 < 24 ? 6 : 8));
        Put(Piece(224, 16, 16, 8), left + 120, y + top - 11);
    }

    private ModImage Box()
    {
        const int wide = 128, high = 83;
        var to = new uint[wide * high];
        void Lay(int x, int y, int tile, int w, int h, int colors, bool turned = false, bool upside = false) => this.Lay(to, wide, x + 8, y + 40, tile, w, h, colors, turned, upside);
        // in der Ordnung des GBA von hinten nach vorn: der Strich in der Mitte, die Flaeche, oben und unten, die Seiten, die Woerter
        for (int i = 0; i < 7; i++) Lay(16 * i, 0, 184, 16, 16, 6);
        for (int i = 0; i < 7; i++) { Lay(16 * i, 3, 164, 16, 32, 9, false, true); Lay(16 * i, -32, 164, 16, 32, 9); }
        for (int i = 0; i < 4; i++) { Lay(32 * i, 35, 152, i < 3 ? 32 : 16, 8, 9, false, true); Lay(32 * i, -40, 152, i < 3 ? 32 : 16, 8, 9); }
        for (int side = 0; side < 2; side++)
        {
            int x = side == 0 ? -8 : 112;
            Lay(x, 7, 147, 8, 32, 9, side == 1, true); Lay(x, -4 - side, 188, 8, 16, 9, side == 1); Lay(x, -36, 147, 8, 32, 9, side == 1);
        }
        for (int row = 0; row < 2; row++)
        {
            for (int i = 0; i < 4; i++) Lay(32 * i, row == Text ? -32 : 2, (row == Text ? 384 : 448) + 8 * i, i < 3 ? 32 : 16, 16, row == _row ? 10 : 1);
            for (int i = 0; i < 3; i++) Lay(4 + 36 * i, row == Text ? -17 : 18, (row == Text ? 416 : 480) + 8 * i, 32, 16, _picked[row] == i ? 9 : 1);
        }
        return new ModImage(wide, high, to);
    }

    // die drei Helligkeiten: dunkel und hell stehen als Tafel in der ROM, normal laesst die Farben, wie sie sind
    private int Lit5(int n) => _bright == Usual || _lights == null ? n & 31 : _lights[(_bright == 0 ? 0 : 32) + (n & 31)] & 31;
}
