using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Der Eingang an der Pyramide und der Tuersteher im ersten Raum. Figur, Farben und Text kommen aus der ROM; hier stehen nur Orte und Ablauf.
/// </summary>
internal sealed class Doorkeeper
{
    private const AreaId Pyramid = (AreaId)0x5B;
    private const int CrackX = 45, CrackY = 28;              // die Mauerspalte, zwei Kacheln breit
    private static readonly int[] s_crack = { 0xDB4, 0xDB5 };  // das aufgesprengte Loch des Spiels
    private const int Price = 20;
    private const string PaidKey = "TuersteherBezahlt";

    private readonly ModContext _ctx;
    private readonly Nameplate _plate;
    private EntranceId? _entrance;
    private Exit _outside;
    private RoomId _room;
    private PersonLook _look;
    private string _name;
    private GbaRom.Speech _offer;
    private string _asks, _refuse, _thanks, _reject;     // Wort fuer Wort aus der ROM; _asks: null, wenn die Fassung keine lesbaren Texte hat
    private bool _asking;
    private Person _person;

    public Doorkeeper(ModContext ctx, Nameplate plate)
    {
        _ctx = ctx; _plate = plate;
        Game.Events.Text.Closed.Subscribe(e => Closed(e.Answer));
    }

    /// <summary>Er steht im Weg.</summary>
    public bool IsThere => _person is { Exists: true };
    internal bool Free;                     // Testlauf: er bleibt weg
    /// <summary>
    /// Wen er durchlaesst. Im Original (Europa 112AC8): wer Ganon besiegt und Four Swords geschafft hat. Four Swords gibt es hier nicht, an seine Stelle tritt
    /// auf Wunsch des Nutzers die Aufgabe des Holzfaellers.
    /// </summary>
    internal Func<bool> Worthy = () => true;
    internal Func<bool> Earned = () => true;          // ohne die Testhilfe
    internal Action Admits = () => { };
    internal bool Fair => Earned();
    public bool Paid
    {
        get => _ctx.FileData.Get(PaidKey, 0) != 0;
        set => _ctx.FileData.Set(PaidKey, value ? 1 : 0);
    }

    /// <summary>Nach dem Lesen der ROM.</summary>
    public void Set(RoomId room, GbaPack rom)
    {
        _room = room;
        _look = new PersonLook(new ModImage(16, 24, rom.Doorkeeper(), 16, 24), 16, 24, 1);
        string language = GbaContentsMod.Language;
        _offer = rom.Text(254, language);
        _asks = rom.Exact(254, language);
        _refuse = rom.Exact(256, language);
        _thanks = rom.Exact(422, language);
        _reject = rom.Exact(421, language);
        _name = rom.Title(416, language) ?? (language == "de" ? "Palast der vier Schwerter" : "Palace of the Four Sword");
        // japanische ROM: eigene Zeichentabelle, noch nicht lesbar; dafuer kurze eigene Saetze
        bool german = language == "de";
        if (_offer?.Answers.Length != 2) _offer = german ? new("20 Rubine, und ich verrate dir etwas.", new[] { "Bezahlen", "Nein" }) : new("Pay me 20 Rupees and I will tell you something.", new[] { "Pay", "No" });
        _refuse ??= german ? "Dann eben nicht." : "Then forget it.";
        _thanks ??= german ? "Danke. Der Weg ist frei." : "Thanks. The way is free.";
        _reject ??= german ? "Du bist noch nicht so weit. Komm wieder, wenn du ein wahrer Held bist." : "You are not ready yet. Come back as a true hero.";
        if (_entrance == null) { _entrance = Game.World.Entrances.Add(room, 15, Game.Launch.Has("GBA_TUER") ? int.Parse(Game.Launch.Get("GBA_TUER")) : 30, DungeonId.None); Game.World.Entrances[_entrance.Value].Music = Tones.Palace; Crack(); }
        if (_outside == null)
        {
            _outside = Game.World.Exits.Add(Pyramid, CrackX, CrackY + 1);
            var to = _outside.Values.ToArray();
            // Der Ausgang der ROM (Tabelle 14F2F0, Satz 80, Raum 88): Link 8D8, 7B8, Mitte des Bilds 8DD, 7C9. Vor Raeumen bis 123 setzt sie ihn noch
            // 16 Punkte hoeher (775A0): er beginnt verdeckt hinter der Mauer und kommt 19 Punkte heraus
            (to[4], to[5]) = (0x7B8 - 16, 0x8D8);
            foreach (var (view, camera, middle) in new[] { (2, 6, 0x7C9 - 112), (3, 7, 0x8DD - 128) }) { to[camera] += middle - to[view]; to[view] = middle; }
            _ctx.Log("Ausgang " + string.Join(",", _outside.Values) + " -> " + string.Join(",", to));
            _outside.Set(to);
        }
        Game.World.Rooms[room].Exit = _outside;
    }

