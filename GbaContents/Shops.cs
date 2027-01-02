using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die zwei Laeden, die es so nur auf dem GBA gibt, beide in der Schattenwelt.
/// Neben der Pyramide (Raum 110, Vorbereitung 11012C): der einfache Schild fuer 50, der Feuerschild fuer 500. Hat ein Raubschleim den Spiegelschild gefressen,
/// kostet der Feuerschild 70, und der Spiegelschild liegt fuer 100 daneben.
/// Im Dorf der Verstossenen (Raum 128, Vorbereitung 110228): Biene 8, Fee 77 und eine goldene Biene, die der Haendler erst fuer 88 verkauft, wenn Link ihm selbst eine gezeigt hat.
/// Haus, Raum und Saetze kommen aus der ROM; Bilder von Biene, Fee und Ziffern hat das Spiel schon.
/// </summary>
internal sealed class Shops
{
    private const int ShieldRoom = 0x110, Clerk = 0xBB, FirstWare = 7, Lines = 9, Rows = 5, HouseX = 35, HouseY = 37, DoorX = 39, DoorY = 40, House = 0x58;
    private const int NotNeeded = 0x166, Poor = 0x17C, NoBottle = 0x16D, ForShield = 0x167, ForBee = 0x16B, Welcome = 0x165, WelcomeDark = 0x15F;
    private const int Dashes = 17, AncillaType = 0xC4A, AncillaWait = 0x3B1, Receipt = 0x22;
    private const int DoorFrame = 0x14CE;                          // ROM, Eingang 88: wo die offene Tuer gezeichnet wird, wenn Link wieder herauskommt
    // Die Einrichtung. Die ROM hat diesen Raum fertig gezeichnet (Karte 128, rechte Haelfte), ohne Liste seiner Stuecke. Jedes davon steht auch in Haeusern des SNES-Spiels,
    // hier an denselben Kacheln wie in der ROM: Regale, Wandschmuck, Bett, Kisten, Kruege, Teppich
    private static readonly int[] s_pieces =
    {
        0x94914F, 0xD8903E, 0x88A578, 0xF0A57B, 0x88BC76, 0xECBC77, 0x98EE3B, 0xAC93FD, 0xFF296A, 0xFE5A68,
        0xC69FFD, 0xDE9FFD, 0xE69FFD, 0xCEA7FD, 0xD6A7FD, 0xDEA7FD, 0xE6A7FD, 0xDEAFFD, 0xE6AFFD, 0xCF9FFA,
        0xD79FFA, 0xA0C3B2, 0x9FBFB3, 0x9FD3B4, 0x9CC38D, 0xE0C38E
    };
    private const string StolenKey = "MirrorShieldEaten", ShownKey = "GoldenBeeShown";

    private enum Kind { Fighter, Fire, Mirror, Bee, Golden, NotForSale, Fairy }
    private sealed record Ware(Kind Kind, int Price);

    private readonly ModContext _ctx;
    private readonly LikeLike _thief;
    private readonly RoomId _room;
    private readonly Func<ShopPlace, ShopWare> _before;
    private readonly string[] _words = new string[4];                // was nur der neue Laden sagt: ROM 1A1 bis 1A4
    private GbaPack _rom;
    private EntranceId? _entrance;
    /// <summary>Der neue Eingang dieses Hauses; in der ROM hat es die Nummer 88.</summary>
    internal bool IsEntrance(int n) => _entrance is { } e && (int)e == n;
    private ModImage _shields, _mirror;
    private int[,] _house;
    private bool _stands, _seen;

    public Shops(ModContext ctx, LikeLike thief)
    {
        (_ctx, _thief) = (ctx, thief);
        _room = Game.World.Rooms.NewId(52, 0, 1);                     // zwischen den Raeumen des Palasts; die hintere Haelfte der Nummer, 10, macht ihn fuer das Spiel zu einem Laden mit drei Waren
        _before = Game.Shops.Wares;
        Game.Shops.Wares = p => At(p) ?? _before?.Invoke(p);
        var frame = Game.World.Entrances.DoorFrame;
        Game.World.Entrances.DoorFrame = () => Game.World.Room == _room ? (DoorFrame, 0) : frame?.Invoke();
        Game.Events.World.RoomEntered.Subscribe(e => _seen = false);
        Game.Events.Text.Showing.Subscribe(Says);
        _thief.Stole += shield => { Deeds.Tell("stolen"); if (shield == 3) Stolen = true; };
    }

