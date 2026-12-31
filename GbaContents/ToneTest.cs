using Triforge.Api;

namespace GbaContents;

/// <summary>Nur fuer Testlaeufe: --GBA_TOENE=Ordner nimmt alle Toene und Musikstuecke des Spiels auf, zum Vergleich mit denen der GBA-ROM (GbaSound).</summary>
internal sealed class ToneTest
{
    private readonly ModContext _ctx;
    private readonly string _folder;
    private readonly SoundBus _bus;
    private readonly List<float> _heard = new();
    private readonly List<(string Name, Action Play, int Frames)> _jobs = new();
    private int _job = -1, _left, _rate;

    public ToneTest(GbaContentsMod mod, ModContext ctx, string folder)
    {
        (_ctx, _folder) = (ctx, folder);
        Directory.CreateDirectory(folder);
        _bus = Game.Sound.CreateBus(ctx, "Tontest");
        _bus.Return = 0;
        _bus.Process = b => { lock (_heard) { _rate = b.SampleRate; foreach (float x in b.Input) _heard.Add(x); } };
        for (int n = 1; n < 0x40; n++) foreach (int part in new[] { 0x100, 0x200 })
        {
            var tone = (SoundEffect)(part + n);
            _jobs.Add(($"{part + n:X3}", () => { (_bus.Effects, _bus.Music, _bus.Ambients) = (1, 0, 0); Game.Sound.PlayEffect(tone); }, 66));
        }
        foreach (string name in Tones.Files) _jobs.Add(("gba_" + name, () => { (_bus.Effects, _bus.Music, _bus.Ambients) = (1, 0, 0); if (!_bus.PlayEffectFile(_ctx, mod.Pack.Sound(name), 0, 1)) _ctx.LogWarning("fehlt " + name); }, 100));
        if (!Game.Launch.Has("GBA_EFFEKTE")) for (int n = 1; n < 0x23; n++) { var track = (MusicTrack)n; _jobs.Add(($"m{n:X2}", () => { (_bus.Effects, _bus.Music, _bus.Ambients) = (0, 1, 0); Game.Sound.PlayMusic(track); }, 240)); }
    }

    public void Frame()
    {
        if (_job < 0) { Game.Sound.StopMusic(); (_job, _left) = (0, 60); return; }
        if (--_left > 0) return;
        if (_heard.Count > 0 && _job > 0) Save(_jobs[_job - 1].Name);
        if (_job == _jobs.Count) { _ctx.Log("TEST TOENE FERTIG"); _job++; _left = 1 << 30; return; }
        lock (_heard) _heard.Clear();
        _jobs[_job].Play();
        _left = _jobs[_job++].Frames;
    }

    private void Save(string name)
    {
        short[] x;
        lock (_heard) x = _heard.Select(v => (short)Math.Clamp(v * 32767, -32768, 32767)).ToArray();
        GbaSound.Save(Path.Combine(_folder, name + ".wav"), x, _rate);
    }
}
