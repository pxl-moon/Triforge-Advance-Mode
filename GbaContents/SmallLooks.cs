using Triforge.Api;

namespace GbaContents;

/// <summary>Kleine Unterschiede im Bild zwischen SNES und GBA, jeder mit eigenem Schalter. Die Ablaeufe bleiben die des Spiels.</summary>
internal sealed class SmallLooks(ModContext ctx)
{
    private const int Stone = 0x0C, Barrier = 0x40, Bomber = 0x4A, Debris = 8, SuperBomb = 13;

    private bool Get(string name, bool fresh) => ctx.Settings.Get(name, fresh);
    public bool Stones { get => Get("OctorokStones", false); set => ctx.Settings.Set("OctorokStones", value); }
    public bool Blink { get => Get("BombBlink", false); set => ctx.Settings.Set("BombBlink", value); }
    public bool Grows { get => Get("BigBombGrows", false); set => ctx.Settings.Set("BigBombGrows", value); }
    public bool Seal { get => Get("TowerSeal", true); set => ctx.Settings.Set("TowerSeal", value); }
    public bool NoDust { get => Get("WallDustGone", false); set => ctx.Settings.Set("WallDustGone", value); }

    private static bool Logs => Game.Launch.Has("GBA_TEST") || Game.Launch.Has("GBA_REGELN");
    private readonly Nothing _nothing = new(ctx);
    private readonly HashSet<Sprite> _scaled = new();

    public void Frame(bool palace)
    {
        var m = Game.Memory;
        foreach (var s in Game.Actors.OfType<Sprite>())
        {
            if (!s.Exists || s.ModType != null) continue;
            switch ((int)s.GameType)
            {
                case Stone when Stones && s.State == SpriteState.Dying: Crumble(s, m); break;
                case Barrier when Seal && !palace && s.Frame != 4: Steady(s, m); break;
                case Bomber when s.VarC == 1: Bomb(s, m); break;
            }
        }
        foreach (var gone in _scaled.Where(s => !s.Exists || (int)s.GameType != Bomber || s.VarC != 1 || !Grows).ToArray()) { if (gone.Exists) gone.Scale = null; _scaled.Remove(gone); }
        // ROM 11C678 und 11C6D0: das GBA legt die Koordinaten des Staubs in einzelnen Bytes ab und zeichnet ihn deshalb in fast jedem Raum ausserhalb des Bildes
        var dust = Game.Ancillas[(AncillaId)Debris];
        if (NoDust && dust.Look == null) dust.Look = _nothing; else if (!NoDust && dust.Look == _nothing) dust.Look = null;
        Super(m);
    }

    private sealed class Nothing(ModContext ctx) : ILook { public void Draw(Actor actor, int priority) { if (Logs) ctx.Log($"STAUB nicht gezeichnet, Bild {Game.Memory.frame_counter}"); } }

    private static IEnumerable<Ppu.Piece> Around(Sprite s, GameMemory m, int left, int up, int right, int down)
    {
        int x = s.X - m.BG2HOFS_copy2, y = s.Y - s.Z - m.BG2VOFS_copy2;
        return Ppu.Pieces().Where(p => p.X >= x - left && p.X <= x + right && p.Y >= y - up && p.Y <= y + down);
    }

    // ROM E6900, Tabelle 178DA8: die vier Stuecke nehmen die Farbreihe 0, im SNES-Spiel 6
    private void Crumble(Sprite s, GameMemory m)
    {
        int n = 0;
        foreach (var p in Around(s, m, 24, 24, 24, 24).Where(p => p.Tile == 0x1BC).ToArray()) { Ppu.Row(p, 0); n++; }
        if (Logs && n > 0) ctx.Log($"STEIN {n} Stuecke in Farbreihe 0");
    }

    // ROM F90B8, Tabellen 17B798, 17B7A8 und 17B7C8: der Zaun ist in jedem Bild da, Fledermaus und Pfosten wechseln nur alle 32 Bilder (F8F3C, wie Swords.Slowly im Palast)
    private void Steady(Sprite s, GameMemory m)
    {
        s.Frame = m.frame_counter & 2;
        bool bat = (m.frame_counter >> 5 & 1) != 0, posts = (m.frame_counter + 16 >> 5 & 1) != 0;
        foreach (var p in Around(s, m, 32, 8, 48, 32).ToArray())
            switch (p.Tile & 0xFF, p.Size)
            {
                case (0xCC or 0xE8, 16): Ppu.Tile(p, bat ? 0xE8 : 0xCC); break;
                case (0xCA or 0xCB or 0xDA or 0xDB, 8): Ppu.Tile(p, p.Tile & ~1 | (posts ? 1 : 0)); break;
            }
        if (Logs && m.frame_counter % 16 < 4) ctx.Log($"SPERRE Bild {s.Frame}: " + string.Join(" ", Around(s, m, 32, 8, 48, 32).Select(p => $"{p.Tile:X3}@{p.X},{p.Y}")));
    }