    /// <summary>Die Schalter im Menue: neuer Inhalt, ab Werk an.</summary>
    public bool Shields { get => _ctx.Settings.Get("ShieldShop", true); set => _ctx.Settings.Set("ShieldShop", value); }
    public bool Bees { get => _ctx.Settings.Get("BeeShop", true); set { _ctx.Settings.Set("BeeShop", value); Stand(); } }

    /// <summary>Der neue Laden: kein Raum des Palasts, obwohl seine Nummer dazwischen liegt.</summary>
    public RoomId Room => _room;

    // ROM 020023F1: ein Raubschleim hat den Spiegelschild. Gilt, bis Link wieder einen hat
    private bool Stolen { get => _ctx.FileData.Get(StolenKey, 0) != 0; set => _ctx.FileData.Set(StolenKey, value ? 1 : 0); }
    // ROM 020023F2: der Haendler hat Links goldene Biene gesehen
    private bool Shown { get => _ctx.FileData.Get(ShownKey, 0) != 0; set => _ctx.FileData.Set(ShownKey, value ? 1 : 0); }

    public void Set(GbaPack rom)
    {
        _rom = rom;
        _shields = null;
        bool german = GbaContentsMod.Language == "de";
        string[] own = german
            ? new[] { "Diese goldene Biene gebe ich nicht her.", "Du hast auch eine goldene Biene? Dann ist meine wohl doch nicht so selten.", "Danke! Ist die goldene Biene nicht schön?", "Danke! Das ist eine Fee. Pass gut auf sie auf." }
            : new[] { "I will not part with this golden bee.", "You have a golden bee too? Then mine may not be so rare.", "Thanks! Is the golden bee not pretty?", "Thanks! That is a fairy. Take good care of her." };
        // die japanische ROM hat keine lesbaren Texte und die aus den USA nur englische: wer deutsch spielt, liest dann unsere
        bool speaks = !german || rom.Messages("de") != null;
        for (int i = 0; i < 4; i++) _words[i] = (speaks ? rom.Exact(0x1A1 + i, GbaContentsMod.Language) : null) ?? own[i];
        var data = rom.ShopRoom();
        var room = RoomDefinition.Decode(data, 0, data, GbaRom.ShopRoomHead, data, GbaRom.ShopRoomFigures, new byte[] { 0xFF, 0xFF }, 0);
        room.Objects[0].Clear();
        room.Objects[0].AddRange(s_pieces.Select(p => RoomObject.FromStored((byte)(p >> 16), (byte)(p >> 8), (byte)p)));
        foreach (var type in new[] { RoomDoorType.Normal, RoomDoorType.ExitToOverworld }) room.Doors[2].Add(new RoomDoor(Facing.Down, 8, type));
        Game.World.Rooms[_room].Set(room);
        // Eingang 88 der ROM hat dieselben Werte wie der des Hauses 0D im SNES-Spiel: Haus-Grafik, rechte Haelfte, die Musik des Dorfs laeuft weiter
        _entrance ??= Game.World.Entrances.AddLike((EntranceId)0x0D, _room, DungeonId.None);
        _house = null;
        Stand();
    }

