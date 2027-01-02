using Microsoft.Xna.Framework;
using System.Reflection;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Das Speichermenue des GBA (Text 390, Europa 75C68 bis 76770): Fortsetzen, Speichern, Standby. Speichern fragt nach, schreibt den Spielstand und laesst dann weiterspielen oder beenden
/// (75D10, 75EA0, 75DA0); das SNES kann nur Weiterspielen oder Speichern und Ende (Messaging.DisplaySelectMenu, Module0E_0B_SaveMenu). Standby macht den Bildschirm dunkel, bis SELECT, L und R
/// zusammen gedrueckt sind (75E1C, 76770), danach steht das Menue wieder da. Solange bleibt unter dem dunklen Bild ein leeres Textfenster offen: So steht das Spiel wirklich still. Geschrieben und beendet wird nur mit den Routinen des Spiels.
/// In Triforge oeffnet Select beim Spielen die Optionen (Player.Module07_00_PlayerControl, PortAdditions), hier das Menue wie START auf dem GBA. Die Optionen bleiben auf Escape, auf dem Kurzbefehl
/// des Spielers und auf Select im Gegenstandsmenue (Hud.Hud_NormalMenu).
/// </summary>
internal sealed class SaveMenu(ModContext ctx, Func<bool> byHud)
{
    private enum Page { None = -1, Menu, Sure, Saved, Rest, Resting, Hold }
    private static readonly int[] s_texts = { 390, 391, 392, 393, 394 };

    public bool On { get => ctx.Settings.Get("SaveMenu", byHud()); set => ctx.Settings.Set("SaveMenu", value); }

    private GbaPack _rom;
    private readonly Message[] _pages = new Message[s_texts.Length + 1];
    private Page _next = Page.None;
    private bool _end, _asleep, _music, _select, _taken, _waking;
    private int _held;

    // die Routinen des Spiels; fehlt in einer spaeteren Fassung von Triforge eine, bleibt das Menue des Spiels
    private static readonly MethodInfo s_rooms = Inner.Method("Dungeon", "Dungeon_FlagRoomData_Quadrants", 0), s_write = Inner.Method("Messaging", "SaveGameFile", 0),
        s_own = Inner.Method("DungeonStore", "IsMod", 1), s_keys = Inner.Method("DungeonStore", "SetKeys", 2);
    // so schreibt auch Triforges Pausenmenue (GameSave.Save): Herzen nach der Tabelle, vor Agahnims Fall ohne Kennung der Schattenwelt, ohne die Begleiter 6, 9, 10 und 13; gleich danach gilt wieder alles
    private static readonly MethodInfo s_as = Type.GetType("Triforge.Engine.GameSave, Triforge.Engine")?.GetMethod("AsWritten", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, new[] { typeof(Func<bool>) });
    private static readonly bool s_able = s_rooms != null && s_write != null && s_own != null && s_keys != null && s_as != null;

    /// <summary>Standby: das Bild ist dunkel.</summary>
    public static bool Dark { get; private set; }

    private bool Ready => On && s_able && _rom != null && !Abroad.Now && Written(Page.Menu) != null;
    private static bool MaySave => Game.Memory.sram_progress_indicator != 0;                // vor dem ersten Schwert speichert das SNES-Spiel nicht
    private string Written(Page page) => _rom?.Asked(s_texts[(int)page], GbaContentsMod.Language);

    public void Set(GbaPack rom) => _rom = rom;

    public void Start()
    {
        for (int i = 0; i < s_texts.Length; i++) { var page = (Page)i; _pages[i] = Game.Texts.Add(() => Written(page) ?? ""); }
        _pages[(int)Page.Hold] = Game.Texts.Add(() => " ");
        Game.Events.Text.Closed.Subscribe(e => { int i = Array.FindIndex(_pages, p => p.Id == e.Message.Id); if (i >= 0) Answer((Page)i, e.Answer); });
        Game.Events.Input.Read.Subscribe(Read, HandlerOrder.Last);
        Game.Events.Sound.EffectPlaying.Subscribe(e => { if (_asleep) e.Cancel = true; });
        Game.Ui.Hud.AddFixed(p => { if (_asleep) p.Fill(new Rectangle(0, 0, p.Width, p.Height), Color.Black); });
    }

