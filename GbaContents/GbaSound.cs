namespace GbaContents;

/// <summary>
/// Erzeugt Toene der GBA-Fassung aus der ROM des Spielers. Ihr Tontreiber (Europa 12B714 bis 12E900) ist zu eigen, um sein Format
/// nachzubauen; stattdessen laeuft er hier selbst: ein kleiner Rechenkern fuehrt genau diese Routinen aus, und wir nehmen auf, was er
/// in die Ausgabe schreibt. Vom uebrigen Spiel laeuft nichts.
/// </summary>
internal sealed partial class GbaSound
{
    public const int Rate = 16777216 / 1596;        // Zeitgeber 0 des Treibers: F9C4
    private const int PerFrame = 0xB0;              // so viele Werte gibt er je Bild aus
    private const uint Back = 0x01000000;           // dorthin kehrt eine aufgerufene Routine zurueck

    private readonly byte[] _rom, _ewram = new byte[0x40000], _iwram = new byte[0x8000], _io = new byte[0x400];
    private readonly uint[] _r = new uint[16];
    private readonly Chip _chip = new();
    private bool _n, _z, _c, _v, _thumb;
    private bool _sounding;
    private int _fineness = Oversample;

    private GbaSound(byte[] rom) => _rom = rom;

    public enum Kind { Effect, Ambient, Music }

    /// <summary>Musik feiner als im doppelten Takt des Mischers zu rechnen, hoert man nicht mehr, die Dateien waeren aber doppelt so gross.</summary>
    public const int MusicFineness = 2;
    public const double FrameSeconds = (double)PerFrame / Rate;
    private const int Turn = 0x105;                 // hier zaehlt der Treiber, welche der drei Fassungen dran ist

    /// <summary>Ein Ton, ein Dauerton oder ein Musikstueck (Nummer der ROM), stereo, 16 Bit. Ein Ton endet, sobald es eine Sekunde still bleibt.</summary>
    /// <remarks>Manche Toene wechseln reihum zwischen drei Fassungen (Links Stimme): <paramref name="turn"/> 0 bis 2 waehlt eine.</remarks>
    public static short[] Render(byte[] rom, int number, Kind kind, int frames, int turn = 0, int fineness = Oversample)
    {
        var me = new GbaSound(rom) { _fineness = fineness };
        uint shift = Shift(rom);
        if (kind == Kind.Effect) number = Own(rom, number);
        me.Call(0x12AEA8 - shift);
        var all = new List<short>();
        int silent = 0;
        for (int f = 0; f < frames; f++)
        {
            if (kind == Kind.Ambient) me.Call(0x12B540 - shift, 1, (uint)number, 0);
            else if (f == 0) { me._iwram[Turn] = (byte)turn; me.Call((kind == Kind.Music ? 0x12B08Cu : 0x12B36Cu) - shift, (uint)number, 0); }
            me.Step(shift);
            me.Capture(all, kind == Kind.Music ? 18 : 48);
            silent = me._sounding ? 0 : silent + 1;
            if (kind != Kind.Ambient && silent > (kind == Kind.Effect ? 60 : 240)) break;
        }
        return kind == Kind.Effect ? Trim(all.ToArray()) : all.ToArray();
    }

    /// <summary>Die Stille am Ende weg.</summary>
    public static short[] Trim(short[] all)
    {
        int end = all.Length;
        while (end > 2 && all[end - 1] == 0 && all[end - 2] == 0) end -= 2;
        return all[..end];
    }

    // der Treiber ist in allen Fassungen derselbe, nur ein Stueck verschoben (Kennung der ROM: AZLP, AZLE, AZLJ)
    private static uint Shift(byte[] rom) => rom[0xAF] switch { (byte)'E' => 0x1048, (byte)'J' => 0x64, _ => 0u };

