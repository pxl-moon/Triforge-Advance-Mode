using System.Collections.Concurrent;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Wahlweise der Klang des GBA im ganzen Spiel: Links Stimme, die Toneffekte und die Musik, jedes fuer sich. Alles wird aus der ROM des Spielers
/// erzeugt (GbaSound), beim ersten Einschalten und nebenher; bis ein Ton fertig ist, klingt der des SNES-Spiels. Welcher Ton wohin gehoert, steht in
/// der ROM: Toneffekte ueber die Stellen, an denen beide Fassungen dasselbe tun, Musik ueber die Eingangstabelle (152690, Byte 40) und die Ablaeufe.
/// </summary>
internal sealed class GbaSounds(ModContext ctx)
{
    // SNES-Ton 101 bis 13F und 201 bis 23F: Nummer der ROM, FF = gibt es dort nicht
    private const string
        First = "65 66 67 68 6F 09 1B 1C 1D 28 1E 29 2B 20 1F 21 22 24 2E 14 15 31 32 33 34 3C 3D 3E 0A 70 6B 6A 0D 3A 1A 0E 16 FF FF 6C 71 25 50 0F 26 35 36 60 27 17 4C 4A 2D 30 19 FF FF FF FF 40 FF FF FF",
        Second = "2A 0C 76 51 61 52 57 53 54 72 6E 41 6D 10 7A 42 43 44 0B 13 37 38 55 39 58 7C 7B 56 26 62 FF 45 78 79 69 46 3B 2C 59 5A 5B 5C 11 5F 47 48 12 5D 63 77 FF FF FF 5E FF FF FF FF FF FF FF FF FF";

    // Links Stimme (Spieler 0E des Treibers): 00 bis 03 seine vier Schwerter mit je drei Rufen reihum, dann Sprung, Drehattacke, Sturz, Treffer, Ende
    private const int Swing = 0x00, Hop = 0x04, Spin = 0x05, Fall = 0x06, Hurt = 0x07, Dying = 0x08, Calls = 3;

    /// <summary>
    /// Je Stueck des SNES das Stueck der ROM, ab welchem Bild es sich wiederholt und wie lang eine Runde ist (0: es endet von selbst, dann nach so vielen
    /// Bildern). Abgelesen an den Zeigern der Spuren im Treiber, in allen drei Fassungen gleich (Werkzeug/schleifen).
    /// </summary>
    private static readonly Dictionary<int, (int Piece, int From, int Round)> s_music = new()
    {
        [0x01] = (0x28, 400, 0), [0x02] = (0x07, 421, 2102), [0x03] = (0x03, 412, 1235), [0x04] = (0x0C, 0, 1490), [0x05] = (0x0B, 0, 1217), [0x06] = (0x02, 823, 2880),
        [0x07] = (0x08, 420, 5347), [0x08] = (0x18, 300, 0), [0x09] = (0x0E, 421, 3574), [0x0A] = (0x19, 700, 0), [0x0B] = (0x1A, 23, 1422), [0x0C] = (0x16, 80, 524),
        [0x0D] = (0x0F, 418, 2818), [0x0E] = (0x15, 113, 1200), [0x0F] = (0x01, 660, 0), [0x10] = (0x09, 728, 4655), [0x11] = (0x05, 1896, 2451), [0x12] = (0x04, 469, 936),
        [0x13] = (0x17, 630, 0), [0x14] = (0x0A, 886, 1416), [0x15] = (0x0D, 239, 637), [0x16] = (0x10, 403, 2618), [0x17] = (0x13, 0, 1137), [0x18] = (0x04, 469, 936),
        [0x19] = (0x06, 2894, 2541), [0x1A] = (0x11, 367, 1678), [0x1B] = (0x14, 145, 1423), [0x1C] = (0x12, 30, 1732), [0x1D] = (0x1B, 300, 0), [0x1E] = (0x1C, 235, 1731),
        [0x1F] = (0x1D, 270, 1785), [0x20] = (0x1E, 345, 2286), [0x21] = (0x1F, 13860, 0), [0x22] = (0x20, 13890, 0),
    };
    private static readonly int[] s_palace = { 0x16, 0x15, 0x21, 0x22 };       // was im Palast und im Ende danach laeuft

