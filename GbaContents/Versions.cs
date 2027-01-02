using System.Reflection;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Drei Punkte, in denen sich schon die Fassungen des SNES-Spiels unterscheiden. Triforge kennt beide Wege und waehlt nach der Fassung des Spielers (CodeDifference); das GBA geht
/// immer einen davon. Der Schalter stellt genau diesen Merker um, der Ablauf bleibt der von Triforge:
/// Ganons Fackeln (Sprite_D6_Ganon, ROM 109C38): vor jedem Blinzeln gehen beide aus, auch die rechte. In den ersten Fassungen (USA, Japan 1.0 und 1.1) bleibt sie sonst fuer immer an.
/// Bomben im flachen Wasser (Ancilla07_Bomb, ROM 11C2A4): immer der Schatten, nie Wasserringe oder Gras.
/// Speere im Vorspann (Sprite_SimulateSoldier, ROM B8A86): auch die Soldaten im Verlies und am Altar tragen sie.
/// </summary>
internal sealed class Versions
{
    private const BindingFlags All = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private readonly ModContext _ctx;
    private readonly FieldInfo _now, _has;
    private readonly (string Name, int At, Func<bool> Wanted)[] _points;
    private readonly Dictionary<(object, int), bool> _own = new();

    public Versions(ModContext ctx)
    {
        _ctx = ctx;
        var game = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Triforge.Game");
        _now = game?.GetType("Triforge.ZeldaGame.GameCode")?.GetField("s_revision", All);
        _has = game?.GetType("Triforge.ZeldaGame.CodeRevision")?.GetField("_has", All);
        var all = game?.GetType("Triforge.ZeldaGame.CodeDifference");
        int At(string name) => all != null && Enum.IsDefined(all, name) ? Convert.ToInt32(Enum.Parse(all, name)) : -1;
        _points = new (string, int, Func<bool>)[] { ("GanonTorches", At("GanonTorchesBeforeHisBlink"), () => GanonTorches), ("BombShadow", At("NoBombRipples"), () => BombShadow), ("IntroSpears", At("AttractSpearGuardsOnly"), () => Spears) };
    }

    public bool GanonTorches { get => _ctx.Settings.Get("GanonTorches", true); set => _ctx.Settings.Set("GanonTorches", value); }
    public bool BombShadow { get => _ctx.Settings.Get("BombShadow", false); set => _ctx.Settings.Set("BombShadow", value); }
    public bool Spears { get => _ctx.Settings.Get("IntroSpears", false); set => _ctx.Settings.Set("IntroSpears", value); }

    public void Frame()
    {
        object now = _now?.GetValue(null);
        if (now == null || _has?.GetValue(now) is not bool[] has) return;
        foreach (var (name, at, wanted) in _points)
        {
            if (at < 0 || at >= has.Length) continue;
            if (!_own.TryGetValue((now, at), out bool own)) _own[(now, at)] = own = has[at];
            bool to = own || wanted();
            if (has[at] == to) continue;
            has[at] = to;
            _ctx.Log($"FASSUNG {name}: {(to ? "wie GBA" : "wie im eigenen Spiel")}");
        }
    }
}