    /// <summary>Je Toneffekt sein Eintrag: Musikstueck des Treibers (0 bis 15), Gruppe (16 bis 23), Merker fuer Vorrang, Richtung und Reihum-Fassungen.</summary>
    public static uint[] Groups(byte[] rom)
    {
        int table = (int)(BitConverter.ToUInt32(rom, (int)(0x12B3D4 - Shift(rom))) & 0x1FFFFFF);
        return Enumerable.Range(0, 0x80).Select(n => BitConverter.ToUInt32(rom, table + 4 * Own(rom, n))).ToArray();
    }

    // Die Mod zaehlt die Toneffekte wie die Fassungen aus Europa und Japan. In der aus den USA stehen zwei Toene (78, 79) weiter vorn, alles dazwischen rueckt nach
    private static int Own(byte[] rom, int number) => rom[0xAF] != 'E' ? number : number switch { 0x78 => 0x57, 0x79 => 0x60, >= 0x57 and <= 0x5E => number + 1, >= 0x5F and <= 0x77 => number + 2, _ => number };

    private void Step(uint shift) { Call(0x12AEC4 - shift); Call(0x12B7EC - shift); Call(0x12B7E0 - shift); }

    /// <summary>Als WAV-Datei schreiben.</summary>
    public static void Save(string path, short[] sound, int rate = Rate * Oversample)
    {
        using var w = new BinaryWriter(File.Create(path));
        w.Write("RIFF"u8); w.Write(36 + sound.Length * 2); w.Write("WAVEfmt "u8); w.Write(16);
        w.Write((short)1); w.Write((short)2); w.Write(rate); w.Write(rate * 4); w.Write((short)4); w.Write((short)16);
        w.Write("data"u8); w.Write(sound.Length * 2);
        foreach (short s in sound) w.Write(s);
    }

    public const int Oversample = 4;               // der Tonchip rechnet feiner als der Mischer

    // mal 48 reicht bis zum Anschlag; die Musik ist auf die Lautstaerke des SNES-Spiels gebracht (Mittel ueber alle Stuecke)
    private void Capture(List<short> into, int gain)
    {
        uint left = Read32(0x040000BC), right = Read32(0x040000C8);
        _sounding = false;
        for (int i = 0; i < PerFrame; i++)
        {
            int a = left == 0 ? 0 : (sbyte)Read8(left + (uint)i), b = right == 0 ? 0 : (sbyte)Read8(right + (uint)i);
            for (int k = 0; k < _fineness; k++)
            {
                var (l, r) = _chip.Next(Rate * _fineness, _io[0x80], _io[0x81], _io[0x82] & 3);
                int x = Math.Clamp((a * 4 + l) * gain, -32768, 32767), y = Math.Clamp((b * 4 + r) * gain, -32768, 32767);
                into.Add((short)x); into.Add((short)y);
                _sounding |= x != 0 || y != 0;
            }
        }
    }

    // ---------------------------------------------------------------- Speicher

    private byte Read8(uint a) => (a >> 24) switch
    {
        2 => _ewram[a & 0x3FFFF],
        3 => _iwram[a & 0x7FFF],
        4 => a == 0x04000006 ? (byte)(++_line % 228) : (a & 0xFFFFFF) < 0x400 ? _io[a & 0x3FF] : (byte)0,       // (die Bildzeile)
        >= 8 and <= 13 => (a & 0x1FFFFFF) < _rom.Length ? _rom[a & 0x1FFFFFF] : (byte)0,
        _ => 0,
    };

    private uint Read16(uint a) => Read8(a) | (uint)Read8(a + 1) << 8;
    private uint Read32(uint a) => Read16(a) | Read16(a + 2) << 16;

    private void Write8(uint a, uint v)
    {
        switch (a >> 24)
        {
            case 2: _ewram[a & 0x3FFFF] = (byte)v; break;
            case 3: _iwram[a & 0x7FFF] = (byte)v; break;
            case 4 when (a & 0xFFFFFF) < 0x400:
                _io[a & 0x3FF] = (byte)v;
                if ((a & 0x3FF) is >= 0x60 and < 0xA0) _chip.Write((int)(a & 0x3FF), (byte)v);
                break;
        }
    }