    // Das Haus steht, wo im SNES-Spiel nur Truemmer liegen. Die ROM zaehlt ihre Kacheln anders; welche des SNES-Spiels gemeint ist, sagt der Rest desselben Dorfs, der in beiden gleich ist
    private int[,] Build()
    {
        var map = _rom.AreaMap(House);
        var area = Game.World.Areas[(AreaId)House];
        ulong At(int x, int y) => map[2 * y * 128 + 2 * x] | (ulong)map[2 * y * 128 + 2 * x + 1] << 16 | (ulong)map[(2 * y + 1) * 128 + 2 * x] << 32 | (ulong)map[(2 * y + 1) * 128 + 2 * x + 1] << 48;
        var same = new Dictionary<ulong, Dictionary<int, int>>();
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                if (x is >= HouseX and < HouseX + Lines && y is >= HouseY and < HouseY + Rows) continue;
                if (!same.TryGetValue(At(x, y), out var counts)) same[At(x, y)] = counts = new();
                int tile = area.OriginalTile(x, y);
                counts[tile] = counts.GetValueOrDefault(tile) + 1;
            }
        var house = new int[Rows, Lines];
        for (int y = 0; y < Rows; y++)
            for (int x = 0; x < Lines; x++)
            {
                if (!same.TryGetValue(At(HouseX + x, HouseY + y), out var counts)) { _ctx.LogWarning($"Das Haus des neuen Ladens: Kachel {x},{y} ist unbekannt"); return null; }
                house[y, x] = counts.MaxBy(c => c.Value).Key;
            }
        return house;
    }

    private void Stand()
    {
        bool stands = Bees && _rom != null && (_house ??= Build()) != null;
        if (stands == _stands) return;
        _stands = stands;
        var map = Game.World.Overworld;
        if (stands)
        {
            map.SetTiles((AreaId)House, HouseX, HouseY, _house);
            Game.World.Entrances.AddOverworldDoor((AreaId)House, DoorX, DoorY, _entrance.Value);
        }
        else
        {
            for (int y = 0; y < Rows; y++) for (int x = 0; x < Lines; x++) map.ResetTile((AreaId)House, HouseX + x, HouseY + y);
            Game.World.Entrances.RemoveOverworldDoor((AreaId)House, DoorX, DoorY);
        }
        _ctx.Log(stands ? "Der neue Laden im Dorf der Verstossenen steht" : "Der neue Laden im Dorf der Verstossenen ist weg");
    }

    // ---------------------------------------------------------------- die Waren

    // Was auf einem Platz liegt, entscheidet sich beim Eintreten und bleibt, bis Link wieder hereinkommt
    private ShopWare At(ShopPlace p)
    {
        if (_rom == null) return null;
        Ware ware;
        if ((int)p.Room == ShieldRoom && Shields)
            ware = p.Place switch { 0 => new(Kind.Fighter, 50), 1 => new(Kind.Fire, Stolen ? 70 : 500), _ => Stolen ? new(Kind.Mirror, 100) : null };
        else if (p.Room == _room)
            ware = p.Place switch { 0 => new(Kind.Bee, 8), 1 => Shown ? new(Kind.Golden, 88) : new(Kind.NotForSale, 0), _ => new(Kind.Fairy, 77) };
        else return null;
        if (Game.Launch.Has("GBA_ZEIGE")) _ctx.Log($"WARE {(int)p.Room:X} Platz {p.Place}: {ware}");
        if (ware == null) return new ShopWare { Gone = () => true };
        bool sold = false;
        // ohne eigenen Preis und "bleibt liegen": gezeichnet und verkauft wird hier, das Spiel macht nur den Platz
        return new ShopWare
        {
            Stays = true,
            Gone = () => sold,
            Shown = () => { Draw(Find(p), ware); return null; },
            Bought = () => sold = Sell(Find(p), ware),
        };
    }

    private static Sprite Find(ShopPlace p) => Game.Actors.OfType<Sprite>().FirstOrDefault(s => s.Exists && (int)s.GameType == Clerk && Game.Memory.Get_sprite_subtype2(s.Slot) == (int)p.Ware);

    private bool Sell(Sprite s, Ware ware)
    {
        var m = Game.Memory;
        bool bottled = ware.Kind >= Kind.Bee;
        var bottle = bottled ? Game.Items.Bottles.FirstOrDefault(b => b.Content == BottleContent.Empty) : null;
        string words = null;
        int refused = 0;
        if (ware.Kind == Kind.NotForSale) words = _seen ? _words[1] : _words[0];
        else if (bottled ? bottle == null : m.link_shield_type > (int)ware.Kind) refused = bottled ? NoBottle : NotNeeded;
        else if (m.link_rupees_goal < ware.Price) refused = Poor;
        if (words != null || refused != 0)
        {
            if (words != null) Game.Texts.Show(words); else Game.Texts.Show((MessageId)refused);
            s?.PlaySound(SoundEffect.Error);
            return false;
        }
        // wer die Stiefel hat, nimmt beim Druck auf A schon Anlauf: im Spiel bricht der Kauf das ab
        if (m.link_player_handler_state == Dashes) m.link_player_handler_state = 0;
        bool given = ware.Kind switch
        {
            Kind.Fighter => Game.Link.Receive(ReceiptId.FightersShield),
            Kind.Fire => Game.Link.Receive(ReceiptId.FireShield),
            Kind.Mirror => Game.Link.Receive(ReceiptId.MirrorShield),
            Kind.Fairy => Game.Link.ReceivePicture(Of(Kind.Fairy)),
            _ => Game.Link.Receive(ReceiptId.Bee),
        };
        if (!given) return false;
        m.link_rupees_goal = (ushort)(m.link_rupees_goal - ware.Price);
        if (ware.Kind == Kind.Fairy) bottle.Content = BottleContent.Fairy;
        _golden = ware.Kind == Kind.Golden ? bottle : null;
        // wie im Spiel (ROM 1103F0): der Haendler bedankt sich sofort, und sobald das gelesen ist, steckt Link die Ware weg
        if (ware.Kind == Kind.Golden) Game.Texts.Show(_words[2]); else if (ware.Kind == Kind.Fairy) Game.Texts.Show(_words[3]); else Game.Texts.Show((MessageId)(ware.Kind == Kind.Bee ? ForBee : ForShield));
        for (int k = 0; k < 5; k++) if (m.Byte(AncillaType + k) == Receipt) m.SetByte(AncillaWait + k, 1);
        if (ware.Kind == Kind.Mirror) Stolen = false;
        if (bottled) Deeds.Tell("ware", ware.Kind == Kind.Bee ? 0 : ware.Kind == Kind.Fairy ? 1 : 2);
        _ctx.Log($"Laden: {ware.Kind} fuer {ware.Price} gekauft");
        return true;
    }
    private Bottle _golden;

    private void Says(MessageShowingArgs e)
    {
        if (Game.World.Room != _room || (int)e.Message.Id is not (Welcome or WelcomeDark) || Shown || !Game.Items.Bottles.Any(b => b.Content == BottleContent.GoodBee)) return;
        // ROM 10F300: hat Link selbst eine goldene Biene dabei, ist die des Haendlers beim naechsten Besuch zu haben
        e.Text = _words[1];
        Shown = _seen = true;
        _ctx.Log("Der Haendler hat Links goldene Biene gesehen");
    }

    /// <summary>Jedes Bild, nachdem das Spiel gerechnet hat.</summary>
    public void Frame()
    {
        if (!Game.World.IsPlaying) return;
        // die goldene Biene kommt auf demselben Weg in die Flasche wie die einfache
        if (_golden is { Content: BottleContent.Bee } b) { b.Content = BottleContent.GoodBee; _golden = null; }
        if (Stolen && Game.Memory.link_shield_type == 3) Stolen = false;
    }

    // ---------------------------------------------------------------- die Bilder

    // Tafel der ROM (Europa 17E94C), je Ware: Ziffern auf Hoehe 16, das Bild, der Schatten darunter
    private void Draw(Sprite s, Ware ware)
    {
        if (s == null) return;
        var g = Game.Graphics;
        bool small = ware.Kind is Kind.Bee or Kind.Golden or Kind.NotForSale;
        g.DrawWorldStanding(g.SpriteChars(SmallShadow, 8, ShadowColors, false), 0, s.X + 4, s.Y + (small ? 11 : 12), s.Y + 15, 2);
        if (Of(ware.Kind) is { } picture) g.DrawWorldStanding(picture, 0, s.X + (small ? 4 : 0), s.Y + (small ? 8 : 0), s.Y + 16, 2);
        string price = ware.Price == 0 ? "" : ware.Price.ToString();
        for (int i = 0; i < price.Length; i++) g.DrawWorldStanding(g.SpriteChars(s_digits[price[i] - '0'], 8, DigitColors, false), 0, s.X + 8 - 4 * price.Length + 8 * i, s.Y + 16, s.Y + 16, 2);
        // ROM 10FE8C und CA1E4: um die goldene Biene glitzert es, solange sie liegt
        if (small && ware.Kind != Kind.Bee && Game.World.IsPlaying && (Game.Memory.frame_counter & 3) == 0) Statues.Garnish(s, 0x12, s.X + Game.Random.Next(4) * 4 - 4, s.Y + 14 + Game.Random.Next(4) * 4 - 4, 15);
    }

    private static readonly int[] s_digits = { 0x130, 0x131, 0x102, 0x103, 0x112, 0x113, 0x122, 0x123, 0x132, 0x133 };
    private const int SmallShadow = 0x38, ShadowColors = 1, DigitColors = 1;

    private ModImage Of(Kind kind)
    {
        var g = Game.Graphics;
        switch (kind)
        {
            case Kind.Fighter: return g.SpriteChars(0x1CE, 16, 2, false);
            case Kind.Fire: return g.SpriteChars(0x1CC, 16, 4, false);
            case Kind.Fairy: return g.SpriteChars(0xEA, 16, 4, false);
            case Kind.Mirror:
                // den hat kein Laden des SNES-Spiels: das Bild der ROM, in den Farben, die gerade gelten
                var all = _thief.Lost.Picture();
                if (all != _shields) (_shields, _mirror) = (all, all.Crop(32, 0, 16, 16, false));
                return _mirror;
            default: return g.SpriteChars(0xF4, 8, 7, false);
        }
    }
}
