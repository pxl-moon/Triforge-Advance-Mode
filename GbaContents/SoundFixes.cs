using System.Reflection;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Fuenf Kleinigkeiten am Klang, die das GBA anders macht. Die Toene sind die des SNES-Spiels; sind die Geraeusche vom GBA an, setzt GbaSounds dafuer die der ROM ein.
/// 1. Wunschbrunnen und Gluecksteich: faengt das Lied der Fee wieder an, wenn es schon laeuft? SNES: ja (Sprite_WishPond3 Zustand 3, Sprite_HappinessPond Zustand 5 setzen
///    last_music_control auf 0). GBA: nein, 12B08C laesst ein laufendes Stueck in Ruhe (Europa E0948 und E0E5C fordern es an).
/// 2. Ein Stein, unter dem ein Portal liegt, spielt auf dem GBA immer die Melodie (134AFC, Geheimnis 82 -> Ton 7B). SNES (Overworld_RevealSecret): nur, solange in dem Gebiet
///    noch nichts aufgedeckt ist.
/// 3. Faellt ein Gegenstand aus dem Baum, klingt auf dem GBA Ton 5D (C3672). Im SNES-Spiel steht der Ton (230) auch da, der Aufprall (203) ueberschreibt ihn aber im selben Bild.
/// 4. Faellt eine Bombe oder der Block des roten Stabs in ein Loch, klingt auf dem GBA Ton 6A (Bombe 11F3E6, Block 11BFF4). SNES: nichts.
/// 5. Schritte im Sumpf (Gebiet 70): das SNES-Spiel hat dort einen eigenen Ton (11B). Das GBA vergleicht das Gebiet mit 7 statt mit 70 (9FD3E, 9FD96), deshalb klingt dort
///    der normale Wasserton (11C, Ton 3E).
/// Die zwei ersten behebt auch Triforges Einstellung "Bug fixes"; ab Werk ist sie aus.
/// </summary>
internal sealed class SoundFixes(ModContext ctx, Func<bool> byHud)
{
    private const int Fairy = 0x72, Asking = 3, Giving = 5, Waterfall = 27;
    private const RoomId Happiness = (RoomId)0x115;
    private const int Bomb = 7, Block = 0x2C, Swamp = 0x70;
    private const int BugFixes = 4096;
    private const SoundEffect Jingle = (SoundEffect)0x21B, Bump = (SoundEffect)0x203, Hop = (SoundEffect)0x230, Swampy = (SoundEffect)0x11B, Wet = (SoundEffect)0x11C;
    private const int Falls = 0x20;