    // Die Routine der ROM setzt das Loch bei jedem Laden der Pyramide, ohne Bedingung: es ist immer da
    private void Crack()
    {
        for (int i = 0; i < 2; i++) Game.World.Areas[Pyramid].SetTile(CrackX + i, CrackY, s_crack[i]);
    }

    /// <summary>Jedes Bild im Freien: Link laeuft nach oben in die Spalte.</summary>
    public void Outdoors()
    {
        EndBurst(false);
        if (_entrance is not { } entrance || Game.World.Area != Pyramid) return;
        Cover();                                                        // auch waehrend sich das Bild schliesst
        if (!Game.World.IsPlaying) return;
        if (Game.Link.Facing != Facing.Up || Game.Memory.link_player_handler_state != 0 || Game.Memory.link_auxiliary_state != 0) return;
        int x = Game.Link.X - Left - CrackX * 16, y = Game.Link.Y - Top - CrackY * 16;    // im Verhaeltnis zur Spalte
        if (x is < 2 or > 14 || y is < -23 or > -8) return;
        Game.World.EnterEntrance(entrance);
    }

    /// <summary>
    /// Der Spiegel bringt Link an den Eingang des Palasts. Triforge merkt sich bei jedem Raumwechsel den neuen Raum als Eingang; hier wird wieder
    /// der Eingang an der Pyramide eingetragen, ohne hineinzugehen.
    /// </summary>
    public void Return()
    {
        if (_entrance is not { } entrance || !Game.World.IsPlaying) return;
        var m = Game.Memory;
        byte module = m.main_module_index;
        Game.World.EnterEntrance(entrance);
        m.main_module_index = module;
        m.submodule_index = m.subsubmodule_index = 0;
    }

    private ModImage _wall;

    // Die Mauer ueber dem Loch liegt im Original ueber Link: dieselben Kacheln, wie sie gerade zu sehen sind, noch einmal vor ihm
    private void Cover()
    {
        const int wide = 32, high = 32;
        int left = Left + CrackX * 16, top = Top + CrackY * 16 - high;
        if (Math.Abs(Game.Link.X - left - 8) > 24 || Game.Link.Y - top is < 0 or > 40) return;
        if (_wall == null)
        {
            if (Game.Memory.main_module_index is not (9 or 16) || (Game.Memory.INIDISP_copy & 15) == 0) return;       // vorher stehen dort noch die Kacheln des Palasts
            var picture = new uint[wide * high];
            for (int y = 0; y < high; y += 8)
                for (int x = 0; x < wide; x += 8)
                {
                    if (Game.World.Tiles.ShownAt(left + x, top + y, TileLayer.Ground) is not { } tile) return;
                    for (int p = 0; p < 64; p++) picture[(y + p / 8) * wide + x + p % 8] = tile[p % 8, p / 8];
                }
            if (Game.Launch.Has("GBA_MAGENTA")) Array.Fill(picture, 0xFFFF00FF);
            _wall = new ModImage(wide, high, picture);
        }
        Game.Graphics.DrawWorldStanding(_wall, 0, left, top - 1, top + 96, 3);      // Figuren zeichnet das Spiel ein Pixel tiefer als den Hintergrund
    }

    private const int Left = 3 * 512, Top = 3 * 512;                  // das Gebiet auf der Oberwelt

    /// <summary>Link ist im ersten Raum angekommen.</summary>
    public void Arrive()
    {
        if (Game.Launch.Has("GBA_STORY")) _ctx.Log($"ANKUNFT Link {Game.Link.X & 511},{Game.Link.Y & 511} {Game.Memory.main_module_index}/{Game.Memory.submodule_index}");
        _person = null;
        EndBurst(false);
        if ((Game.Link.X & 511) == 240 && (Game.Link.Y & 511) > 400) 
        {
            Game.Link.X += 8;     // die Tuer liegt zwischen zwei 16er-Kacheln
            Game.Memory.BG2HOFS_copy2 = Game.Memory.BG1HOFS_copy2 = (ushort)((Game.Link.X & ~511) + 128);       // sonst springt die Kamera erst nach der Blende in die Mitte des Raums, und der Tuersteher ist ein Bild lang doppelt zu sehen
        }
        // Aufnahme des Originals (1:50:55 bis 1:51:15): nach jedem Eintreten, auch mit dem Spiegel, steht er wieder da und nimmt noch einmal 20 Rubine
        if ((Game.Link.Y & 511) > 400) Paid = false;
        if ((Game.Link.Y & 511) > 440) _plate.Show(_name);              // durch den Eingang oder mit dem Spiegel; auch dann erscheint der Schriftzug noch einmal (1:49:00)
        int left = Game.Link.X & ~511, top = Game.Link.Y & ~511;
        if (Lumberjack.Clear(left + 248, top + 384)) Paid = false;      // in dem geladenen Augenblick stand er noch da
        if (Paid || Free) return;
        _person = Game.Actors.Spawn(_look, left + 248, top + 384, Facing.Down);
        if (_person == null) { _ctx.LogWarning("Der Tuersteher hat keinen Platz bekommen."); return; }
        _person.IsSolid = true;
        _person.LooksAtLink = false;
        _person.Stay();
        _person.Talked.Subscribe(Talk);
    }

