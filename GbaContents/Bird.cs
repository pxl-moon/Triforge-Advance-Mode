using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Der Vogel der Floete schlaegt mit drei Bildern. Alle drei liegen in beiden Spielen bereit und sind Punkt fuer Punkt gleich; das SNES-Spiel holt nur das erste nie:
/// seine Nummer ist 0, und die heisst dort "nichts zu holen" (NMI_DoUpdates). Die GBA-Fassung holt jedes Mal (Europa A785C, Tabelle 181C44: 00 20 40).
/// </summary>
internal sealed class Bird(ModContext ctx)
{
    private const int Duck = 0x27, Last = 2;                                       // der Vogel, der Link traegt; sein drittes Bild
    private const int Store = 0xB540, Row = 0x200, Wide = 0x40, Tiles = 0x40E0, Below = 0x41E0;       // wo das erste Bild im Speicher liegt, und wohin es gehoert
    private const int Room = 0x100 - 2 * (Wide + 4) - 4;                           // so weit darf der Auftragszettel gefuellt sein: dahinter (1100) liegen die Raender der Karte
    private bool _there;
    private int _seen;

    /// <summary>Der Schalter im Menue: neuer Inhalt, ab Werk an (<see cref="Presets"/>).</summary>
    public bool On { get => ctx.Settings.Get("BirdFrames", true) || Game.Launch.Has("GBA_VOGEL"); set => ctx.Settings.Set("BirdFrames", value); }      // Testschalter

    /// <summary>Jedes Bild, nachdem das Spiel gerechnet hat.</summary>
    public void Frame()
    {
        var m = Game.Memory;
        int k = 9;
        while (k >= 0 && m.ancilla_type[k] != Duck) k--;
        if (k < 0) { _there = false; return; }
        bool news = !_there;
        _there = true;
        int picture = m.Get_ancilla_K(k);
        if (Test && picture != _seen) ctx.Log($"VOGEL Bild {_seen = picture}, {(On ? "drei Bilder" : "wie im SNES-Spiel")}");
        // Der Auftragszettel fuer den Bildspeicher liegt, wo das Startmenue und die Karten ihre Bildschirme aufbauen (1000). Kommt der Vogel ihnen dort in die Quere,
        // liest das Spiel den Bildschirm als Auftrag und haengt. Wer Start drueckt, ist im selben Bild schon im Menue (Teil 14), also nur, solange wirklich gespielt wird
        if (!On || m.nmi_load_bg_from_vram > 1 || m.main_module_index is not (7 or 9 or 11 or 24) || m.vram_upload_offset > Room) return;
        // im naechsten Bild beginnt der Fluegelschlag von vorn, oder der Vogel ist gerade erst da
        if (picture == Last && m.Get_ancilla_arr3(k) == 0 || news && picture == 0) Fetch(m);
    }

    private static void Fetch(GameMemory m)
    {
        int to = m.vram_upload_offset >> 1;
        for (int row = 0; row < 2; row++)
        {
            m.Set_vram_upload_data(to++, Turn(row == 0 ? Tiles : Below));
            m.Set_vram_upload_data(to++, Turn(Wide - 1));
            for (int i = 0; i < Wide; i += 2) m.Set_vram_upload_data(to++, m.Word(Store + row * Row + i));
        }
        m.Set_vram_upload_data(to, 0xFFFF);
        m.vram_upload_offset += 2 * (Wide + 4);
        m.nmi_load_bg_from_vram = 1;
    }

    private static ushort Turn(int word) => (ushort)(word << 8 | word >> 8 & 255);

    private static readonly bool Test = Game.Launch.Has("GBA_VOGEL") || Game.Launch.Has("GBA_VOGELLOG");
}