    private void Write16(uint a, uint v) { Write8(a, v); Write8(a + 1, v >> 8); }
    private void Write32(uint a, uint v) { Write16(a, v); Write16(a + 2, v >> 16); }

    // ---------------------------------------------------------------- Rechenkern (ARM7: Thumb und ARM)

    private void Call(uint routine, uint a = 0, uint b = 0, uint c = 0)
    {
        (_r[0], _r[1], _r[2], _r[13], _r[14], _r[15], _thumb) = (a, b, c, 0x03007F00, Back, 0x08000000 + routine, true);
        for (int steps = 0; _r[15] != Back; steps++)
        {
            if (steps > 4_000_000) throw new InvalidOperationException($"Tontreiber haengt bei {_r[15]:X}");
            if (_thumb) Thumb(); else Arm();
        }
    }

    private uint Flags(uint x) { (_n, _z) = ((x & 0x80000000) != 0, x == 0); return x; }

    private uint Add(uint a, uint b, uint carry, bool set)
    {
        ulong sum = (ulong)a + b + carry;
        uint x = (uint)sum;
        if (set) { Flags(x); _c = sum >> 32 != 0; _v = ((a ^ x) & (b ^ x) & 0x80000000) != 0; }
        return x;
    }

    private uint Sub(uint a, uint b, uint carry, bool set) => Add(a, ~b, carry, set);

    private bool Holds(uint condition) => (condition >> 1) switch
    {
        0 => _z, 1 => _c, 2 => _n, 3 => _v, 4 => _c && !_z, 5 => _n == _v, 6 => !_z && _n == _v, _ => true,
    } == ((condition & 1) == 0) || condition == 14;

    // Schieben um einen festen Wert (0 hat dort bei LSR, ASR und ROR eine eigene Bedeutung)
    private uint Shift(uint x, uint kind, uint by, bool set, bool byRegister = false)
    {
        bool carry = _c;
        if (byRegister && by == 0) return x;
        switch (kind)
        {
            case 0:
                if (by > 0) { carry = by <= 32 && (x >> (int)(32 - by) & 1) != 0; x = by < 32 ? x << (int)by : 0; }
                break;
            case 1:
                if (by == 0) by = 32;
                carry = by <= 32 && (x >> (int)(by - 1) & 1) != 0; x = by < 32 ? x >> (int)by : 0;
                break;
            case 2:
                if (by == 0 || by > 32) by = 32;
                carry = ((int)x >> (int)Math.Min(by - 1, 31) & 1) != 0; x = (uint)((int)x >> (int)Math.Min(by, 31));
                break;
            default:
                if (by == 0) { bool low = (x & 1) != 0; x = x >> 1 | (carry ? 0x80000000 : 0); carry = low; }
                else { x = uint.RotateRight(x, (int)(by & 31)); carry = (x & 0x80000000) != 0; }
                break;
        }
        if (set) _c = carry;
        return x;
    }

    private uint LoadWord(uint a) => uint.RotateRight(Read32(a & ~3u), (int)(a & 3) * 8);

    private void Jump(uint to) { _thumb = (to & 1) != 0; _r[15] = to == Back ? Back : to & (_thumb ? ~1u : ~3u); }