    // Das Lied des Titels ist im SNES-Spiel ein Stueck, auf dem GBA sind es zwei: 28 beim Triforce, und 01, sobald das Schwert bereitliegt (12F70C, am Ende von Schritt 5)
    private const int Title = 0x01, TitleSword = 0x0F, Appearing = 5, Falling = 6;
    private const int TitleLength = 600;             // so lange klingt das zweite Stueck, in Bildern (9,5 Sekunden und etwas Luft)
    private int _step, _staying;

    private const int Settle = 90;                  // etwas spaeter zurueckspringen: dann ist der Anlauf verklungen und die Naht liegt mitten im Stueck
    private const float Loud = 0.5f, Aside = 0.6f;  // so laut wie die Toene des SNES-Spiels (Mittel ueber alle Paare gemessen)

    private readonly byte[] _first = Convert.FromHexString(First.Replace(" ", "")), _second = Convert.FromHexString(Second.Replace(" ", ""));
    private readonly ConcurrentDictionary<string, bool> _done = new();
    private readonly ConcurrentQueue<string> _todo = new();
    private readonly HashSet<string> _asked = new();
    private readonly Dictionary<int, string> _playing = new();       // welche Stuecke gerade ersetzt sind
    private GbaPack _pack;
    private ToneGroups _groups;
    private int _workers, _call;
    private bool _here;

    public bool Voice { get => Get("GbaVoice"); set => Put("GbaVoice", value); }
    public bool Effects { get => Get("GbaEffects"); set => Put("GbaEffects", value); }
    public bool Music { get => Get("GbaMusic"); set => Put("GbaMusic", value); }
    /// <summary>Unterpunkt der Musik: nur im Palast der vier Schwerter und im Ende, das auf ihn folgt.</summary>
    public bool OnlyPalace { get => Get("GbaMusicPalace"); set => Put("GbaMusicPalace", value); }

    /// <summary>Die Spielstand-Auswahl hat auf dem GBA ihr eigenes Lied (Nummer 193 des Startprogramms), die Melodie des Feenbrunnens neu gesetzt; das SNES spielt dort das Lied des Brunnens.</summary>
    public Func<bool> Select { get; set; }
    public void Again() => Prepare();
    private const int Fairy = 0x0B, SelectFrom = 142, SelectRound = 1440;       // 72 Takte Anlauf bei wechselndem Tempo, dann 768 Takte bei Tempo 80 (150 Takte je Bild)
    private const string SelectName = "auswahl";
    private bool _select;

    // welches der beiden Stuecke gerade hinter dem Lied des Feenbrunnens steht; gewechselt wird nur, wenn es nicht laeuft
    private bool Selecting()
    {
        int module = Game.Memory.main_module_index;
        bool wanted = Music && !OnlyPalace && Select?.Invoke() == true && _done.ContainsKey(SelectName) && module <= 4;
        if (wanted != _select && ((int)Game.Sound.LastMusic != Fairy || module <= 4)) _select = wanted;
        return _select;
    }

    // ---------------------------------------------------------------- die Optionen in der Spielstand-Auswahl

    private static readonly int[] s_desk = { 0x3D, 0x3E, 0x44 };                       // Toene des Startprogramms: Zeiger, uebernommen, der Kasten faehrt
    private static string DeskName(int number) => $"s{number:X2}";
    /// <summary>Ein Ton der Spielstand-Auswahl; false: es gibt ihn (noch) nicht, oder es klingt wie auf dem SNES.</summary>
    public bool Desk(int number) => Effects && _pack != null && _done.ContainsKey(DeskName(number)) && Game.Sound.PlayEffectAt(_pack.Tone(DeskName(number)), 0, Loud);