    // Die geworfene Bombe der Bombensoldaten (ROM E53E4). Die Farbe wechselt auf dem GBA in jedem Bild statt alle vier; dazu waechst und schrumpft sie, sofern sie das Bild 1 hat (116AFC)
    private void Bomb(Sprite s, GameMemory m)
    {
        if (Blink && s.Timer2 < 64) s.OamFlags = s.OamFlags & ~14 | s.Timer2 << 1 & 14;
        if (Logs && s.Timer2 is > 0 and < 64) ctx.Log($"BOMBE {s.Timer2}: Farbreihe {s.OamFlags >> 1 & 7}");
        if (Grows && s.Frame == 1) { s.Scale = Breath(m.frame_counter); _scaled.Add(s); }
    }

    // ROM 116AFC, Sinustafel 1757A0: 1,125-fach, in 256 Bildern um ein Viertel auf und ab
    private static float Breath(int frame) => (0x120 - ((int)Math.Round(Math.Sin((frame & 255) * Math.PI / 128) * 256) >> 2)) / 256f;

    // ---------------------------------------------------------------- die grosse Bombe aus dem Bombenladen (ROM 116748, 116AFC)

    // die Plaetze des Begleiters in der Bilderliste (Tagalong.kTagalongDraw_SprOffs0 und 1): unter Link, ueber oder neben ihm, jeweils draussen und drinnen
    private static readonly int[] s_slots = { 0x170 / 4, 0xC0 / 4, 0x1C0 / 4, 0x110 / 4 };
    private readonly Dictionary<int, ModImage> _bombs = new();
    private bool _told;

    // Die Bombe ist kein Gegner, sondern ein Begleiter: ihr Stueck wird nur im fertigen Bild ausgeblendet und vergroessert an dieselbe Stelle gezeichnet. Im Speicher bleibt alles, wie es ist,
    // ein gespeicherter Zustand hat also immer das Bild des Spiels.
    // Solange sie Link folgt, pulsiert sie; steht sie und laeuft ihre letzte Sekunde, waechst sie von der einfachen auf die doppelte Groesse
    private void Super(GameMemory m)
    {
        if (m.follower_indicator != SuperBomb || !Grows) { _bombs.Clear(); _told = false; return; }
        bool last = m.super_bomb_indicator_unk2 <= 1 && m.follower_dropped != 0;
        float size = last ? (0x200 - (m.super_bomb_indicator_unk1 << 8) / 60) / 256f : Breath(m.frame_counter);
        foreach (int slot in s_slots)
            foreach (var p in Ppu.Pieces(slot, slot + 4).Where(p => p.Tile == 0x22 && p.Size == 16).ToArray())
            {
                var now = Ppu.Picture(p);
                var key = new HashCode();
                foreach (uint c in now.GetPixels()) key.Add(c);
                int name = key.ToHashCode();
                if (!_bombs.TryGetValue(name, out var image)) { if (_bombs.Count > 64) _bombs.Clear(); _bombs[name] = image = now; }
                Ppu.Hide(p);
                Game.Graphics.DrawScreen(image, 0, p.X, p.Y, new PictureStyle { Scale = size, Priority = p.Flags >> 4 & 3, Stands = true, FootY = 16, Blended = true, FlipX = (p.Flags & 0x40) != 0 });
                if (Logs && (last || !_told || m.frame_counter % 32 == 0)) { _told = true; ctx.Log($"GROSSE BOMBE {size:0.00}-fach, Farbreihe {p.Flags >> 1 & 7}, noch {m.super_bomb_indicator_unk2}.{m.super_bomb_indicator_unk1}, {(m.follower_dropped != 0 ? "abgestellt" : "folgt")}"); }
                return;
            }
        if (Logs && m.frame_counter % 32 == 0) ctx.Log($"GROSSE BOMBE nicht im Bild, Modul {m.main_module_index}.{m.submodule_index}");
    }

    internal static uint Rgba(int c) { static uint Up(int n) => (uint)((n & 31) << 3 | (n & 31) >> 2); return 0xFF000000 | Up(c >> 10) << 16 | Up(c >> 5) << 8 | Up(c); }
}