    private void Thumb()
    {
        uint at = _r[15], op = Read16(at);
        _r[15] = at + 2;
        uint d = op & 7, s = op >> 3 & 7, m = op >> 6 & 7, five = op >> 6 & 31, big = op >> 8 & 7, eight = op & 0xFF;
        switch (op >> 12)
        {
            case 0: case 1:
                if ((op >> 11 & 3) != 3) { _r[d] = Flags(Shift(_r[s], op >> 11 & 3, five, true)); break; }
                uint other = (op & 0x400) != 0 ? m : _r[m];
                _r[d] = (op & 0x200) != 0 ? Sub(_r[s], other, 1, true) : Add(_r[s], other, 0, true);
                break;
            case 2: case 3:
                switch (op >> 11 & 3)
                {
                    case 0: _r[big] = Flags(eight); break;
                    case 1: Sub(_r[big], eight, 1, true); break;
                    case 2: _r[big] = Add(_r[big], eight, 0, true); break;
                    default: _r[big] = Sub(_r[big], eight, 1, true); break;
                }
                break;
            case 4:
                if ((op & 0x800) != 0) { _r[big] = Read32((at + 4 & ~3u) + eight * 4); break; }
                if ((op & 0x400) != 0)
                {
                    uint hd = d | op >> 4 & 8, hs = op >> 3 & 15, x = hs == 15 ? at + 4 : _r[hs], y = hd == 15 ? at + 4 : _r[hd];
                    switch (op >> 8 & 3)
                    {
                        case 0: if (hd == 15) _r[15] = y + x & ~1u; else _r[hd] = y + x; break;
                        case 1: Sub(y, x, 1, true); break;
                        case 2: if (hd == 15) _r[15] = x & ~1u; else _r[hd] = x; break;
                        default: if ((op & 0x80) != 0) _r[14] = at + 2 | 1; Jump(x); break;
                    }
                    break;
                }
                Alu(op >> 6 & 15, d, _r[s]);
                break;
            case 5:
            {
                uint a = _r[s] + _r[m];
                switch (op >> 9 & 7)
                {
                    case 0: Write32(a & ~3u, _r[d]); break;
                    case 1: Write16(a & ~1u, _r[d]); break;
                    case 2: Write8(a, _r[d]); break;
                    case 3: _r[d] = (uint)(sbyte)Read8(a); break;
                    case 4: _r[d] = LoadWord(a); break;
                    case 5: _r[d] = Read16(a & ~1u); break;
                    case 6: _r[d] = Read8(a); break;
                    default: _r[d] = (uint)(short)Read16(a & ~1u); break;
                }
                break;
            }
            case 6: if ((op & 0x800) != 0) _r[d] = LoadWord(_r[s] + five * 4); else Write32(_r[s] + five * 4 & ~3u, _r[d]); break;
            case 7: if ((op & 0x800) != 0) _r[d] = Read8(_r[s] + five); else Write8(_r[s] + five, _r[d]); break;
            case 8: if ((op & 0x800) != 0) _r[d] = Read16(_r[s] + five * 2); else Write16(_r[s] + five * 2, _r[d]); break;
            case 9: if ((op & 0x800) != 0) _r[big] = LoadWord(_r[13] + eight * 4); else Write32(_r[13] + eight * 4, _r[big]); break;
            case 10: _r[big] = ((op & 0x800) != 0 ? _r[13] : at + 4 & ~3u) + eight * 4; break;
            case 11:
                if ((op & 0xF00) == 0) { _r[13] += (op & 0x80) != 0 ? 0u - (op & 0x7F) * 4 : (op & 0x7F) * 4; break; }
                if ((op & 0x600) != 0x400) throw new InvalidOperationException($"unbekannt: {op:X} bei {at:X}");
                if ((op & 0x800) == 0)
                {
                    uint list = eight | ((op & 0x100) != 0 ? 0x4000u : 0), sp = _r[13] -= (uint)uint.PopCount(list) * 4;
                    for (int i = 0; i < 15; i++) if ((list >> i & 1) != 0) { Write32(sp, _r[i]); sp += 4; }
                }
                else
                {
                    for (int i = 0; i < 8; i++) if ((eight >> i & 1) != 0) { _r[i] = Read32(_r[13]); _r[13] += 4; }
                    if ((op & 0x100) != 0) { uint to = Read32(_r[13]); _r[13] += 4; _r[15] = to == Back ? Back : to & ~1u; }
                }
                break;
            case 12:
            {
                uint a = _r[big];
                bool load = (op & 0x800) != 0;
                for (int i = 0; i < 8; i++) if ((eight >> i & 1) != 0) { if (load) _r[i] = Read32(a); else Write32(a, _r[i]); a += 4; }
                if (!load || (eight >> (int)big & 1) == 0) _r[big] = a;
                break;
            }
            case 13:
                if ((op >> 8 & 15) == 15) Bios(eight);
                else if (Holds(op >> 8 & 15)) _r[15] = at + 4 + (uint)((sbyte)eight * 2);
                break;
            case 14: _r[15] = at + 4 + (uint)((int)(op << 21) >> 20); break;
            default:
                if ((op & 0x800) == 0) _r[14] = at + 4 + (uint)((int)(op << 21) >> 9);
                else { uint to = _r[14] + (op & 0x7FF) * 2; _r[14] = at + 2 | 1; _r[15] = to; }
                break;
        }
    }

