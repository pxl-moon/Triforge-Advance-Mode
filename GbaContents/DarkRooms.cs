using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die dunklen Raeume des ganzen Spiels wie auf dem GBA (8B704, 8B80C, 6D0BC): die schwarze Ebene mit dem gerasterten Kegel aus <see cref="LampCone"/> statt der Abdunklung des SNES-Spiels. Brennende
/// Fackeln machen sie durchsichtiger (Tabelle 14E2B5), der Kegel bleibt dabei stehen. Triforges HD-Licht hat Vorrang: ist es an, ruht alles hier. In der Welt von Broadcast Mode auch.
/// </summary>
internal sealed class DarkRooms
{
    private const int Fire = 0x87, Full = 16, LinkA = 0x1A0 / 4, LinkB = 0xE0 / 4, TwoTorches = 0x55;
    private static readonly int[] s_light = { 0, 8, 12, 31 };       // Ziel nach der Zahl der brennenden Fackeln; im Raum 55 mit zweien 14
    private readonly ModContext _ctx;
    private readonly LampCone _cone;
    private bool _ruling, _inside;
    private double _usual;
    private Func<bool, bool> _lamp;
    private int _light = Full;

    public DarkRooms(ModContext ctx, LampCone cone) => (_ctx, _cone) = (ctx, cone);

    public bool On { get => _ctx.Settings.Get("DarkRoomCone", false); set => _ctx.Settings.Set("DarkRoomCone", value); }
    public bool Stays { get => _ctx.Settings.Get("ConeStays", false); set => _ctx.Settings.Set("ConeStays", value); }
    public bool FireHides { get => _ctx.Settings.Get("KodongoFire", false); set => _ctx.Settings.Set("KodongoFire", value); }

    private static bool Logs => Game.Launch.Has("GBA_TEST") || Game.Launch.Has("GBA_REGELN");

    /// <summary>Jedes Bild ausserhalb der dunklen Raeume des Palasts. Zurueck kommt, ob die schwarze Ebene zu sehen ist.</summary>
    public bool Frame(bool palace)
    {
        var m = Game.Memory;
        bool rest = palace || LampCone.ByGame || Abroad.Now;
        Rule(On && !rest);
        bool inside = m.player_is_indoors != 0 && Game.World.IsIndoors, dark = inside && m.dung_want_lights_out != 0;
        if (!dark) _turned.Clear();
        int lit = m.dung_num_lit_torches;
        if (!dark || rest || !_ruling)
        {
            if (!inside) _light = Full;
            if (dark && !rest) { Keep(m, lit); if (FireHides && m.hdr_dungeon_dark_with_lantern != 0) Cover(m); }
            if (_light < Full && _ruling && inside) _light++; else _light = Full;
            _inside = inside;
            if (_light == Full) return false;
            _cone.Frame(true, _light, First(m), false);
            return true;
        }
        int to = Math.Min(Full, lit == 2 && m.dungeon_room_index == TwoTorches ? 14 : s_light[Math.Min(3, lit)]);
        // wer von draussen kommt, findet den Raum schon dunkel vor; zwischen zwei Raeumen geht es wie beim Anzuenden einen Schritt je Bild (6EBCC)
        if (!_inside) _light = to; else _light += Math.Sign(to - _light);
        _inside = true;
        bool hole = lit == 0 || Stays;
        _cone.Frame(true, _light, First(m), hole);
        if (!FireHides) Above(m);
        if (Logs && m.frame_counter % 60 == 0) _ctx.Log($"DUNKEL {m.dungeon_room_index:X3}: Licht {_light} von 16, Fackeln {lit}, Kegel {(hole ? "da" : "weg")}, Spiel TS {m.TS_copy} Farbe {m.COLDATA_copy0:X2}");
        return true;
    }

    private static int First(GameMemory m) => m.sort_sprites_setting != 0 ? LinkB : LinkA;

    // Das Spiel selbst verdunkelt dann nichts mehr: beides sind Regeln von Triforge, sie gelten ab dem naechsten Raum. Steht Link schon in einem dunklen, stellt Light ihn sofort um
    private void Rule(bool on)
    {
        if (on == _ruling) return;
        _ruling = on;
        var (rooms, world) = (Game.World.Rooms, Game.Rules.World);
        if (on)
        {
            (_usual, _lamp) = (rooms.DarkRoomLight, world.LampLights);
            (rooms.DarkRoomLight, world.LampLights) = (1, s_no);
        }
        else
        {
            rooms.DarkRoomLight = _usual;
            if (world.LampLights == s_no) world.LampLights = _lamp;
        }
        Light();
        _ctx.Log(on ? "Dunkle Raeume: Kegel des GBA" : "Dunkle Raeume: wieder die des Spiels");
    }

    /// <summary>Ein Zustand bringt die Helligkeit mit, mit der er gespeichert wurde: im dunklen Raum gilt danach wieder die, die zum Schalter passt.</summary>
    public void Forget() { _light = Full; _inside = false; _turned.Clear(); Light(); }

