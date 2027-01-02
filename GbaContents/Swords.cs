using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die vier Schwerter in den Sockeln und die Sperre in der Halle, die Link erst mit allen vieren zerschlaegt.
/// Ort, Bedingungen und Reihenfolge stehen in der ROM (Europa: Schwert D5EF4 und D5FF8, Sperre F8F3C); Bilder und Farben auch.
/// </summary>
internal sealed class Swords
{
    /// <summary>Gruen, rot, blau, violett: Bit 0 bis 3 des Originals. Hinter jedem Boss steht eines.</summary>
    private static readonly (string Part, string Boss)[] s_rooms = { ("CDa", "CDb"), ("69a", "69b"), ("ADa", "ADb"), ("ECa", "ECb") };
    private const int X = 0x84, Y = 0x74;                     // im Viertel des Raums, in dem der Sockel steht
    private const int Left = 6, Up = 8;                       // das Bild: mitten auf dem Sockel, oben ragt es heraus (Aufnahme 80:19)
    private const string TakenKey = "VierSchwerter", BrokenKey = "SperreZerschlagen";

    private readonly GbaContentsMod _mod;
    private readonly ModContext _ctx;
    private ModImage _set, _held;
    private bool _breaks;

    public Swords(GbaContentsMod mod, ModContext ctx)
    {
        (_mod, _ctx) = (mod, ctx);
        Game.Events.Sprites.Damaging.Subscribe(Struck);
    }

    public void Set(GbaPack rom) => (_set, _held) = (rom.PedestalSwords(), rom.HeldSwords());

    public ModImage Pictures => _set;
    public int Taken { get => _ctx.FileData.Get(TakenKey, 0); private set => _ctx.FileData.Set(TakenKey, value); }
    public bool HasAll => (Taken & 15) == 15;
    public int Count => System.Numerics.BitOperations.PopCount((uint)Taken & 15);
    public void Take(int i) { Taken |= 1 << i; Deeds.Tell("sword"); }
    private bool Broken { get => _ctx.FileData.Get(BrokenKey, 0) != 0; set => _ctx.FileData.Set(BrokenKey, value ? 1 : 0); }

    public void Frame(GbaContentsMod.Place p)
    {
        if (p.Part.Name == Palace.Hall) Barrier();
        int i = Array.FindIndex(s_rooms, r => r.Part == p.Part.Name);
        if (i < 0 || (Taken >> i & 1) != 0 || !_mod.Bosses.IsBeaten(s_rooms[i].Boss)) return;
        var (x, y) = (p.Part.X + X, (p.Part.Y & 256) + Y);
        int left = Game.Link.X & ~511, top = Game.Link.Y & ~511;
        Game.Graphics.DrawWorldStanding(_set, i, left + x - 8 - Left, top + y - 8 - Up, top + y + 16);
        if (!Game.World.IsPlaying) return;
        // Link steht dahinter, schaut nach unten und drueckt A, wie beim Master-Schwert
        int dx = (Game.Link.X & 511) + 8 + Left - x, dy = (Game.Link.Y & 511) + 16 - y;
        if (Game.Launch.Has("GBA_SCHWERT") && Game.Memory.frame_counter % 30 == 0) _ctx.Log($"SCHWERT {i}: Link {dx},{dy} schaut {Game.Link.Facing}");
        if (Game.Link.Facing != Facing.Down || Math.Abs(dx) > 12 || dy is < -14 or > 10) return;
        if ((Game.Memory.filtered_joypad_L & 0x80) == 0 && (Game.Memory.filtered_joypad_H & 0x40) == 0) return;
        if (!Game.Link.ReceivePicture(_held, i)) return;
        Take(i);
        _ctx.Log($"SCHWERT {i} gezogen, {Count} von 4");
    }

    // Figur 40 des Spiels. Mit Nummer 4 als Bild ist sie offen
    private static bool IsBarrier(Sprite s) => s.Exists && s.SpriteType == Game.Sprites[(SpriteId)0x40];