    /// <summary>Ist die Optionsseite offen? Dann verstummt das Lied der Auswahl wie auf dem GBA in 48 Bildern, bleibt stehen und kommt danach ebenso wieder.</summary>
    public Func<bool> Quiet { private get; set; }
    private const int Fade = 48;
    private static readonly System.Reflection.FieldInfo s_loud = Inner.Field("Audio", "s_modVolume"), s_at = Inner.Field("Audio", "s_modPos");
    private int _faded, _stands = -1;
    private float _full;
    private void Fading(bool select)
    {
        if (s_loud?.FieldType != typeof(float) || s_at?.FieldType != typeof(int)) return;
        bool plays = (int)Game.Sound.LastMusic == Fairy;
        int to = plays && select && Quiet?.Invoke() == true ? Fade : 0;
        if (_faded == 0) { if (to == 0) return; _full = (float)s_loud.GetValue(null); }
        // inzwischen laeuft ein anderes Lied: seine Lautstaerke ist schon die richtige
        if (!plays) { _faded = 0; return; }
        _faded = select ? _faded + Math.Sign(to - _faded) : 0;
        s_loud.SetValue(null, _full * (1f - _faded / (float)Fade));
        if (_faded < Fade) _stands = -1;
        else if (_stands < 0) _stands = (int)s_at.GetValue(null);
        else s_at.SetValue(null, _stands);
        if (KlangTest.On && _faded % 24 == 0) ctx.Log($"AUSWAHLLIED leiser um {_faded} von {Fade}, Stelle {s_at.GetValue(null)}");
    }

    private bool Get(string key) => ctx.Settings.Get(key, false) || Game.Launch.Has("GBA_KLANG") && Game.Launch.Get("GBA_KLANG").Split(',').Contains(key);      // Testschalter: GbaVoice,GbaEffects,GbaMusic,GbaMusicPalace
    private void Put(string key, bool on) { ctx.Settings.Set(key, on); Prepare(); }

    /// <summary>Fuer das Menue: solange noch etwas entsteht, wie weit es ist.</summary>
    public string Progress => _pack != null && _asked.Count > _done.Count ? Say.Two("Die GBA-Töne entstehen aus deiner ROM: {0} von {1}", "Making the GBA sounds from your ROM: {0} of {1}", _done.Count, _asked.Count) : "";

    public void Start() => Game.Events.Sound.EffectPlaying.Subscribe(Heard);

    public void Set(GbaPack pack)
    {
        if (_pack == pack) return;
        while (_todo.TryDequeue(out _)) { }
        _done.Clear();
        _asked.Clear();
        _pack = pack;
        _groups = null;
        Prepare();
    }

    // ---------------------------------------------------------------- vorbereiten

    private void Prepare()
    {
        if (_pack == null) return;
        var names = new List<string>();
        if (Voice)
        {
            for (int sword = 0; sword < 4; sword++) for (int call = 0; call < Calls; call++) names.Add(Name(Swing + sword, call));
            for (int n = Hop; n <= Dying; n++) names.Add(Name(n));
        }
        if (Effects) names.AddRange(_first.Concat(_second).Where(n => n != 0xFF).Select(n => Name(n)));
        if (Effects && Quiet != null) names.AddRange(s_desk.Select(DeskName));
        if (Music) names.AddRange((OnlyPalace ? s_palace : s_palace.Concat(s_music.Keys)).Select(Track));
        if (Music && !OnlyPalace && Select?.Invoke() == true) names.Insert(0, SelectName);
        foreach (string name in names.Distinct()) if (_asked.Add(name)) { if (File.Exists(_pack.Tone(name))) _done[name] = true; else _todo.Enqueue(name); }
        // nebenher, damit das Spiel nicht wartet; hoechstens die Haelfte der Kerne
        for (int most = Math.Clamp(Environment.ProcessorCount / 2, 1, 4); _workers < most && _workers < _todo.Count;) { Interlocked.Increment(ref _workers); var pack = _pack; Task.Run(() => Work(pack)); }
    }

    private void Work(GbaPack pack)
    {
        try
        {
            byte[] rom = pack.Bytes();
            while (pack == _pack && _todo.TryDequeue(out string name))
            {
                Make(pack, rom, name);
                if (pack == _pack) _done[name] = true;
            }
        }
        catch (Exception e) { ctx.LogWarning($"GBA-Toene: {e.Message}"); }
        finally { Interlocked.Decrement(ref _workers); }
    }

    private static string Name(int number, int call = 0) => number < Hop ? $"{number:X2}{(char)('a' + call)}" : $"{number:X2}";
    private static string Track(int track) => $"m{s_music[track].Piece:X2}";

