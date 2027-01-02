using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Das fertige Datenpaket einer GBA-ROM, abgelegt wie Triforge es mit der ROM des SNES macht: je ROM ein Ordner, benannt nach ihrer
/// Pruefsumme, darin rom.json (was es ist, und mit welchem Stand der Mod entpackt), rom.gba, das Paket und die Toene. Entpackt wird
/// einmal, bei der Wahl der ROM und nach einer neuen Fassung der Mod; sonst wird nur das Paket gelesen, die ROM bleibt zu.
/// </summary>
public sealed class GbaPack
{
    /// <summary>Der Stand, mit dem entpackt wurde: jede neu uebersetzte Mod hat ihren eigenen.</summary>
    private static readonly string s_builder = typeof(GbaPack).Assembly.GetName().Version + "-" + typeof(GbaPack).Module.ModuleVersionId.ToString("N")[..8];
    private const string About = "rom.json", File_ = "rom.gba", Data = "gba_contents.dat";

    private readonly string _folder;
    private readonly Dictionary<string, byte[]> _parts = new();
    private GbaRom _rom;
    private bool _grown;
    private int _quiet;

    /// <summary>Pruefsumme (SHA-1) der ROM.</summary>
    public string Sha1 { get; }
    /// <summary>Die Fassung: Europa, USA, Japan.</summary>
    public string Region { get; private set; }
    /// <summary>Wurde beim Oeffnen neu entpackt?</summary>
    public bool Fresh { get; private set; }
    internal static Action<string> Missing;                     // Testlauf: dieser Teil kam aus der ROM

    private GbaPack(string roms, string sha1) => (Sha1, _folder) = (sha1, Path.Combine(roms, sha1));

    /// <summary>Die entpackten ROMs in diesem Ordner: Pruefsumme und Fassung.</summary>
    public static List<(string Sha1, string Region)> Known(string roms)
    {
        var all = new List<(string, string)>();
        if (!Directory.Exists(roms)) return all;
        foreach (string folder in Directory.GetDirectories(roms).Order())
            if (File.Exists(Path.Combine(folder, File_)) && Read(folder) is { } about) all.Add((Path.GetFileName(folder), about.Label));
        return all;
    }

    /// <summary>Eine neue ROM: pruefen und in ihren Ordner legen. Null: passt nicht, <paramref name="problem"/> sagt warum.</summary>
    public static GbaPack Add(string roms, byte[] file, out Func<string> problem)
    {
        if (GbaRom.Open(file, out problem) is not { } rom) return null;
        var pack = new GbaPack(roms, rom.Sha1) { _rom = rom, Region = rom.Region, Fresh = true };
        Directory.CreateDirectory(pack._folder);
        File.WriteAllBytes(Path.Combine(pack._folder, File_), file);
        return pack;
    }

    /// <summary>Eine schon abgelegte ROM. Ihr Paket gilt, wenn es zu diesem Stand der Mod gehoert; sonst wird neu entpackt.</summary>
    public static GbaPack Open(string roms, string sha1)
    {
        var pack = new GbaPack(roms, sha1);
        if (Read(pack._folder) is not { } about) return null;
        pack.Region = about.Label;
        pack.Fresh = about.Builder != s_builder || !pack.Load();
        return pack;
    }