    private void Barrier()
    {
        foreach (var gate in Game.Actors.OfType<Sprite>().Where(IsBarrier).ToArray())
        {
            // das Spiel laesst sie selbst vergehen (grau, Wolke) und zeigt danach Bild 4, die offene Sperre
            if (_breaks && gate.Frame == 4) { Broken = true; _breaks = false; _ctx.Log("SPERRE zerschlagen"); }
            IsOpen = Broken;
            if (Broken) gate.Frame = 4;
            // ROM F90B8: der Zaun ist immer da und wechselt alle zwei Bilder. Im SNES-Spiel geht er dabei an und aus: dort haben ihn nur Bild 0 und 2
            else gate.Frame = Game.Memory.frame_counter & 2;
        }
    }

    // ROM F8F3C, Tabellen 17B798 und 17B7A8: Fledermaus und Pfosten wechseln nur alle 32 Bilder, um 16 versetzt. Im SNES-Spiel flackern sie mit dem Zaun
    internal static GamePiece? Slowly(GamePiece p)
    {
        int time = Game.Memory.frame_counter;
        bool bat = (time >> 5 & 1) != 0, posts = (time + 16 >> 5 & 1) != 0;
        return (p.Tile & 0xFF, p.Size) switch
        {
            (0xCC or 0xE8, 16) => p with { Tile = p.Tile & ~0xFF | (bat ? 0xE8 : 0xCC) },
            (0xCA or 0xCB or 0xDA or 0xDB, 8) when !IsOpen => p with { Tile = p.Tile & ~1 | (posts ? 1 : 0) },
            _ => p,
        };
    }

    private static bool IsOpen;

    private void Struck(DamageArgs e)
    {
        if (_mod.Here?.Part.Name != Palace.Hall || !IsBarrier(e.Sprite)) return;
        // ROM F920C: unter dem Umhang und mit dem Byrna-Stab gilt kein Schlag
        if (Broken || Game.Link.IsCapeOn || Enumerable.Range(0, 5).Any(i => Game.Memory.ancilla_type[i] == 0x31)) { e.Cancel = true; return; }
        if (HasAll)
        {
            _breaks = true;
            if (Game.Memory.link_sword_type >= 2) return;                 // der Schlag gilt, alles Weitere macht das Spiel
            e.Cancel = true;
            e.Sprite.Kill();
            return;
        }
        e.Cancel = true;
        if ((e.BySword || e.ByHammer) && Shock(e.Sprite)) _ctx.Log($"SPERRE haelt, {Count} von 4");
    }

    // ROM F91CC und C49AC, dasselbe wie im SNES-Spiel ohne Master-Schwert: Rueckstoss, Schaden, Stromschlag. Ohne den Rueckstoss bliebe der Schlag
    // nur vorgemerkt, bis Link das naechste Mal getroffen wird
    internal static bool Shock(Sprite s)
    {
        if ((Game.Memory.countdown_for_blink | Game.Memory.link_disable_sprite_damage) != 0) return false;
        var (x, y) = BossRules.Toward(Game.Link.X - s.X, Game.Link.Y - s.Y, 24);
        Game.Memory.link_incapacitated_timer = 19;
        (Game.Memory.link_actual_vel_x, Game.Memory.link_actual_vel_y) = ((byte)x, (byte)y);
        Game.Memory.link_actual_vel_z = Game.Memory.link_actual_vel_z_mirror = 12;
        Game.Memory.link_z_coord = 0;
        Game.Memory.link_auxiliary_state = 1;
        Game.Memory.link_give_damage = s_hurts[(Game.Memory.sprite_bump_damage[s.Slot] & 15) % 10 * 3 + Game.Memory.link_armor % 3];
        Game.Memory.link_electrocute_on_touch = 64;
        return true;
    }

    // Schaden je Klasse mit gruenem, blauem, rotem Wams (1736D8 der ROM, gleich wie im SNES-Spiel)
    private static readonly byte[] s_hurts = { 2, 1, 1, 4, 4, 4, 0, 0, 0, 8, 4, 2, 8, 8, 8, 16, 8, 4, 32, 16, 8, 32, 24, 16, 24, 16, 8, 64, 48, 24 };
}
