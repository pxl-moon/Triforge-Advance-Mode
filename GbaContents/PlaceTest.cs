using System.Security.Cryptography;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Nur fuer Testlaeufe der Orte. --GBA_ORTREISE=Bild:Raum:x:y;... setzt Link zu diesem Bild in einen Raum (16-Pixel-Kachel) oder mit a davor in ein Gebiet,
/// --GBA_ORTLOG=Bilder schreibt alle so viele Bilder auf, wo er steht, --GBA_ORTROMS=Datei|Datei vergleicht, was die Fassungen der ROM liefern.
/// </summary>
internal static class PlaceTest
{
    private static readonly string[] s_trip = Game.Launch.Get("GBA_ORTREISE")?.Split(';', StringSplitOptions.RemoveEmptyEntries) ?? [];
    private static readonly int s_every = int.TryParse(Game.Launch.Get("GBA_ORTLOG"), out int n) ? n : 0;
    private static int s_next;
    public static Action<int> Colors;

    public static void Frame(long frame, Action<string> log)
    {
        if (s_every == 0 && s_trip.Length == 0) return;
        if (s_next == 0 && Game.Launch.Has("GBA_ORTROMS")) { Compare(Game.Launch.Get("GBA_ORTROMS").Split('|'), log); s_next = 0; if (s_trip.Length == 0) { log("TEST ROMS FERTIG"); return; } }
        if (s_next < s_trip.Length)
        {
            var p = s_trip[s_next].Split(':');
            if (frame >= int.Parse(p[0]))
            {
                s_next++;
                if (p[1] == "ende") { log("TEST ORTE FERTIG"); return; }
                if (p[1] == "wahl") { Choice = p[2]; log($"ORT {frame} Wahl {Choice}"); return; }
                if (p[1] == "gabe") { (Game.Memory.hud_cur_item, Game.Memory.current_item_y) = (byte.Parse(p[2]), byte.Parse(p[3])); return; }
                if (p[1] == "farbe") { (Game.Memory.orange_blue_barrier_state, Game.Memory.submodule_index) = ((byte)(Game.Memory.orange_blue_barrier_state ^ 1), 22); return; }       // wie ein getroffener Kristallschalter
                if (p[1] == "farben") { Colors?.Invoke(int.Parse(p[2])); return; }       // GBA-Farben 0, 1, 2
                if (p[1] == "schub") { (Game.Link.X, Game.Link.Y) = (Game.Link.X + int.Parse(p[2]), Game.Link.Y + int.Parse(p[3])); return; }
                if (p[1] == "palast") { Game.Memory.cur_palace_index_x2 = byte.Parse(p[2]); return; }
                if (p[1] == "stand") { Game.Memory.sram_progress_indicator = byte.Parse(p[2]); return; }
                int x = int.Parse(p[2]), y = int.Parse(p[3]);
                log($"ORT {frame} nach {p[1]} {x},{y}");
                if (p[1][0] == 'a') Game.World.ModWorlds.Warp(null, (AreaId)Convert.ToInt32(p[1][1..], 16), x, y);
                else Game.World.Rooms.Enter((RoomId)Convert.ToInt32(p[1], 16), x, y);
            }
        }
        if (s_every == 0 || frame % s_every != 0) return;
        var m = Game.Memory;
        int lx = Game.Link.X, ly = Game.Link.Y;
        string place = Game.World.IsIndoors ? $"Raum {(int)(Game.World.Room ?? 0):X3}" : $"Gebiet {(int)(Game.World.Area ?? 0):X2}";
        string kinds = string.Join(" ", new[] { (8, 12), (8, 17), (8, 23), (8, 28) }.Select(d => Game.World.Tiles.BehaviorAt(lx + d.Item1, ly + d.Item2) is { } k ? $"{(int)k:X2}" : "--"));
        var who = Enumerable.Range(0, 16).Where(k => m.Get_sprite_state(k) != 0).Select(k => $"{m.Get_sprite_type(k):X2}@{((m.Get_sprite_x_hi(k) << 8 | m.Get_sprite_x_lo(k)) & 0x1FF) / 16},{((m.Get_sprite_y_hi(k) << 8 | m.Get_sprite_y_lo(k)) & 0x1FF) / 16}B{m.Get_sprite_B(k)}");
        log($"ORT {frame} {place} {lx & 511},{ly & 511} ({(lx & 511) / 8},{(ly & 511) / 8}) Boden {kinds} Zustand {m.link_player_handler_state}/{m.link_auxiliary_state} Modul {m.main_module_index:X}/{m.submodule_index:X} Palast {m.cur_palace_index_x2} Figuren {string.Join(" ", who)}");
    }

    /// <summary>Mitten im Lauf andere Schalter: "Bild:wahl:Name,Name".</summary>
    public static string Choice { get; private set; } = Game.Launch.Get("GBA_ORTWAHL");

    private static bool s_compared;
    private static void Compare(string[] files, Action<string> log)
    {
        if (s_compared) return;
        s_compared = true;
        foreach (string file in files)
        {
            if (GbaRom.Open(File.ReadAllBytes(file), out var problem) is not { } rom) { log($"ORTROM {problem()}"); continue; }
            string Sum(byte[] x) => Convert.ToHexString(SHA1.HashData(x))[..6];
            byte[] Raw(ushort[] x) { var b = new byte[2 * x.Length]; Buffer.BlockCopy(x, 0, b, 0, b.Length); return b; }
            log($"ORTROM {rom.Region} Raeume " + string.Join(" ", new[] { 0x9E, 0xBE, 0x4D, 0x8B, 0x36, 0xB6, 3 }.Select(r => rom.Place(r)).Select(p => Sum([.. Raw(p.Map), .. p.Things, .. p.Doors, .. p.Secrets, .. p.Blocks, .. p.Figures, p.Tag])))
                + " draussen " + string.Join(" ", new[] { 0x14, 0x44, 0x5D, 0x1B, 0x1C, 0x24, 0x64, 0x56, 0x63, 0x1D, 0x45, 0x16, 0x00, 0x01, 0x09, 0x18, 0x19, 0x28, 0x40, 0x41, 0x42, 0x48, 0x50, 0x68, 0x6D }.Select(s => Sum(Raw(rom.PlaceOutside(s))))));
        }
    }
}