    private void Alu(uint kind, uint d, uint x)
    {
        uint y = _r[d];
        switch (kind)
        {
            case 0: _r[d] = Flags(y & x); break;
            case 1: _r[d] = Flags(y ^ x); break;
            case 2: _r[d] = Flags(Shift(y, 0, x & 0xFF, true, true)); break;
            case 3: _r[d] = Flags(Shift(y, 1, x & 0xFF, true, true)); break;
            case 4: _r[d] = Flags(Shift(y, 2, x & 0xFF, true, true)); break;
            case 5: _r[d] = Add(y, x, _c ? 1u : 0, true); break;
            case 6: _r[d] = Sub(y, x, _c ? 1u : 0, true); break;
            case 7: _r[d] = Flags(Shift(y, 3, x & 0xFF, true, true)); break;
            case 8: Flags(y & x); break;
            case 9: _r[d] = Sub(0, x, 1, true); break;
            case 10: Sub(y, x, 1, true); break;
            case 11: Add(y, x, 0, true); break;
            case 12: _r[d] = Flags(y | x); break;
            case 13: _r[d] = Flags(y * x); break;
            case 14: _r[d] = Flags(y & ~x); break;
            default: _r[d] = Flags(~x); break;
        }
    }

    private void Arm()
    {
        uint at = _r[15], op = Read32(at);
        _r[15] = at + 4;
        if (!Holds(op >> 28)) return;
        uint n = op >> 16 & 15, d = op >> 12 & 15, m = op & 15;
        uint R(uint i) => i == 15 ? at + 8 : _r[i];
        if ((op & 0x0FFFFFF0) == 0x012FFF10) { Jump(R(m)); return; }
        if ((op & 0x0E000000) == 0x0A000000)
        {
            if ((op & 0x01000000) != 0) _r[14] = at + 4;
            _r[15] = at + 8 + (uint)((int)(op << 8) >> 6);
            return;
        }
        if ((op & 0x0FC000F0) == 0x00000090)
        {
            uint x = _r[m] * _r[op >> 8 & 15] + ((op & 0x200000) != 0 ? _r[d] : 0);
            _r[n] = (op & 0x100000) != 0 ? Flags(x) : x;
            return;
        }
        if ((op & 0x0F8000F0) == 0x00800090)
        {
            uint a = _r[m], b = _r[op >> 8 & 15];
            ulong x = (op & 0x400000) != 0 ? (ulong)((long)(int)a * (int)b) : (ulong)a * b;
            if ((op & 0x200000) != 0) x += (ulong)_r[n] << 32 | _r[d];
            (_r[d], _r[n]) = ((uint)x, (uint)(x >> 32));
            if ((op & 0x100000) != 0) (_n, _z) = (x >> 63 != 0, x == 0);
            return;
        }
        if ((op & 0x0E000090) == 0x00000090 && (op & 0x60) != 0)
        {
            uint by = (op & 0x400000) != 0 ? op >> 4 & 0xF0 | op & 15 : _r[m], from = R(n), moved = (op & 0x800000) != 0 ? from + by : from - by;
            uint a = (op & 0x1000000) != 0 ? moved : from;
            if ((op & 0x100000) != 0) _r[d] = (op >> 5 & 3) switch { 1 => Read16(a & ~1u), 2 => (uint)(sbyte)Read8(a), _ => (uint)(short)Read16(a & ~1u) };
            else Write16(a & ~1u, R(d));
            if (((op & 0x1000000) == 0 || (op & 0x200000) != 0) && ((op & 0x100000) == 0 || n != d)) _r[n] = moved;
            return;
        }
        if ((op & 0x0C000000) == 0x04000000)
        {
            uint by = (op & 0x2000000) == 0 ? op & 0xFFF : Shift(R(m), op >> 5 & 3, op >> 7 & 31, false), from = R(n), moved = (op & 0x800000) != 0 ? from + by : from - by;
            uint a = (op & 0x1000000) != 0 ? moved : from, x = 0;
            bool load = (op & 0x100000) != 0;
            if (load) x = (op & 0x400000) != 0 ? Read8(a) : LoadWord(a);
            else if ((op & 0x400000) != 0) Write8(a, R(d)); else Write32(a & ~3u, R(d));
            if ((op & 0x1000000) == 0 || (op & 0x200000) != 0) _r[n] = moved;
            if (load) _r[d] = d == 15 ? x & ~3u : x;
            return;
        }
        if ((op & 0x0E000000) == 0x08000000)
        {
            uint count = (uint)uint.PopCount(op & 0xFFFF) * 4, from = _r[n];
            bool up = (op & 0x800000) != 0, before = (op & 0x1000000) != 0, load = (op & 0x100000) != 0;
            uint a = up ? from + (before ? 4u : 0) : from - count + (before ? 0 : 4u);
            if ((op & 0x200000) != 0) _r[n] = up ? from + count : from - count;
            for (uint i = 0; i < 16; i++)
            {
                if ((op >> (int)i & 1) == 0) continue;
                if (!load) Write32(a & ~3u, i == n ? from : R(i));
                else { uint x = Read32(a & ~3u); _r[i] = i == 15 ? x == Back ? Back : x & ~3u : x; }
                a += 4;
            }
            return;
        }
        if ((op & 0x0F000000) == 0x0F000000) { Bios(op >> 16 & 0xFF); return; }
        if ((op & 0x0FBF0FFF) == 0x010F0000) { _r[d] = (_n ? 1u << 31 : 0) | (_z ? 1u << 30 : 0) | (_c ? 1u << 29 : 0) | (_v ? 1u << 28 : 0) | 0x1F; return; }
        if ((op & 0x0DB0F000) == 0x0120F000)
        {
            uint x = (op & 0x2000000) != 0 ? uint.RotateRight(op & 0xFF, (int)(op >> 7 & 30)) : _r[m];
            if ((op & 0x80000) != 0) (_n, _z, _c, _v) = (x >> 31 != 0, (x >> 30 & 1) != 0, (x >> 29 & 1) != 0, (x >> 28 & 1) != 0);
            return;
        }
        if ((op & 0x0C000000) != 0) throw new InvalidOperationException($"unbekannt: {op:X8} bei {at:X}");

        // Rechnen
        bool set = (op & 0x100000) != 0, was = _c;
        uint kind = op >> 21 & 15, second, first = R(n);
        bool logic = kind is 0 or 1 or 8 or 9 or >= 12;
        if ((op & 0x2000000) != 0)
        {
            int turn = (int)(op >> 7 & 30);
            second = uint.RotateRight(op & 0xFF, turn);
            if (set && logic && turn != 0) _c = second >> 31 != 0;
        }
        else if ((op & 0x10) != 0)
        {
            if (n == 15) first += 4;
            second = Shift(m == 15 ? at + 12 : _r[m], op >> 5 & 3, _r[op >> 8 & 15] & 0xFF, set && logic, true);
        }
        else second = Shift(R(m), op >> 5 & 3, op >> 7 & 31, set && logic);
        uint carry = was ? 1u : 0;
        uint result = kind switch
        {
            0 or 8 => first & second, 1 or 9 => first ^ second,
            2 or 10 => Sub(first, second, 1, set), 3 => Sub(second, first, 1, set),
            4 or 11 => Add(first, second, 0, set), 5 => Add(first, second, carry, set),
            6 => Sub(first, second, carry, set), 7 => Sub(second, first, carry, set),
            12 => first | second, 13 => second, 14 => first & ~second, _ => ~second,
        };
        if (set && logic) Flags(result);
        if (kind is >= 8 and <= 11) return;
        _r[d] = d == 15 ? result == Back ? Back : result & ~3u : result;
    }

