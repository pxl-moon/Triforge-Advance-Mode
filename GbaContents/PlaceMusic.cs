using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Musik je Ort wie auf dem GBA. Vor Agahnims Fall spielt das SNES-Spiel (ab USA 1.0) das Dorflied auch bei der Schmiede (Gebiet 22), beim Rennen suedlich von Kakariko
/// (28) und bei der Bibliothek (29): Liste kOwMusicSets, Saetze 1 und 2. Auf dem GBA gibt es keine Liste; dort entscheidet der Ort (Europa 74844 beim Betreten, 73318 am
/// Rand, 74214 mit dem Spiegel), und nur Gebiet 18 bekommt das Dorflied. Die drei Orte bekommen deshalb hier das Lied der Oberwelt, jeder mit eigenem Schalter.
/// Fassungen, die schon so sind (Japan 1.0 hat auch keine Liste), bleiben unberuehrt.
/// </summary>
internal sealed class PlaceMusic(ModContext ctx, Func<bool> byHud)
{
    private const int Smithy = 0x22, South = 0x28, House = 0x29;
    private const int Village = 7, Fields = 2;

    private readonly Dictionary<int, bool> _done = new();

    public bool Library { get => Get("MusicLibrary"); set => ctx.Settings.Set("MusicLibrary", value); }
    public bool SouthOfVillage { get => Get("MusicSouth"); set => ctx.Settings.Set("MusicSouth", value); }
    public bool AtSmithy { get => Get("MusicSmithy"); set => ctx.Settings.Set("MusicSmithy", value); }

    private bool Get(string key) => ctx.Settings.Get(key, byHud());
    private bool On(int area) => area switch { House => Library, South => SouthOfVillage, Smithy => AtSmithy, _ => false };

    public void Frame()
    {
        foreach (int area in new[] { House, South, Smithy })
            if (_done.GetValueOrDefault(area) != On(area)) Put(area, _done[area] = On(area));
    }

    private readonly HashSet<(int Set, int Area)> _ours = new();                       // wo wirklich das Dorflied stand; nur das kommt beim Ausschalten zurueck
    private void Put(int area, bool on)
    {
        for (int set = 1; set <= 2; set++)
            if (on ? (int)Game.Story.World.Music(set, (AreaId)area) == Village && _ours.Add((set, area)) : _ours.Remove((set, area)) && (int)Game.Story.World.Music(set, (AreaId)area) == Fields)
                Game.Story.World.SetMusic(set, (AreaId)area, (MusicTrack)(on ? Fields : Village));
        // die Liste, nach der das Spiel gerade geht, entsteht sonst erst beim naechsten Betreten der Oberwelt neu
        int now = Game.Memory.Get_overworld_music(area);
        if (on ? now % 16 == Village && _ours.Add((0, area)) : _ours.Remove((0, area)) && now % 16 == Fields && Game.Memory.sram_progress_indicator == 2)
            Game.Memory.Set_overworld_music(area, (byte)(now & 0xF0 | (on ? Fields : Village)));
        if (KlangTest.On) ctx.Log($"ORTSMUSIK {area:X2} {(on ? "an" : "aus")}: Liste {(int)Game.Story.World.Music(1, (AreaId)area):X2} {(int)Game.Story.World.Music(2, (AreaId)area):X2}, jetzt {Game.Memory.Get_overworld_music(area):X2}");
    }

    /// <summary>Nach ein paar Haeusern und Hoehlen nimmt das SNES-Spiel das Dorflied, ohne in die Liste zu sehen; das GBA kennt auch das nicht.</summary>
    public MusicTrack Choose(MusicTrack chosen) => (int)chosen == Village && On(Game.Memory.overworld_screen_index) && Game.World.ModWorld == null ? (MusicTrack)Fields : chosen;
}