    // Die Helligkeit des dunklen Raums, in dem Link gerade steht: mit dem Kegel des GBA ganz hell (das Dunkel ist dann die schwarze Ebene), sonst so, wie das Spiel sie beim Betreten setzt
    // (Module_PreDungeon, Dungeon_ResetTorchBackgroundAndPlayer, Hud_RestoreTorchBackground)
    private void Light()
    {
        var m = Game.Memory;
        if (m.player_is_indoors == 0 || m.dung_want_lights_out == 0) return;
        int torches = Math.Min((int)m.dung_num_lit_torches, 3), dim = 0;
        int under = m.dung_hdr_bg2_properties == 2 ? 3 : s_under?.GetValue(m.dung_hdr_bg2_properties & 7) is sbyte own ? Math.Max((int)own, 0) : 0;
        m.hdr_dungeon_dark_with_lantern = 0;
        m.TS_copy = (byte)(torches == 0 ? under : 0);               // beim Anzuenden schaltet das Spiel die untere Ebene ab
        if (!_ruling)
        {
            double dark = 1 - Math.Clamp(Game.World.Rooms.DarkRoomLight, 0, 1);
            dim = Math.Min(s_dim[torches], (int)(31 * dark * dark * dark));
            bool lamp = m.link_item_torch != 0;
            if (Game.Rules.World.LampLights is { } rule) lamp = rule(lamp);
            if (lamp) m.hdr_dungeon_dark_with_lantern = 1;          // bleibt im Spiel auch bei brennenden Fackeln stehen: geht die letzte aus, ist der Kegel wieder da
            if (lamp && torches == 0 && m.dung_hdr_bg2_properties != 2) m.TS_copy = 1;
        }
        m.overworld_fixed_color_plusminus = (byte)dim;
        (m.COLDATA_copy0, m.COLDATA_copy1, m.COLDATA_copy2) = ((byte)(0x20 | dim), (byte)(0x40 | dim), (byte)(0x80 | dim));
        if (Logs) _ctx.Log($"DUNKEL {m.dungeon_room_index:X3} neu gesetzt: {(_ruling ? "GBA" : "Spiel")}, Fackeln {torches}, TS {m.TS_copy}, Farbe {m.COLDATA_copy0:X2}");
    }
    private static readonly Array s_under = Inner.Table("Dungeon", "kSpiralTab1");
    private static readonly int[] s_dim = { 31, 8, 4, 0 };          // kLitTorchesColorPlus: so viel nimmt das Spiel weg, je nach brennenden Fackeln
    private static readonly Func<bool, bool> s_no = _ => false;

    // Im Bild des SNES-Spiels: ROM 8B09C nimmt den Kegel beim Anzuenden nicht weg. Das Spiel schaltet seine Ebene bei der ersten Fackel aus
    private void Keep(GameMemory m, int lit)
    {
        if (!Stays || _ruling || lit is 0 or > 2 || m.link_item_torch == 0 || m.dung_hdr_bg2_properties == 2 || m.TS_copy != 0) return;
        m.TS_copy = 1;
        m.hdr_dungeon_dark_with_lantern = 1;
        if (Logs) _ctx.Log($"KEGEL bleibt bei {lit} Fackeln");
    }

    private static IEnumerable<(Sprite Fire, Ppu.Piece Piece)> Fires(GameMemory m)
    {
        foreach (var s in Game.Actors.OfType<Sprite>())
        {
            if (!s.Exists || s.ModType != null || (int)s.GameType != Fire) continue;
            int x = s.X - m.BG2HOFS_copy2, y = s.Y - s.Z - m.BG2VOFS_copy2;
            foreach (var p in Ppu.Pieces().Where(p => Math.Abs(p.X - x) <= 8 && Math.Abs(p.Y - y) <= 9 && (p.Flags >> 1 & 7) == (s.OamFlags >> 1 & 7)).ToArray()) yield return (s, p);
        }
    }

    // ROM F3290: das Feuer der Kodongos liegt wie jede andere Figur unter der schwarzen Ebene. Im SNES-Spiel dunkelt der Raum die Farbreihen 0 bis 3 der Figuren nicht ab: dort leuchtet es ueberall
    private void Cover(GameMemory m)
    {
        int gone = 0, seen = 0;
        foreach (var (_, p) in Fires(m)) if (_cone.Lights(p.X + p.Size / 2, p.Y + p.Size / 2)) seen++; else { Ppu.Hide(p); gone++; }
        if (Logs && gone + seen > 0 && m.frame_counter % 8 == 0) _ctx.Log($"FEUER im Kegel {seen}, verdeckt {gone}");
    }

    // Ohne diesen Punkt leuchtet das Feuer wie im SNES-Spiel auch im Dunkeln: dasselbe Bild noch einmal, vor der schwarzen Ebene
    private void Above(GameMemory m)
    {
        foreach (var (_, p) in Fires(m)) Game.Graphics.DrawScreenInFront(Turned(p), p.X, p.Y);
    }

    private readonly Dictionary<(int, int, int), ModImage> _turned = new();
    private ModImage Turned(Ppu.Piece p)
    {
        var key = (p.Tile, p.Flags & 0xCE, p.Size);
        if (_turned.TryGetValue(key, out var ready)) return ready;
        uint[] from = Ppu.Picture(p).GetPixels(), to = new uint[from.Length];
        for (int i = 0; i < to.Length; i++)
        {
            int x = i % p.Size, y = i / p.Size;
            to[i] = from[((p.Flags & 0x80) != 0 ? p.Size - 1 - y : y) * p.Size + ((p.Flags & 0x40) != 0 ? p.Size - 1 - x : x)];
        }
        return _turned[key] = new ModImage(p.Size, p.Size, to);
    }
}