    // die Hilfen des GBA, die der Treiber ruft: teilen, kopieren und fuellen
    private void Bios(uint call)
    {
        switch (call)
        {
            case 6:
                int a = (int)_r[0], b = (int)_r[1];
                (_r[0], _r[1], _r[3]) = ((uint)(a / b), (uint)(a % b), (uint)Math.Abs(a / b));
                break;
            case 0xB: case 0xC:
                bool words = call == 0xC || (_r[2] & 0x4000000) != 0, fill = (_r[2] & 0x1000000) != 0;
                uint size = words ? 4u : 2, from = _r[0] & ~(size - 1), to = _r[1] & ~(size - 1), count = _r[2] & 0x1FFFFF;
                if (call == 0xC) count = count + 7 & ~7u;
                for (; count > 0; count--, to += size, from += fill ? 0 : size) if (words) Write32(to, Read32(from)); else Write16(to, Read16(from));
                break;
            default: throw new InvalidOperationException($"unbekannte Hilfe {call:X}");
        }
    }

    // ---------------------------------------------------------------- der Tonchip: zwei Rechtecke, eine Welle, Rauschen

    private sealed class Chip
    {
        private sealed class Voice { public bool On, Limited; public int Volume, Step, Up, Length; public double Phase, EnvClock, SweepClock, LengthClock; public uint Noise = 0x7FFF; }
        private readonly byte[] _reg = new byte[0xA0];
        private readonly byte[] _wave = new byte[32];
        private readonly Voice[] _voices = { new(), new(), new(), new() };
        private static readonly int[] s_duty = { 0b00000001, 0b10000001, 0b10000111, 0b01111110 };
        private static readonly int[] s_trigger = { 0x65, 0x6D, 0x75, 0x7D };