    private void Talk()
    {
        if (_asks == null) { Game.Texts.Ask(_offer.Text, _offer.Answers, Answered); return; }
        _asking = true;
        Game.Texts.Show(_asks);
    }

    private void Closed(int answer) { if (!_asking || answer < 0) return; _asking = false; Answered(answer); }

    private void Answered(int answer)
    {
        if (answer != 0 || Game.Link.Rupees < Price) { Game.Texts.Show(_refuse); return; }
        if (Game.Launch.Has("GBA_HOLZ")) _ctx.Log($"TUERSTEHER nimmt {Price} von {Game.Link.Rupees}, laesst durch: {Worthy()}, Ganon {Game.Memory.death_var2:X4}");
        Game.Link.Rupees -= Price;                                          // die ROM nimmt das Geld, bevor sie nachsieht, wen sie vor sich hat
        Deeds.Tell("paid");
        if (!Worthy()) { Game.Texts.Show(_reject); return; }
        Paid = true;
        Admits();
        if (Fair) Deeds.Tell("hero");
        Game.Texts.Show(_thanks);
        _leaving = 1;
    }

    private int _leaving;
    private Ancilla _burst;

    // wie in der Aufnahme des Originals: die Explosion der Bombe, hier ohne Zuender und ohne Schaden
    private void Burst(int x, int y)
    {
        _burst = Game.Effects.PlaceBomb();
        if (_burst == null) { Game.Effects.BossExplosion(_person.Sprite); return; }
        _burst.X = x + 8;
        _burst.Y = y + 12;
        Game.Memory.ancilla_arr3[_burst.Slot] = 1;                        // die Zuendschnur ist abgebrannt
        _safe = Game.Memory.link_disable_sprite_damage;
        Game.Memory.link_disable_sprite_damage = 1;
        // der GBA zeichnet sie weiss und tuerkis; die Toene sind aus der Aufnahme des Nutzers gemessen. Sonst nutzt hier nichts die orange Farbreihe
        _colors = Enumerable.Range(0, 7).Select(i => Game.Memory.Get_main_palette_buffer(Orange + i)).ToArray();
        if (Game.Launch.Has("GBA_STORY")) _ctx.Log("Explosion beginnt, Farben: " + string.Join(" ", _colors.Select(c => c.ToString("X4"))));
        Game.Memory.Set_main_palette_buffer(Orange + 1, Color(6, 19, 16));      // statt rot: der Rand
        Game.Memory.Set_main_palette_buffer(Orange + 5, Color(21, 31, 28));     // statt gelb
        Game.Memory.Set_main_palette_buffer(Orange + 6, Color(14, 25, 22));     // statt orange
        Game.Memory.flag_update_cgram_in_nmi = 1;
    }

    private const int Orange = 128 + 16 + 1;
    private static ushort Color(int r, int g, int b) => (ushort)(r | g << 5 | b << 10);
    private ushort[] _colors;
    private byte _safe;

    private void EndBurst(bool here)
    {
        if (_burst == null) return;
        _burst = null;
        Game.Memory.link_disable_sprite_damage = _safe;
        if (here)                                                         // sonst hat der naechste Ort seine Farben schon geladen
        {
            for (int i = 0; i < 7; i++) Game.Memory.Set_main_palette_buffer(Orange + i, _colors[i]);
            Game.Memory.flag_update_cgram_in_nmi = 1;
            if (Game.Launch.Has("GBA_STORY")) _ctx.Log("Explosion vorbei, Farben: " + string.Join(" ", Enumerable.Range(0, 7).Select(i => Game.Memory.Get_main_palette_buffer(Orange + i).ToString("X4"))));
        }
    }

    /// <summary>Jedes Bild: nach dem Dank verschwindet er.</summary>
    public void Frame()
    {
        // in der Aufnahme endet sie nach dem Ring, ohne den Rauch der Bombe (ab Schritt 6)
        if (_burst is { Exists: true } && Game.Memory.ancilla_item_to_link[_burst.Slot] >= 6) _burst.Remove();
        if (_burst is { Exists: false }) EndBurst(true);
        if (_leaving == 0 || Game.Memory.main_module_index == 14) return;         // 14: ein Textfeld ist offen
        if (_leaving++ < 6) return;
        _leaving = 0;
        if (!IsThere) return;
        Burst(_person.X, _person.Y);
        _person.Remove();
        _person = null;
    }
}