    private static readonly FieldInfo s_features = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Triforge.Game")?
        .GetType("Triforge.ZeldaGame.ZeldaRtl")?.GetField("g_wanted_zelda_features", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
    private static readonly Array s_below = Inner.Table("Overworld", "kTileBelow");
    private static readonly MethodInfo s_pan = Inner.Method("Ancilla", "Ancilla_CalculateSfxPan", 1) ?? Inner.Method("Misc", "Ancilla_CalculateSfxPan", 1);

    private bool _held, _jingle, _bump, _hop;
    private int _area = -1;
    private (int At, int Tile)[] _stones = [];
    private readonly byte[] _kept = new byte[16], _kinds = new byte[10], _used = new byte[10];

    public bool Wishes { get => ctx.Settings.Get("WishMusic", true); set => ctx.Settings.Set("WishMusic", value); }
    public bool Portals { get => ctx.Settings.Get("PortalJingle", true); set => ctx.Settings.Set("PortalJingle", value); }
    public bool Trees { get => ctx.Settings.Get("TreeItemSound", true); set => ctx.Settings.Set("TreeItemSound", value); }
    public bool Holes { get => ctx.Settings.Get("HoleSound", true); set => ctx.Settings.Set("HoleSound", value); }
    public bool Steps { get => ctx.Settings.Get("SwampSteps", byHud()); set => ctx.Settings.Set("SwampSteps", value); }

    public void Start() => Game.Events.Sound.EffectPlaying.Subscribe(Heard);

    public void Forget() { Let(); _area = -1; Array.Clear(_kept); Array.Clear(_kinds); }

    private void Heard(EffectPlayingArgs e)
    {
        _jingle |= e.Effect == Jingle; _bump |= e.Effect == Bump; _hop |= e.Effect == Hop;
        if (KlangTest.On) ctx.Log($"GERAEUSCH {(int)e.Effect:X3} {e.Side:0.0} M{Game.Memory.main_module_index:X} Bild {Game.Memory.frame_counter:X2}");
        if (e.Effect != Swampy || !Steps || Game.World.IsIndoors || Game.Memory.overworld_screen_index != Swamp || Abroad.Now) return;
        if (Game.Memory.link_auxiliary_state != 0) e.Cancel = true; else e.Effect = Wet;        // den Wasserton gibt es nur, solange Link nicht fliegt (9FDBC)
        if (KlangTest.On) ctx.Log($"SUMPF {(e.Cancel ? "still" : "11C")}");
    }

    public void Frame()
    {
        bool rests = Abroad.Now;
        Wish(rests);
        Portal(rests);
        Tree(rests);
        Hole(rests);
        _jingle = _bump = _hop = false;
    }

    // Nur fuer das eine Bild, in dem die Fee ihr Lied anfordert, fragt das Spiel nach dem Stueck, das wirklich laeuft (sein eigener Weg bei "Bug fixes")
    private void Wish(bool rests)
    {
        var m = Game.Memory;
        if (_held)
        {
            if (m.music_control == Waterfall) (m.music_control, m.last_music_control) = (0, Waterfall);
            Let();
            if (KlangTest.On) ctx.Log($"WUNSCH laeuft weiter: zuletzt {m.last_music_control:X2}, laeuft {m.music_unk1:X2}");
        }
        if (!Wishes || rests || s_features == null || !Game.World.IsIndoors || m.main_module_index != 7 || m.music_unk1 != Waterfall) return;
        int wants = Game.World.Room == Happiness ? Giving : Asking;
        for (int k = 0; k < 16; k++)
            if (m.Get_sprite_type(k) == Fairy && m.Get_sprite_state(k) != 0 && m.Get_sprite_A(k) == 0 && m.Get_sprite_B(k) == 0 && m.Get_sprite_ai_state(k) == wants && m.Get_sprite_delay_main(k) <= 1)
            {
                long now = Convert.ToInt64(s_features.GetValue(null));
                if ((now & BugFixes) != 0) return;
                s_features.SetValue(null, Convert.ChangeType(now | BugFixes, s_features.FieldType));
                _held = true;
                return;
            }
    }

    private void Let()
    {
        if (!_held) return;
        _held = false;
        s_features.SetValue(null, Convert.ChangeType(Convert.ToInt64(s_features.GetValue(null)) & ~BugFixes, s_features.FieldType));
    }

    private void Portal(bool rests)
    {
        var m = Game.Memory;
        int area = rests || s_below == null || m.main_module_index != 9 || m.submodule_index != 0 ? -1 : m.overworld_screen_index;
        if (area is < 0 or >= 128) { _area = -1; return; }
        if (area != _area)
        {
            _area = area;
            _stones = Game.World.Secrets.Get((AreaId)area).Where(s => s.What == SecretKind.Warp).Select(s => (s.Y * 64 + s.X, (int)m.Get_overworld_tileattr(s.Y * 64 + s.X))).ToArray();
            if (KlangTest.On) ctx.Log($"STEINE in {area:X2}: {string.Join(" ", _stones.Select(s => $"{s.At:X3}={s.Tile:X}"))}, Merker {m.Get_save_ow_event_info(area):X2}, Portal {s_below.GetValue(1):X}");
            return;
        }
        for (int i = 0; i < _stones.Length; i++)
        {
            int tile = m.Get_overworld_tileattr(_stones[i].At);
            if (tile == _stones[i].Tile) continue;
            _stones[i].Tile = tile;
            bool open = tile == Convert.ToInt32(s_below.GetValue(1));
            if (KlangTest.On) ctx.Log($"STEIN {_stones[i].At:X3} -> {tile:X}{(open ? ", ein Portal" : "")}, Melodie vom Spiel: {_jingle}");
            if (open && !_jingle && Portals) Game.Sound.PlayEffect(Jingle);
        }
    }

    private void Tree(bool rests)
    {
        var m = Game.Memory;
        for (int k = 0; k < 16; k++)
        {
            byte before = _kept[k], now = m.Get_sprite_state(k) == 0 ? (byte)0 : m.Get_sprite_E(k);
            _kept[k] = now;
            if (before == 0 || now != 0 || !_bump || _hop || m.Get_sprite_state(k) == 0 || m.Get_sprite_stunned(k) < 0xF0) continue;
            if (KlangTest.On) ctx.Log($"BAUM Figur {k} ({m.Get_sprite_type(k):X2}) faellt heraus, Ton vom Spiel: {_hop}");
            if (Trees && !rests) Game.Sound.PlayEffect(Hop);
        }
    }

    private void Hole(bool rests)
    {
        var m = Game.Memory;
        bool plays = m.main_module_index == 7 && m.submodule_index == 0;
        for (int k = 0; k < 10; k++)
        {
            byte kind = m.Get_ancilla_type(k);
            int tile = m.Get_ancilla_tile_attr(k);
            if (plays && kind == 0 && _kinds[k] is Bomb or Block && _used[k] == 0 && (tile == 0x20 || (tile & 0xF0) == 0xB0 && tile is not (0xB6 or 0xBC)))
            {
                if (KlangTest.On) ctx.Log($"LOCH {(_kinds[k] == Bomb ? "Bombe" : "Block")} {k}, Kachel {tile:X2}");
                if (Holes && !rests && m.sound_effect_1 == 0) m.sound_effect_1 = (byte)(Falls | (s_pan == null ? 0 : Convert.ToInt32(s_pan.Invoke(null, [k]))));
            }
            _kinds[k] = plays ? kind : (byte)0;
            _used[k] = m.Get_ancilla_item_to_link(k);
        }
    }
}