    private static (string Label, string Builder)? Read(string folder)
    {
        try
        {
            using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, About)));
            return (json.RootElement.GetProperty("label").GetString(), json.RootElement.GetProperty("builder").GetString());
        }
        catch (Exception e) when (e is IOException or JsonException or KeyNotFoundException or InvalidOperationException) { return null; }
    }

    private bool Load()
    {
        try
        {
            using var from = new BinaryReader(new MemoryStream(File.ReadAllBytes(Path.Combine(_folder, Data))));
            for (int left = from.ReadInt32(); left > 0; left--) { string key = from.ReadString(); _parts[key] = from.ReadBytes(from.ReadInt32()); }
            return true;
        }
        catch (Exception e) when (e is IOException or ArgumentException) { _parts.Clear(); return false; }
    }

    /// <summary>Nach dem Einrichten: Neues auf die Festplatte legen und die ROM wieder zumachen.</summary>
    public void Save()
    {
        if (_grown || Fresh || Tones.Files.Any(f => !File.Exists(Sound(f))))          // auch wenn nur ein Ton dazukommt
        {
            foreach (string name in Tones.Files) if (Fresh || !File.Exists(Sound(name))) Render(name);
            string data = Path.Combine(_folder, Data), half = data + ".neu";
            using (var to = new BinaryWriter(File.Create(half)))
            {
                to.Write(_parts.Count);
                foreach (var (key, bytes) in _parts) { to.Write(key); to.Write(bytes.Length); to.Write(bytes); }
            }
            File.Move(half, data, true);
            using var file = File.Create(Path.Combine(_folder, About));
            using var about = new Utf8JsonWriter(file, new JsonWriterOptions { Indented = true });
            about.WriteStartObject();
            about.WriteString("sha1", Sha1);
            about.WriteString("label", Region);
            about.WriteString("builder", s_builder);
            about.WriteString("added", DateTimeOffset.Now);
            about.WriteEndObject();
        }
        (_grown, Fresh, _rom) = (false, false, null);
    }

    /// <summary>Jedes Bild: kam im Spiel noch ein Teil aus der ROM, steht er zwei Sekunden spaeter auch im Paket, und die ROM ist wieder zu. Null: nichts zu tun oder gelungen.</summary>
    public Exception Late()
    {
        if (!_grown || Fresh || ++_quiet < 120) return null;
        try { Save(); return null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _grown = false; return e; }
    }

    // die ROM selbst: nur, wenn etwas im Paket fehlt
    private GbaRom Rom => _rom ??= GbaRom.Open(File.ReadAllBytes(Path.Combine(_folder, File_)), out var problem) ?? throw new InvalidDataException(problem());

    // Ein Teil des Pakets, jeder fuer sich gepackt: im Speicher bleibt es klein. Fehlt er, kommt er aus der ROM ins Paket.
    private T Part<T>(string key, Func<GbaRom, T> build, Action<BinaryWriter, T> write, Func<BinaryReader, T> read) where T : class
    {
        if (!_parts.TryGetValue(key, out var bytes))
        {
            if (Game.Launch.Has("GBA_PAKET")) Missing?.Invoke(key);
            T made = build(Rom);
            var to = new MemoryStream();
            using (var w = new BinaryWriter(new BufferedStream(new DeflateStream(to, CompressionLevel.Optimal), 1 << 16))) { w.Write(made != null); if (made != null) write(w, made); }
            _parts[key] = to.ToArray();
            (_grown, _quiet) = (true, 0);
            if (made == null || Bright == null) return made;
            bytes = _parts[key];
        }
        using var r = new BinaryReader(new BufferedStream(new DeflateStream(new MemoryStream(bytes), CompressionMode.Decompress), 1 << 16));
        return r.ReadBoolean() ? read(r) : null;
    }

    // ---------------------------------------------------------------- was drin ist

    /// <summary>Die Helligkeitskurve, durch die alle Bilder aus dem Paket gehen (<see cref="GbaColors"/>); null: die Farben der ROM, wie sie sind.</summary>
    public static ushort[] Bright { get; set; }
    private static uint Lift(uint c)
    {
        if (Bright == null || c >> 24 == 0) return c;
        uint One(int shift) { int v = Bright[c >> shift + 3 & 31]; return (uint)(v << 3 | v >> 2) << shift; }
        return c & 0xFF000000 | One(16) | One(8) | One(0);
    }
    private static ushort Lift(ushort c) => Bright == null ? c : (ushort)(Bright[c & 31] | Bright[c >> 5 & 31] << 5 | Bright[c >> 10 & 31] << 10);

    public byte[] DarkMap() => Part("Kartenrand", r => r.DarkMap(), Bytes, Bytes);
    public ushort[] Curves() => Words("Helligkeitskurven", r => r.Curves());
    public ushort[] RoomColors() => Words("Raumfarben", r => r.RoomColors());
    public ushort[] IceColors() => Words("Eisblau", r => r.IceColors());
    public ushort[] AreaColors() => Words("Gebietsfarben", r => r.AreaColors());
    private ushort[] Words(string key, Func<GbaRom, ushort[]> build) => Part(key, build, (w, x) => List(w, x, (o, c) => o.Write(c)), r => List(r, i => i.ReadUInt16()).ToArray());

    public ushort[] FluteSpot() => Words("Landeplatz", r => r.FluteSpot());
    public ushort[] Camera() => Words("Kamera", r => r.Camera());
    public byte[] EastSigns() => Part("Ostzeichen", r => r.EastSigns(), Bytes, Bytes);
    public ushort[] Shades() => Words("Farbbits3", r => r.Shades());
    public byte[][] Digits() => Part("Ziffern", r => r.Digits(), (w, x) => List(w, x, Bytes), r => List(r, Bytes).ToArray());
    private byte[] _wounds;                            // ein Teil fuer alle Figuren
    public byte[] Wounds(int type) => (_wounds ??= Part("Wunden", r => r.Wounds(), Bytes, Bytes))?[(16 * type)..(16 * type + 16)];
    public List<GbaRom.Figure> Figures(int room) => Part($"Figuren{room:X2}", r => r.Figures(room),
        (w, x) => List(w, x, (o, f) => { o.Write(f.Row); o.Write(f.Column); o.Write(f.Type); }), r => List(r, i => new GbaRom.Figure(i.ReadByte(), i.ReadByte(), i.ReadByte())));
    public List<GbaRom.Figure> AreaFigures(int area) => Part($"Gebietsfiguren{area:X2}", r => r.AreaFigures(area),
        (w, x) => List(w, x, (o, f) => { o.Write(f.Row); o.Write(f.Column); o.Write(f.Type); }), r => List(r, i => new GbaRom.Figure(i.ReadByte(), i.ReadByte(), i.ReadByte())));
    public ushort[] AreaMap(int area) => Words($"Gebietskarte{area:X2}", r => r.AreaMap(area));
    public byte[] DigPictures() => Part("Graben", r => r.DigPictures(), Bytes, Bytes);
    public byte[] SoftFields() => Part("Grabfelder", r => r.SoftFields(), Bytes, Bytes);
    /// <summary>Ein Raum, der auf dem GBA anders gebaut ist (0.11C).</summary>
    public GbaRom.PlaceRoom Place(int room) => Part($"Umbau{room:X3}", r => r.Place(room), Write, Place);
    public ushort[] PlaceOutside(int screen) => Words($"Umbau draussen{screen:X2}", r => r.PlaceOutside(screen));
    private static void Write(BinaryWriter w, GbaRom.PlaceRoom x)
    {
        foreach (ushort word in x.Map) w.Write(word);
        foreach (var list in new[] { x.Things, x.Doors, x.Secrets, x.Blocks, x.Figures }) Bytes(w, list);
        w.Write(x.Tag);
    }
    private static GbaRom.PlaceRoom Place(BinaryReader r) => new(Enumerable.Range(0, 4096).Select(_ => r.ReadUInt16()).ToArray(), Bytes(r), Bytes(r), Bytes(r), Bytes(r), Bytes(r), r.ReadByte());
    public byte[] ShopRoom() => Part("Ladenraum", r => r.ShopRoom(), Bytes, Bytes);
    public (byte Set, byte[] Sheets) FigureSet(int room)
    {
        var all = Part($"Figurensatz{room:X2}", r => { var (set, sheets) = r.FigureSet(room); return sheets.Prepend(set).ToArray(); }, Bytes, Bytes);
        return (all[0], all[1..]);
    }
    public uint[] HitColors() => Part("Trefferfarben", r => r.HitColors(), Pixels, Pixels);
    public ModImage LikeLike(bool struck) => Picture(struck ? "RaubschleimGetroffen" : "Raubschleim", r => r.LikeLike(struck));
    public ModImage PedestalSwords() => Picture("Sockelschwerter", r => r.PedestalSwords());
    public ModImage HeldSwords() => Picture("GehalteneSchwerter", r => r.HeldSwords());
    public ModImage FlyingSwords() => Picture("FliegendeSchwerter", r => r.FlyingSwords());
    public ModImage EvilLink(int who, (int Group, int Way, int Step)[] poses, int sword, int shield) => Picture($"Link{who}{sword}{shield}", r => r.EvilLink(who, poses, sword, shield));
    public (ushort[] Light, ushort[] Dark) FigureColors()
    {
        var all = Part("Figurenfarben", r => { var (light, dark) = r.FigureColors(); return light.Concat(dark).ToArray(); },
            (w, x) => List(w, x, (o, c) => o.Write(c)), r => List(r, i => i.ReadUInt16()).ToArray());
        all = all.Select(Lift).ToArray();
        return (all[..(all.Length / 2)], all[(all.Length / 2)..]);
    }
    public byte[] FigureSheet(int sheet) => Part($"Figurenblatt{sheet:X2}", r => r.FigureSheet(sheet), Bytes, Bytes);
    public bool PitsHurt(int room) => Part($"Gruben{room:X2}", r => new[] { (byte)(r.PitsHurt(room) ? 1 : 0) }, Bytes, Bytes)[0] != 0;
    public bool SortsFigures(int room) => Part($"Sortiert{room:X2}", r => new[] { (byte)(r.SortsFigures(room) ? 1 : 0) }, Bytes, Bytes)[0] != 0;
    public byte[] DroppedShields() => Part("Bodenschilde", r => r.DroppedShields(), Bytes, Bytes);
    public byte[] FloorLetters() => Part("Etagenschrift", r => r.FloorLetters(), Bytes, Bytes);
    public byte[] LampCones() => Part("Lichtkegel", r => r.LampCones(), Bytes, Bytes);
    public uint[] Doorkeeper() => Part("Tuersteher", r => r.Doorkeeper(), Pixels, Pixels);
    public ModImage Uncle() => Picture("Onkel", r => r.Uncle());
    public GbaRom.Speech Text(int number, string language) => Part($"Rede{number}{language}", r => r.Text(number, language),
        (w, x) => { w.Write(x.Text); List(w, x.Answers, (o, s) => o.Write(s)); }, r => new GbaRom.Speech(r.ReadString(), List(r, i => i.ReadString()).ToArray()));
    public string Asked(int number, string language) => Part($"Frage{number}{language}", r => r.Asked(number, language), (w, x) => w.Write(x), r => r.ReadString());
    public ushort[] SelectLights() => Words("Auswahlhelligkeit", r => r.SelectLights());
    public byte[][] Select(string language) => Part("Auswahl" + language, r => r.Select(language), (w, x) => List(w, x, Bytes), r => List(r, Bytes).ToArray());
    public string Exact(int number, string language) => Part($"Text{number}{language}", r => r.Exact(number, language), (w, x) => w.Write(x), r => r.ReadString());
    public (byte[] Pixels, int Width)[] Letters(int[] codes) => Part<(byte[] Pixels, int Width)[]>("Buchstaben" + string.Join("-", codes), r => r.Letters(codes), (w, x) => List(w, x, (o, l) => { Bytes(o, l.Pixels); o.Write(l.Width); }), r => List(r, i => (Pixels: Bytes(i), Width: i.ReadInt32())).ToArray());
    /// <summary>Alle Texte, die auch das SNES-Spiel hat, unter dessen Nummern; null: die ROM hat diese Sprache nicht.</summary>
    public string[] Messages(string language) => Part("Texte" + language, r => r.Messages(language), (w, x) => List(w, x, (o, t) => o.Write(t)), r => List(r, i => i.ReadString()).ToArray());
    public string Title(int number, string language) => Part($"Titel{number}{language}", r => r.Title(number, language), (w, x) => w.Write(x), r => r.ReadString());

    // das Titelbild
    public byte[] TitleGraphics() => Part("TitelKacheln", r => r.TitleGraphics(), Bytes, Bytes);
    public ushort[] TitleMaps(bool english) => Words("TitelKarten" + (english ? "en" : ""), r => r.TitleMaps(english));
    public ushort[] TitleColors() => Words("TitelFarben", r => r.TitleColors()).Select(Lift).ToArray();
    public byte[] TitleSword() => Part("TitelSchwert", r => r.TitleSword(), Bytes, Bytes);
    public ModImage TitleStart(string language) => Picture("TitelStart" + language, r => r.TitleLine(language, false));
    public ModImage TitleYears() => Picture("TitelJahre", r => r.TitleLine("", true));

    // der Abspann der Schattenwelt: Szenen, Ueberschriften und die Liste
    public List<GbaRom.EndScene> EndScenes() => Part("Abspann", r => r.EndScenes(), (w, x) => List(w, x, Scene), r => List(r, Scene));
    // das Inventar
    public ModImage Maple() => Picture("Maple", r => r.Maple());
    public ModImage MenuTitle(string language) => Picture("MenueSchwerter" + language, r => r.MenuTitle(language));
    public ModImage MenuNames(string language) => Picture("MenueNamen" + language, r => r.MenuNames(language));
    public byte[] MenuLetters() => Part("MenueSchrift", r => r.MenuLetters(), Bytes, Bytes);
    public ModImage MenuSwords() => Picture("MenueVier", r => r.MenuSwords());
    public ushort[] IconWords() => Words("Symbole", r => r.IconWords());
    public ModImage Icons() => Picture("SymbolBilder", r => r.Icons());
    public ModImage Tokens() => Picture("RubinUndHerz", r => r.Tokens());
    public ModImage MenuBasket() => Picture("MenueKorb", r => r.MenuBasket());
    public ModImage MenuBasketFrame() => Picture("MenueKorbRahmen", r => r.MenuBasketFrame());
    public byte[] BoardTiles(string language) => Part("InventarKacheln" + language, r => r.BoardTiles(language), Bytes, Bytes);
    public ushort[] BoardWords(string language) => Words("Inventar" + language, r => r.BoardWords(language));
    public uint[] BoardColors() => Part("InventarFarben", r => r.BoardColors(), Pixels, Pixels);
    // der Holzfaeller
    public ModImage Lumberjack() => Picture("Holzfaeller", r => r.Lumberjack());
    public ModImage Basket() => Picture("Korb", r => r.Basket());
    public ModImage Statues() => Picture("Statuen", r => r.Statues());
    public byte[] StatueLink() => Part("StatueLink", r => r.StatueLink(), Bytes, Bytes);
    public byte[] OwnSword() => Part("EigenesSchwert", r => r.OwnSword(), Bytes, Bytes);
    public ModImage EndTitles(string language) => Picture("AbspannTitel" + language, r => r.EndTitles(language));
    public ModImage EndDigits(string language) => Picture("AbspannZiffern" + language, r => r.EndDigits(language));
    /// <summary>Die Liste als Bild, die Zeilen ihrer Zahlen und wie viele Zeilen sie hat.</summary>
    public (ModImage Picture, int[] Rows, int High) EndList(string language)
    {
        var about = Part("AbspannZeilen" + language, r => { r.EndList(language, out int high); return r.EndRows(language).Append(high).ToArray(); }, Numbers, Numbers);
        return (Picture("AbspannListe" + language, r => r.EndList(language, out _)), about[..^1], about[^1]);
    }

    private static void Scene(BinaryWriter w, GbaRom.EndScene s)
    {
        w.Write(s.Outdoors);
        Numbers(w, new[] { s.Room, s.Area, s.ScrollX, s.ScrollY, s.LinkX, s.LinkY, s.CameraX, s.CameraY, s.Turn1, s.Turn3, s.Map, s.Like, s.Sheets, s.Colors, s.ToX, s.ToY, s.StepX, s.StepY, s.Time });
        List(w, s.Figures, (o, f) => { o.Write(f.X); o.Write(f.Y); });
        Numbers(w, s.Ways);
    }

    private static GbaRom.EndScene Scene(BinaryReader r)
    {
        bool outdoors = r.ReadBoolean();
        var n = Numbers(r);
        return new GbaRom.EndScene(outdoors, n[0], n[1], n[2], n[3], n[4], n[5], n[6], n[7], n[8], n[9], n[10], n[11], n[12], n[13], n[14], n[15], n[16], n[17], n[18],
            List(r, i => (i.ReadInt32(), i.ReadInt32())).ToArray(), Numbers(r));
    }

    /// <summary>Ein Raum in seinen beiden Zustaenden, und wo die Kruege und die Fackeln stehen.</summary>
    internal sealed record Both(GbaRom.Room Read, GbaRom.Room Other, List<Palace.Pot> Pots, List<(int X, int Y)> Torches, List<Half> Halves);
    /// <summary>Ein Fallgitter auf halbem Weg: 32 x 24 Bildpunkte ab dieser Kachel.</summary>
    internal sealed record Half(int X, int Y, uint[] Ground, uint[] Above);
    internal Both Room(int room, bool peace) => Part($"Raum{room:X2}{(peace ? "Frieden" : "")}", rom =>
        {
            var pots = new List<Palace.Pot>();
            var torches = new List<(int X, int Y)>();
            var read = rom.Read(room, maps => { Palace.CloseGates(room, maps, rom.Map); if (peace) Palace.Change(room, maps, rom.Map); pots.AddRange(Palace.Pots(maps)); torches.AddRange(Palace.Torches(maps)); }, flooded: room == 0xDD, twoFloors: room == 0xBD);
            return new Both(read, rom.Read(room, maps => Palace.Other(room, maps, rom.Map), flooded: room == 0xDD, twoFloors: room == 0xBD), pots, torches, Halves(rom, room));
        },
        (w, x) => { Room(w, x.Read); Room(w, x.Other); List(w, x.Pots, (o, p) => { o.Write(p.X); o.Write(p.Y); o.Write(p.Low); }); List(w, x.Torches, (o, p) => { o.Write(p.X); o.Write(p.Y); }); List(w, x.Halves, (o, h) => { o.Write(h.X); o.Write(h.Y); Pixels(o, h.Ground); Pixels(o, h.Above); }); },
        r => new Both(Room(r), Room(r), List(r, i => new Palace.Pot(i.ReadInt32(), i.ReadInt32(), i.ReadBoolean())), List(r, i => (i.ReadInt32(), i.ReadInt32())),
            List(r, i => new Half(i.ReadInt32(), i.ReadInt32(), Pixels(i), Pixels(i)))));

    private static List<Half> Halves(GbaRom rom, int room)
    {
        var doors = Palace.Parts.Where(p => p.Room == room).SelectMany(p => Palace.Gates(p.Name)).ToList();
        if (doors.Count == 0) return new();
        var all = rom.Read(room, maps => { Palace.CloseGates(room, maps, rom.Map); Palace.HalfGates(room, maps, rom.HalfGate); });
        return doors.Select(d =>
        {
            int x = d.X - 1, y = d.Side == Facing.Up ? 36 : 59;
            uint[] Cut(uint[] from) => Enumerable.Range(0, 32 * 24).Select(i => from[(y * 8 + i / 32) * 512 + x * 8 + i % 32]).ToArray();
            return new Half(x, y, Cut(all.Ground), Cut(all.Above));
        }).ToList();
    }

    /// <summary>
    /// Ein Ton, den es nur auf dem GBA gibt, als fertige Datei. Dauertoene (d1, d2) sind 16 Sekunden lang, so passt ihre Wiederholung.
    /// </summary>
    public string Sound(string name) => Path.Combine(_folder, "sounds", name + ".wav");

    /// <summary>Die Toene fuers ganze Spiel (GbaSounds) entstehen erst, wenn jemand sie einschaltet. Aendert sich, wie sie gerechnet werden, bekommt der Ordner eine neue Nummer.</summary>
    public string Tone(string name) => Path.Combine(_folder, "sounds", Region == "USA" ? "2" : "1", name + ".wav");      // 2: bis 0.5.32 lagen unter 1 zum Teil falsche Toene der USA-Fassung

    public void Write(string name, short[] sound, int rate)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Tone(name)));
        GbaSound.Save(Tone(name) + ".neu", sound, rate);
        File.Move(Tone(name) + ".neu", Tone(name), true);
    }

    /// <summary>Die ROM des Spielers, wie sie im Ordner liegt.</summary>
    public byte[] Bytes() => File.ReadAllBytes(Path.Combine(_folder, File_));

    private void Render(string name)
    {
        bool ambient = name[0] == 'd';
        Directory.CreateDirectory(Path.Combine(_folder, "sounds"));
        if (name[0] == 'm') { GbaSound.Save(Sound(name), GbaSound.Render(Rom.Bytes, Convert.ToInt32(name[1..], 16), GbaSound.Kind.Music, 60 * 165, 0, GbaSound.MusicFineness), GbaSound.Rate * GbaSound.MusicFineness); return; }
        GbaSound.Save(Sound(name), GbaSound.Render(Rom.Bytes, Convert.ToInt32(name.TrimStart('d'), 16), ambient ? GbaSound.Kind.Ambient : GbaSound.Kind.Effect, ambient ? 960 : 480));
    }

    // ---------------------------------------------------------------- Schreibweise

    private ModImage Picture(string key, Func<GbaRom, ModImage> build) => Part(key, build,
        (w, x) => { w.Write(x.Width); w.Write(x.Height); w.Write(x.FrameWidth); w.Write(x.FrameHeight); Pixels(w, x.GetPixels()); },
        r => { int w = r.ReadInt32(), h = r.ReadInt32(), fw = r.ReadInt32(), fh = r.ReadInt32(); return new ModImage(w, h, Pixels(r), fw, fh); });

    private static void Room(BinaryWriter w, GbaRom.Room x)
    {
        Pixels(w, x.Ground); Pixels(w, x.Above); Bytes(w, x.Kinds);
        w.Write(x.Low != null);
        if (x.Low != null) { Pixels(w, x.Low); Bytes(w, x.LowKinds); }
        List(w, x.Moving, (o, m) => { o.Write(m.X); o.Write(m.Y); o.Write(m.Width); o.Write(m.Above); Pixels(o, m.Frames); });
        foreach (var places in new[] { x.Flames, x.Warps }) List(w, places, (o, p) => { o.Write(p.X); o.Write(p.Y); });
    }

    private static GbaRom.Room Room(BinaryReader r)
    {
        var (ground, above, kinds) = (Pixels(r), Pixels(r), Bytes(r));
        bool low = r.ReadBoolean();
        return new GbaRom.Room(ground, above, kinds, low ? Pixels(r) : null, low ? Bytes(r) : null,
            List(r, i => new GbaRom.Moving(i.ReadInt32(), i.ReadInt32(), i.ReadInt32(), i.ReadBoolean(), Pixels(i))),
            List(r, i => (i.ReadInt32(), i.ReadInt32())), List(r, i => (i.ReadInt32(), i.ReadInt32())));
    }

    private static void Bytes(BinaryWriter w, byte[] x) { w.Write(x.Length); w.Write(x); }
    private static byte[] Bytes(BinaryReader r) => r.ReadBytes(r.ReadInt32());
    private static void Numbers(BinaryWriter w, int[] x) { w.Write(x.Length); foreach (int i in x) w.Write(i); }
    private static int[] Numbers(BinaryReader r) => List(r, i => i.ReadInt32()).ToArray();
    private static void List<T>(BinaryWriter w, IReadOnlyCollection<T> x, Action<BinaryWriter, T> one) { w.Write(x.Count); foreach (var i in x) one(w, i); }
    private static List<T> List<T>(BinaryReader r, Func<BinaryReader, T> one)
    {
        var all = new List<T>();
        for (int left = r.ReadInt32(); left > 0; left--) all.Add(one(r));
        return all;
    }

    // Bildpunkte: bis 256 Farben als Farbliste und ein Byte je Punkt, sonst (Liste 0) die Farben selbst
    private static void Pixels(BinaryWriter w, uint[] x)
    {
        var numbers = new Dictionary<uint, byte>();
        var small = new byte[x.Length];
        bool fits = true;
        for (int i = 0; i < x.Length && fits; i++)
            if (numbers.TryGetValue(x[i], out byte n)) small[i] = n;
            else if (fits = numbers.Count < 256) numbers[x[i]] = small[i] = (byte)numbers.Count;
        w.Write(x.Length);
        w.Write(fits ? numbers.Count : 0);
        if (!fits) { foreach (uint c in x) w.Write(c); return; }
        foreach (uint c in numbers.Keys) w.Write(c);
        w.Write(small);
    }

    private static uint[] Pixels(BinaryReader r)
    {
        var x = new uint[r.ReadInt32()];
        var colors = new uint[r.ReadInt32()];
        if (colors.Length == 0) { for (int i = 0; i < x.Length; i++) x[i] = Lift(r.ReadUInt32()); return x; }
        for (int i = 0; i < colors.Length; i++) colors[i] = Lift(r.ReadUInt32());
        var small = r.ReadBytes(x.Length);
        for (int i = 0; i < x.Length; i++) x[i] = colors[small[i]];
        return x;
    }
}