    private static void Make(GbaPack pack, byte[] rom, string name)
    {
        if (name == SelectName) pack.Write(name, GbaSound.RenderSelect(rom, SelectFrom + Settle + SelectRound), GbaSound.Rate * GbaSound.MusicFineness);
        else if (name[0] == 's') pack.Write(name, GbaSound.Trim(GbaSound.RenderSelect(rom, 120, 48, Convert.ToInt32(name[1..], 16))), GbaSound.Rate * GbaSound.MusicFineness);
        else if (name[0] == 'm')
        {
            var (_, from, round) = s_music.Values.First(m => m.Piece == Convert.ToInt32(name[1..], 16));
            pack.Write(name, GbaSound.Render(rom, Convert.ToInt32(name[1..], 16), GbaSound.Kind.Music, round == 0 ? from : from + Settle + round, 0, GbaSound.MusicFineness), GbaSound.Rate * GbaSound.MusicFineness);
        }
        else pack.Write(name, GbaSound.Render(rom, Convert.ToInt32(name[..2], 16), GbaSound.Kind.Effect, 480, name.Length > 2 ? name[2] - 'a' : 0), GbaSound.Rate * GbaSound.Oversample);
    }

    // ---------------------------------------------------------------- spielen

    private void Heard(EffectPlayingArgs e)
    {
        if (_pack == null || e.Cancel) return;
        int tone = (int)e.Effect;
        string name = Voice ? Cry(tone) : null;
        if (name == null && Effects) name = Same(tone);
        if (name == null || !_done.ContainsKey(name)) return;
        if (_groups == null)
        {
            _groups = new ToneGroups(GbaSound.Groups(_pack.Bytes()));
            if (!ToneGroups.Works) ctx.LogWarning("Die GBA-Geraeusche koennen sich in dieser Fassung von Triforge nicht abloesen.");
        }
        if (!_groups.Begin(Convert.ToInt32(name[..2], 16), _pack.Tone(name)))
        {
            e.Cancel = true;
            if (Game.Launch.Has("GBA_KLANG")) ctx.Log($"KLANG {tone:X3} -> {name} wartet nicht: ein anderer hat Vorrang");
            return;
        }
        if (!Game.Sound.PlayEffectAt(_pack.Tone(name), e.Side * Aside, Loud)) return;
        e.Cancel = true;
        if (Game.Launch.Has("GBA_KLANG")) ctx.Log($"KLANG {tone:X3} -> {name} M{Game.Memory.main_module_index:X} Z{Game.Memory.link_player_handler_state:X} H{Game.Memory.link_auxiliary_state:X}");
    }

    private string Same(int tone)
    {
        int n = (tone >> 8) switch { 1 => _first[(tone & 63) - 1], 2 => _second[(tone & 63) - 1], _ => 0xFF };
        return n == 0xFF ? null : Name(n);
    }

    // Wo das SNES-Spiel einen Ton auch fuer anderes nimmt, entscheidet, was Link gerade tut
    private string Cry(int tone)
    {
        var m = Game.Memory;
        if (m.main_module_index == 0x12) return tone == 0x127 ? Name(Dying) : null;
        switch (tone)
        {
            case >= 0x101 and <= 0x104 when tone == 0x100 + m.link_sword_type && (m.button_mask_b_y & 0x80) != 0 && m.button_b_frames <= 1:
                string name = Name(Swing + tone - 0x101, _call);
                _call = (_call + 1) % Calls;
                return name;
            case 0x120 when m.link_player_handler_state is 11 or 12 or 13 or 14 or 15 or 16 || m.link_player_handler_state == 6 && m.link_auxiliary_state == 2: return Name(Hop);
            case 0x223 when m.link_player_handler_state is not (8 or 9 or 10): return Name(Spin);
            case 0x21F: return Name(Fall);
            case 0x126: return Name(Hurt);
            case 0x127: return Name(Dying);
            default: return null;
        }
    }

    // Zurueck zum Titel: Triforge (1.13.0 und 1.13.2) holt dabei den Musikbefehl der letzten Zwischensicherung in den SNES-Ton zurueck, und das Lied des
    // Ortes faengt von vorn an und laeuft bis zum Triforce. Der Titel ist bis dahin still, im SNES-Spiel wie auf dem GBA; ein zweites Mal gesagt schadet es nicht
    private static void Hush()
    {
        if (Game.Memory.main_module_index == 0 && Game.Memory.last_music_control == 0 && Game.Memory.music_control == 0) Game.Sound.PlayMusic(Tones.Stop);
    }