    private void Answer(Page page, int answer)
    {
        if (KlangTest.On) ctx.Log($"SPEICHERMENUE {page}: {answer}");
        switch (page, answer)
        {
            case (Page.Menu, 1): _next = Page.Sure; break;
            case (Page.Menu, 2): _next = Page.Rest; break;
            case (Page.Sure, 0): Save(); _next = Page.Saved; break;
            case (Page.Sure, _): _next = Page.Menu; break;
            case (Page.Saved, 1): _end = true; break;
            case (Page.Rest, 1): _next = Page.Resting; break;
            case (Page.Rest, _): _next = Page.Menu; break;
            case (Page.Resting, _): Sleep(true); _next = Page.Hold; break;
            case (Page.Hold, _): Sleep(false); _next = Page.Menu; break;
        }
    }

    // wie BEFFC: erst was das Spiel sonst beim Verlassen von Raum und Dungeon festhaelt (gesehene Viertel, Schluessel), dann der Spielstand. Dieselben Schritte wie Messaging.Death_Func15
    private void Save()
    {
        var m = Game.Memory;
        if (m.player_is_indoors != 0) s_rooms.Invoke(null, null);
        int palace = m.cur_palace_index_x2 & 255;
        object As(object value, MethodInfo of, int i) => Convert.ChangeType(value, of.GetParameters()[i].ParameterType);
        if ((bool)s_own.Invoke(null, new[] { As(palace, s_own, 0) })) s_keys.Invoke(null, new[] { As(palace, s_keys, 0), As(m.link_num_keys, s_keys, 1) });
        else if (palace != 255) m.Set_link_keys_earned_per_dungeon((palace == 2 ? 0 : palace) >> 1, m.link_num_keys);
        s_as.Invoke(null, new object[] { (Func<bool>)(() => { s_write.Invoke(null, null); return true; }) });
        if (KlangTest.On) ctx.Log($"GESPEICHERT Schluessel {m.link_num_keys}, Dungeon {palace:X2}");
    }

    public void Frame()
    {
        if (_asleep && (Game.Memory.main_module_index < 6 || Game.World.IsPlaying && _next == Page.None)) Forget();      // das Fenster ist weg, ohne dass jemand geweckt hat
        if (!Game.World.IsPlaying) return;
        if (_end) { End(Game.Memory); return; }
        if (_next == Page.None) return;
        Game.Texts.Show(_pages[(int)_next].Id);
        _next = Page.None;
    }

    // "Spiel beenden": was das Spiel nach "Speichern und Ende" tut (Messaging.Module0E_0B_SaveMenu); Modul 17 speichert und geht zum Titel
    private void End(GameMemory m)
    {
        _end = false;
        (m.sound_effect_ambient, m.main_module_index, m.submodule_index, m.subsubmodule_index) = (15, 0x17, 1, 0);
        m.Set_index_of_changable_dungeon_objs(0, 0);
        m.Set_index_of_changable_dungeon_objs(1, 0);
    }

    private void Sleep(bool on)
    {
        if (_asleep == on) return;
        if (on) _music = Game.Sound.MusicOff;
        (_asleep, _waking, Dark, _held) = (on, false, on, 1);
        Game.Sound.MusicOff = on || _music;
        if (KlangTest.On) ctx.Log($"STANDBY {(on ? "dunkel" : "wieder da")}");
    }

    // im Standby kommt keine Taste ins Spiel; SELECT, L und R zusammen wecken es
    private void Read(InputArgs e)
    {
        const Buttons wake = Buttons.Select | Buttons.L | Buttons.R;
        if (_asleep)
        {
            _waking |= (e.Held & wake) == wake && _next == Page.None;
            e.Held = _waking && (_held ^= 1) == 0 ? Buttons.A : Buttons.None;             // geweckt: A schliesst das leere Fenster
            return;
        }
        if (_held > 0) _held = (e.Held & (wake | Buttons.A)) != 0 ? 1 : 0;                // erst alles loslassen
        if (_held > 0) e.Held = Buttons.None;
        bool select = (e.Held & Buttons.Select) != 0;
        if (select && !_select && _next == Page.None && !_end && Ready && MaySave && Game.World.IsPlaying && Game.Link.CanOpenMenu) (_next, _taken) = (Page.Menu, true);
        _select = select;
        _taken &= select;
        if (_taken) e.Held &= ~Buttons.Select;
    }

    public void Forget() { (_next, _end) = (Page.None, false); Sleep(false); }
}
