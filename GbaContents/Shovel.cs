using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Link behaelt die Schaufel, wenn er die Floete bekommt. In der ROM haben beide ihre eigene Stelle im Spielstand (Europa 332 und 32E) und ihren eigenen Platz im Inventar;
/// im SNES-Spiel liegen sie auf einer Stelle, und die Floete ueberschreibt die Schaufel. Deshalb ist sie ab dann ein Gegenstand der Mod: Triforge merkt ihn sich in der
/// Spieldatei, zeigt ihn im Feld der Anzeige und auf seiner Seite im Inventar. Gegraben wird mit dem Ablauf des Spiels.
/// </summary>
internal sealed class Shovel(ModContext ctx, Icons icons, Digging digging) : ModItemType
{
    private const int Item = 13, OnY = 0x202, OnX = 0x656, Picture = 0xD0;      // die erste Kachel der Schaufel in der Tafel der Symbole
    private const string Kept = "ShovelButtons";
    private static readonly Buttons[] s_more = { Buttons.X, Buttons.L, Buttons.R };

    private bool? _other;                    // die Mod "Keep The Shovel" laeuft mit: dann macht sie es
    private bool _dug;                       // im letzten Bild hatte Link noch die Schaufel und nicht die Floete
    private int _bound;
    private ModImage _snes, _gba;

    public override string Id => "Shovel";
    public override string Name => GbaContentsMod.Language.StartsWith("de") ? "SCHAUFEL" : "SHOVEL";
    public override ModImage Icon => icons.On ? _gba ??= icons.Picture(Picture) : _snes ??= Game.Items[ItemId.Flute].IconAt(1, true);

    /// <summary>Der Schalter im Menue: neuer Inhalt, ab Werk an.</summary>
    public bool On { get => ctx.Settings.Get("KeepShovel", true); set => ctx.Settings.Set("KeepShovel", value); }

    public bool Free => !(_other ??= Game.Mods.IsRunning("KeepTheShovel", null));

    /// <summary>Link hat sie neben der Floete.</summary>
    public bool There => Game.Items.Mods.Has(this);

    public void Start() => Game.Events.Input.Read.Subscribe(Read, HandlerOrder.Last);
    public void Forget() => _gba = null;

    public override void Use(ItemUse use)
    {
        digging.Begin();
        bool digs = Game.Link.Dig();
        if (Game.Launch.Has("GBA_TEST") || Game.Launch.Has("GBA_ZEIGE")) ctx.Log($"SCHAUFEL benutzt, graebt: {digs}");
    }

    // Triforges Einstellung "Gegenstaende auf L und R": L und R benutzen, was darauf liegt, und wechseln sonst der Reihe nach, was auf Y liegt.
    // Von der Schaufel einer Mod weiss das Spiel dabei nichts: sie kommt in der Reihe gleich hinter der Floete, mit der sie dort einen Platz teilt
    private static bool Shoulders => (Game.Memory.Byte(0x64C) & 2) != 0;

    private void Read(InputArgs e)
    {
        var way = e.Held & (Buttons.L | Buttons.R) & ~_before;       // nicht Pressed: was wir dem Spiel vorenthalten, gaelte im naechsten Bild als neu gedrueckt
        _before = e.Held & (Buttons.L | Buttons.R);
        _eaten &= e.Held;                                            // was hier schon galt, sieht das Spiel bis zum Loslassen nicht
        e.Held &= ~_eaten;
        if (way is not (Buttons.L or Buttons.R) || !There || !Shoulders || !Game.World.IsPlaying) return;
        var m = Game.Memory;
        int slot = way == Buttons.L ? OnX + 1 : OnX + 2;
        void Eat() { _eaten |= way; e.Held &= ~way; }
        if (IsOn(slot)) { Eat(); Use(null); return; }
        if (m.Byte(slot) != 0) return;
        bool onY = IsOn(OnY), next = way == Buttons.R;
        if (!onY && next && m.Byte(OnY) == Item) { Eat(); Game.Items.Mods.Equip(this); m.sound_effect_2 = 32; }
        else if (onY)
        {
            Game.Items.Mods.Equip(null);
            m.SetByte(OnY, Item);
            if (!next) { Eat(); m.sound_effect_2 = 32; }
        }
        else if (!next) (_back, _wait) = (m.Byte(OnY), 3);
    }
    private Buttons _before, _eaten;
    private int _back, _wait;                // mit L zurueck: was davor auf Y lag, und wie lange auf den Wechsel zu warten ist

    public void Frame()
    {
        if (!Game.World.IsPlaying) { _dug = false; return; }
        var m = Game.Memory;
        if (_back != 0)
        {
            bool turned = m.Byte(OnY) != _back;
            if (turned && There && m.Byte(OnY) == Item && Game.Items.Mods.Equipped == null) Game.Items.Mods.Equip(this);
            if (turned || --_wait == 0) _back = 0;
        }
        bool flute = m.link_item_flute is 2 or 3, wanted = flute && On && Free;
        if (wanted != There)
        {
            // eben hat er noch damit gegraben: sie bleibt auf ihrem Knopf, wie auf dem GBA
            bool held = _dug && m.Byte(OnY) == Item && Game.Items.Mods.Equipped == null;
            if (wanted) Game.Items.Mods.Give(this); else { Game.Items.Mods.Take(this); ctx.FileData.Set(Kept, 0); }
            if (wanted && held) Game.Items.Mods.Equip(this);
            ctx.Log(wanted ? "Die Schaufel bleibt neben der Floete" : "Die Schaufel ist wieder weg");
        }
        _dug = m.link_item_flute == 1;
        // X, L und R merkt sich Triforge fuer Gegenstaende einer Mod nicht
        int kept = There ? ctx.FileData.Get(Kept, 0) : 0;
        for (int i = 0; i < s_more.Length; i++)
        {
            if ((kept >> i & 1) != 0 && m.Byte(OnX + i) != 0) ctx.FileData.Set(Kept, kept &= ~(1 << i));       // dort liegt inzwischen etwas anderes
            if ((kept >> i & 1) != (_bound >> i & 1)) Game.Items.Mods.Bind(s_more[i], (kept >> i & 1) != 0 ? this : null);
        }
        _bound = kept;
    }

    /// <summary>Sie liegt auf diesem Knopf (die Stelle im Speicher, an der das Spiel seinen Gegenstand dafuer hat).</summary>
    public bool IsOn(int slot) => There && (slot == OnY ? Game.Items.Mods.Equipped == this : (ctx.FileData.Get(Kept, 0) >> slot - OnX & 1) != 0);

    public void Put(int slot)
    {
        if (slot == OnY) { Game.Memory.SetByte(OnY, Item); Game.Items.Mods.Equip(this); return; }
        Game.Memory.SetByte(slot, 0);
        ctx.FileData.Set(Kept, ctx.FileData.Get(Kept, 0) | 1 << slot - OnX);
    }

    public void Remove(int slot)
    {
        if (!IsOn(slot)) return;
        if (slot == OnY) Game.Items.Mods.Equip(null); else ctx.FileData.Set(Kept, ctx.FileData.Get(Kept, 0) & ~(1 << slot - OnX));
    }
}