    // Nur wenn das erste Stueck schon vom GBA ist: das Lied des SNES-Spiels bringt seinen zweiten Teil selbst mit
    private void SecondHalf()
    {
        var m = Game.Memory;
        int step = m.main_module_index == 0 ? m.submodule_index : 0, before = _step;
        _step = step;
        // das SNES-Spiel geht frueher zur Vorgeschichte ueber als das GBA: der Titel bleibt stehen, bis das Stueck aus ist
        if (_staying > 0 && (--_staying == 0 || step == 0)) { _staying = 0; Game.Ui.Title.Stays = false; }
        if (before != Appearing || step != Falling || _playing.GetValueOrDefault(Title) == null || _playing.GetValueOrDefault(TitleSword) == null) return;
        Game.Sound.PlayMusic((MusicTrack)TitleSword);
        if (!Game.Ui.Title.Stays) { Game.Ui.Title.Stays = true; _staying = TitleLength; }       // haelt ihn eine andere Mod schon, bleibt das ihre Sache
        if (Game.Launch.Has("GBA_KLANG")) ctx.Log($"KLANG Titel, zweites Stueck: {Track(TitleSword)}, davor {(int)Game.Sound.LastMusic:X2}");
    }

    private static readonly bool s_toneLog = Game.Launch.Has("GBA_TONLOG");
    private string _tone;

    // Testschalter: was Triforge gerade spielt und was im SNES-Ton steht, bei jeder Aenderung
    private void ToneLog()
    {
        const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        var game = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name == "Triforge.Game");
        Type Of(string n) => game.GetTypes().First(t => t.Name == n);
        object Field(object o, string n) => (o as Type ?? o.GetType()).GetField(n, any).GetValue(o is Type ? null : o);
        var audio = Of("Audio"); var player = Field(Field(Of("ZeldaRtl"), "Env"), "player"); var m = Game.Memory;
        string now = $"M{m.main_module_index:X2}/{(m.main_module_index == 0 ? m.submodule_index : 0):X2} zuletzt {m.last_music_control:X2} laeuft {m.music_unk1:X2} ersetzt {Field(audio, "s_replacing")} aktiv {Field(audio, "s_modActive")} gemerkt {Field(audio, "s_gameTrackDuringMod"):X2} Port {((byte[])Field(audio, "g_apu_write"))[0]:X2} Eingang {((byte[])Field(player, "InputPorts"))[0]:X2} SNES {((byte[])Field(player, "PortToSnes"))[0]:X2} RAM {((byte[])Field(player, "Ram"))[1040]:X2}";
        if (now != _tone) ctx.Log("TON " + (_tone = now));
    }

    /// <summary>Jedes Bild: die Musik einsetzen, sobald ein Stueck fertig ist, und zuruecknehmen, wenn sie nicht mehr gilt.</summary>
    public void Frame(bool palace)
    {
        if (s_toneLog) ToneLog();
        Hush();
        if (_pack == null) return;
        bool all = Music && !OnlyPalace;
        _here = palace;
        SecondHalf();
        bool select = Selecting();
        Fading(select);
        foreach (var (track, (piece, from, round)) in s_music)
        {
            string name = Track(track);
            if (track == Title && Game.Memory.main_module_index == 0 && (int)Game.Sound.LastMusic == Title) continue;       // nicht mitten im Titel: der zweite Teil faenge sonst mit dem ersten an
            bool wanted = (all || Music && _here && s_palace.Contains(track)) && _done.ContainsKey(name) && (track != Title || _done.ContainsKey(Track(TitleSword)));
            string path = wanted ? _pack.Tone(name) : null;
            int start = from;
            if (track == Fairy && select) (name, path, start) = (SelectName, _pack.Tone(SelectName), SelectFrom);
            if (_playing.GetValueOrDefault(track) == path) continue;
            if (path == null) Game.Sound.ResetMusic((MusicTrack)track);
            else if (!Game.Sound.ReplaceMusic((MusicTrack)track, path, round == 0 ? -1 : (start + Settle) * GbaSound.FrameSeconds, 1f)) ctx.LogWarning($"Musik {name} fehlt");
            _playing[track] = path;
            if (Game.Launch.Has("GBA_KLANG")) ctx.Log($"KLANG Musik {track:X2} -> {(path == null ? "SNES" : name)}");
        }
    }
}