        public void Write(int at, byte v)
        {
            _reg[at] = v;
            if (at is >= 0x90 and < 0xA0) { _wave[(at - 0x90) * 2] = (byte)(v >> 4); _wave[(at - 0x90) * 2 + 1] = (byte)(v & 15); }
            for (int i = 0; i < 4; i++)
            {
                var o = _voices[i];
                if (i != 2 && at == (i == 0 ? 0x63 : i == 1 ? 0x69 : 0x79) && (v & 0xF8) == 0) o.On = false;
                if (at != s_trigger[i]) continue;
                o.Limited = (v & 0x40) != 0;
                if ((v & 0x80) == 0) continue;
                int env = _reg[i == 0 ? 0x63 : i == 1 ? 0x69 : 0x79];
                (o.On, o.Volume, o.Up, o.Step) = (i == 2 ? (_reg[0x70] & 0x80) != 0 : (env & 0xF8) != 0, env >> 4, (env & 8) != 0 ? 1 : -1, env & 7);
                o.Length = i == 2 ? 256 - _reg[0x72] : 64 - (_reg[i == 0 ? 0x62 : i == 1 ? 0x68 : 0x78] & 63);
                (o.EnvClock, o.SweepClock, o.LengthClock, o.Noise) = (0, 0, 0, 0x7FFF);
                if (i == 2) o.Phase = 0;
            }
        }

        private int Pitch(int low) => _reg[low] | (_reg[low + 1] & 7) << 8;

        public (int Left, int Right) Next(int rate, byte volume, byte sides, int share)
        {
            if ((_reg[0x84] & 0x80) == 0) return (0, 0);
            int left = 0, right = 0;
            for (int i = 0; i < 4; i++)
            {
                var o = _voices[i];
                if (!o.On) continue;
                double seconds = 1.0 / rate;
                if (o.Limited && (o.LengthClock += seconds * 256) >= o.Length) { o.On = false; continue; }
                if (i != 2 && o.Step > 0 && (o.EnvClock += seconds * 64) >= o.Step) { o.EnvClock -= o.Step; o.Volume = Math.Clamp(o.Volume + o.Up, 0, 15); }
                int sweep = _reg[0x60];
                if (i == 0 && (sweep >> 4 & 7) != 0 && (sweep & 7) != 0 && (o.SweepClock += seconds * 128) >= (sweep >> 4 & 7))
                {
                    o.SweepClock -= sweep >> 4 & 7;
                    int now = Pitch(0x64), then = now + ((sweep & 8) != 0 ? -(now >> (sweep & 7)) : now >> (sweep & 7));
                    if (then > 2047) { o.On = false; continue; }
                    (_reg[0x64], _reg[0x65]) = ((byte)then, (byte)(_reg[0x65] & 0xF8 | then >> 8));
                }
                double level;
                if (i < 2)
                {
                    int low = i == 0 ? 0x64 : 0x6C, duty = s_duty[_reg[i == 0 ? 0x62 : 0x68] >> 6];
                    // ueber den Zeitschritt gemittelt, sonst pfeift es bei hohen Toenen
                    double step = 131072.0 / (2048 - Pitch(low)) * 8 / rate;
                    level = Average(o, step, 8, k => (duty >> k & 1) != 0 ? o.Volume : 0);
                }
                else if (i == 2)
                {
                    int loud = _reg[0x73], shift = (loud >> 5 & 3) switch { 0 => 4, 1 => 0, 2 => 1, _ => 2 };
                    double step = 65536.0 / (2048 - Pitch(0x74)) * 32 / rate;
                    level = Average(o, step, 32, k => (loud & 0x80) != 0 ? _wave[k] * 3 / 4.0 : _wave[k] >> shift);
                }
                else
                {
                    int poly = _reg[0x7C];
                    double step = 524288.0 / ((poly & 7) == 0 ? 0.5 : poly & 7) / (1 << (poly >> 4) + 1) / rate, rest = step, sum = 0;
                    while (rest > 0)
                    {
                        double part = Math.Min(rest, 1 - o.Phase);
                        sum += part * ((o.Noise & 1) == 0 ? o.Volume : 0);
                        rest -= part;
                        if ((o.Phase += part) < 1 - 1e-9) continue;
                        o.Phase = 0;
                        uint bit = (o.Noise ^ o.Noise >> 1) & 1;
                        o.Noise = o.Noise >> 1 | bit << 14;
                        if ((poly & 8) != 0) o.Noise = o.Noise & ~0x40u | bit << 6;
                    }
                    level = step > 0 ? sum / step : 0;
                }
                int x = (int)(level * 8);
                if ((sides >> 4 + i & 1) != 0) left += x * ((volume >> 4 & 7) + 1);
                if ((sides >> i & 1) != 0) right += x * ((volume & 7) + 1);
            }
            int down = 4 - Math.Min(share, 2);
            return (left >> down, right >> down);
        }

        private static double Average(Voice o, double step, int size, Func<int, double> at)
        {
            double rest = step, sum = 0;
            while (rest > 0)
            {
                int k = (int)o.Phase;
                double part = Math.Min(rest, k + 1 - o.Phase);
                if (part <= 0) part = Math.Min(rest, 1e-6);
                sum += part * at(k % size);
                rest -= part;
                o.Phase += part;
                if (o.Phase >= size) o.Phase -= size;
            }
            return step > 0 ? sum / step : 0;
        }
    }
}
