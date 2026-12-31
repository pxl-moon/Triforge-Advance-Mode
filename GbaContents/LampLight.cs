using System.Reflection;
using Microsoft.Xna.Framework;
using Triforge.Presentation.Ui;

namespace GbaContents;

/// <summary>
/// Das HD-Licht am Rand eines Raums, aus dem fertigen Bild gemessen: Grundlicht und runde Scheine der Lampen. Aus den gemessenen Stellen im Raum
/// werden Ort und Farbe der Lampen bestimmt, damit derselbe Schein neben dem Raum weiterlaeuft. Was an der Kante noch fehlt, gleicht ein Rest je
/// Hoehe aus, der nach aussen verschwindet.
/// </summary>
internal sealed class LampLight
{
    public readonly record struct Sample(float X, float Y, Vector3 Light);                   // X ab dem linken Rand des Raums, Y in Weltpixeln
    private readonly record struct Lamp(float X, float Y, Vector3 Light);

    public const int Reach = 104;                                                            // so tief im Raum wird gemessen
    private const float Fade = 56;
    // der Schein einer Lampe nach Abstand (je 6 Pixel), an vier Raeumen des Palasts gemessen
    private static readonly float[] s_glow = { 1.169f, 1.127f, 1.075f, 1, 0.909f, 0.818f, 0.731f, 0.638f, 0.524f, 0.394f, 0.276f, 0.173f, 0.094f, 0.044f, 0.017f, 0.007f, 0, 0 };

    private readonly Lamp[][] _lamps = { Array.Empty<Lamp>(), Array.Empty<Lamp>() };
    private readonly Vector3[][] _rest = { null, null };
    private Sample[][] _edge;                                                                 // was an der Kante gemessen wurde, ohne das Flackern
    private int _top;
    private float _wide;

    /// <summary>Wie hell die Flammen im gerade gezeigten Bild flackern: Triforge rechnet dafuer eine Zahl fuer alle (1: im Mittel; auch wenn eine andere Version sie nicht hat).</summary>
    public static float Flicker => Lantern.Read("Flicker") is { } f && f > 0.5f && f < 2 ? f : 1;

    public Vector3 Ground { get; private set; }
    /// <summary>So hell war diese Seite bei der Messung gerade durch die Flammen-Animation (1: im Mittel).</summary>
    public readonly float[] Pulse = { 1, 1 };

    /// <summary>Wie hell diese Messung die Kante zeigt, gegen eine andere; null: diese Seite hat kein Lampenlicht.</summary>
    public float? Against(LampLight other, int half)
    {
        float own = 0, there = 0;
        foreach (var s in _edge[half]) { own += Mean(s.Light - Ground); there += Mean(other.At(half, s.X, s.Y, 1, other.Pulse[half]) - other.Ground); }
        return there > 0.05f * _edge[half].Length && there > 0 ? own / there : null;
    }

    public int Lamps => _lamps[0].Length + _lamps[1].Length;

    public static LampLight Plain(Vector3 ground) => new() { Ground = ground };

    private static float Glow(float dx, float dy)
    {
        float far = MathF.Sqrt(dx * dx + dy * dy) / 6;
        int i = (int)far;
        return i >= s_glow.Length - 1 ? 0 : s_glow[i] + (s_glow[i + 1] - s_glow[i]) * (far - i);
    }

    // helles Lampenlicht flackert schwaecher mit als schwaches (gemessen: bei 0,27 zu neun Zehnteln, bei 0,7 gut zur Haelfte)
    private static float Shown(Vector3 lamps, float flicker) => 1 + (flicker - 1) * Math.Clamp(1 - 0.62f * lamps.X, 0.4f, 1);

    /// <summary>Das Licht an einer Stelle neben (oder in) dem Raum; half: 0 links, 1 rechts.</summary>
    public Vector3 At(int half, float x, float y, float flicker = 1, float pulse = 1)
    {
        var light = Vector3.Zero;
        foreach (var l in _lamps[half]) { float g = Glow(x - l.X, y - l.Y); if (g > 0) light += l.Light * g; }
        if (_rest[half] is { } rest)
        {
            float far = half == 0 ? -x : x - _wide, keep = Math.Clamp(1 - Math.Max(0, far) / Fade, 0, 1), row = Math.Clamp((y - _top) / 8 - 0.5f, 0, rest.Length - 1.001f);
            light += Vector3.Lerp(rest[(int)row], rest[(int)row + 1], row - (int)row) * (keep * keep);
        }
        return Vector3.Max(Ground + light * (Shown(light, flicker) * pulse / Pulse[half]), Vector3.Zero);
    }

    /// <param name="edge">Die aeussersten Pixel des Raums, einzeln: dort laeuft das Licht flacher aus als der Schein einer Lampe.</param>
    /// <param name="ground">Das dunkelste Grundlicht, das bisher gemessen wurde (null: noch keins).</param>
    public static LampLight Fit(List<Sample> all, List<Sample> edge, float wide, int top, int rows, Vector3? ground, float flicker, bool sure = false)
    {
        if (all.Count < 24) return null;
        float Low(Func<Sample, float> of) { var s = all.Select(of).Order().ToArray(); return s[s.Length * 8 / 100]; }
        float High(Func<Sample, float> of) { var s = all.Select(of).Order().ToArray(); return s[s.Length * 92 / 100]; }
        var low = new Vector3(Low(s => s.Light.X), Low(s => s.Light.Y), Low(s => s.Light.Z));
        bool even = High(s => s.Light.X) - low.X < 0.02f;                                    // ueberall gleich hell: ohne HD-Licht oder ohne Lampe
        var to = new LampLight { Ground = sure ? ground.Value : ground is { } g && !even ? Vector3.Min(g, low) : low, _top = top, _wide = wide };
        Sample[] Steady(IEnumerable<Sample> of) => of.Select(s => s with { Light = to.Ground + (s.Light - to.Ground) / Shown(s.Light - to.Ground, flicker) }).ToArray();
        to._edge = new[] { Steady(edge.Where(s => s.X < 8)), Steady(edge.Where(s => s.X > wide - 8)) };
        for (int half = 0; half < 2; half++) to.Half(half, Steady(all.Where(s => half == 0 ? s.X < Reach : s.X > wide - Reach)), to._edge[half], rows, even);
        return to;
    }

    /// <summary>Ist das Licht an der Kante dieser Seite (0 links, 1 rechts) schon gemessen?</summary>
    public readonly bool[] Seen = new bool[2];

    private void Half(int half, Sample[] at, Sample[] edge, int rows, bool even)
    {
        if (!even && at.Length > 12)
        {
            _lamps[half] = Find(at, half);
            var kept = at.Where(s => MathF.Abs(Mean(s.Light - At(half, s.X, s.Y))) < 0.15f).ToArray();      // Ausreisser: etwas liegt ueber dem Bild
            if (kept.Length < at.Length && kept.Length > 12) { _lamps[half] = Array.Empty<Lamp>(); _lamps[half] = Find(kept, half); at = kept; }
        }
        // der Rest an der Kante, je 8 Pixel Hoehe; wo nichts gemessen ist, zwischen den Nachbarn
        var rest = new Vector3?[rows];
        foreach (var r in edge.GroupBy(s => (int)((s.Y - _top) / 8))) if (r.Key >= 0 && r.Key < rows && r.Count() > 2) rest[r.Key] = r.Aggregate(Vector3.Zero, (v, s) => v + s.Light - At(half, half * _wide, s.Y)) / r.Count();
        if (rest.All(r => r == null)) { _lamps[half] = Array.Empty<Lamp>(); return; }      // die Kante ist noch gar nicht zu sehen: nur das Grundlicht
        Seen[half] = true;
        var full = new Vector3[rows];
        for (int i = 0; i < rows; i++)
        {
            int a = i, b = i;
            while (a >= 0 && rest[a] == null) a--;
            while (b < rows && rest[b] == null) b++;
            full[i] = a < 0 ? rest[b].Value : b >= rows ? rest[a].Value : a == b ? rest[a].Value : Vector3.Lerp(rest[a].Value, rest[b].Value, (i - a) / (float)(b - a));
        }
        _rest[half] = full;
    }

    private static float Mean(Vector3 v) => (v.X + v.Y + v.Z) / 3;

    // die Lampen suchen: immer die Stelle, deren Schein vom Rest am meisten erklaert, dann alle Staerken neu anpassen
    private Lamp[] Find(Sample[] at, int half)
    {
        int n = at.Length;
        var want = at.Select(s => Mean(s.Light - Ground)).ToArray();
        float first = half == 0 ? 0 : _wide - Reach, bottom = at.Max(s => s.Y), up = at.Min(s => s.Y);
        var places = new List<(float X, float Y, float[] G, float Norm)>();
        for (float y = up - 40; y <= bottom + 40; y += 8)
            for (float x = first; x <= first + Reach; x += 8)
            {
                var g = new float[n]; float sum = 0;
                for (int i = 0; i < n; i++) { g[i] = Glow(at[i].X - x, at[i].Y - y); sum += g[i] * g[i]; }
                if (sum > 0.5f) places.Add((x, y, g, MathF.Sqrt(sum)));                      // zu weit weg von allem Gemessenen: nicht zu bestimmen
            }
        var chosen = new List<int>(); var power = new List<float>(); var rest = (float[])want.Clone();
        while (chosen.Count < 12)
        {
            int best = -1; float most = 0;
            for (int p = 0; p < places.Count; p++)
            {
                float s = 0; var g = places[p].G;
                for (int i = 0; i < n; i++) s += g[i] * rest[i];
                if (s / places[p].Norm > most) (best, most) = (p, s / places[p].Norm);
            }
            if (best < 0 || most * most / n < 2e-5f || chosen.Contains(best)) break;
            chosen.Add(best); power.Add(0);
            rest = Solve(want, chosen.Select(c => places[c].G).ToArray(), power);
            if (rest.Sum(r => r * r) / n < 0.006f * 0.006f) break;
        }
        if (chosen.Count == 0) return Array.Empty<Lamp>();
        var glows = chosen.Select(c => places[c].G).ToArray();
        var colors = new List<float>[3];
        for (int c = 0; c < 3; c++)
        {
            float Of(Vector3 v) => c == 0 ? v.X : c == 1 ? v.Y : v.Z;
            colors[c] = new List<float>(power);
            Solve(at.Select(s => Of(s.Light - Ground)).ToArray(), glows, colors[c]);
        }
        return chosen.Select((p, i) => new Lamp(places[p].X, places[p].Y, new Vector3(colors[0][i], colors[1][i], colors[2][i]))).ToArray();
    }

    // Staerken ohne negative Werte, reihum angepasst; zurueck kommt, was uebrig bleibt
    private static float[] Solve(float[] want, float[][] glows, List<float> power)
    {
        var rest = (float[])want.Clone();
        for (int k = 0; k < glows.Length; k++) for (int i = 0; i < rest.Length; i++) rest[i] -= glows[k][i] * power[k];
        for (int round = 0; round < 50; round++)
            for (int k = 0; k < glows.Length; k++)
            {
                float a = 0, b = 0; var g = glows[k];
                for (int i = 0; i < rest.Length; i++) { a += g[i] * rest[i]; b += g[i] * g[i]; }
                float now = Math.Max(0, power[k] + a / b), by = now - power[k];
                if (by == 0) continue;
                power[k] = now;
                for (int i = 0; i < rest.Length; i++) rest[i] -= g[i] * by;
            }
        return rest;
    }
}

/// <summary>
/// Links Laterne, wie Triforge sie in dunklen Raeumen ins Bild rechnet: ein Kegel in seine Blickrichtung und ein kleiner Schein um ihn.
/// Ort und Staerke stehen in jedem Bild fest; die Form ist aus Triforges Lichtprogramm gelesen.
/// </summary>
internal sealed record Lantern(float X, float Y, float FaceX, float FaceY, float Reach, float Power, float Base)
{
    private static readonly Type s_scene = typeof(UiPainter).Assembly.GetType("Triforge.Presentation.Hd.HdScene");
    private static readonly Dictionary<string, FieldInfo> s_fields = new();

    /// <summary>Ein Wert von Triforges Licht im gerade gezeigten Bild; null, wenn diese Version ihn nicht hat.</summary>
    public static float? Read(string name)
    {
        if (!s_fields.TryGetValue(name, out var field)) s_fields[name] = field = s_scene?.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        return field?.GetValue(null) is float f ? f : null;
    }

    public static bool Known => Read("LightX") != null && Read("LightR2") != null && Read("LightStrength") != null;

    /// <summary>Die Laterne im gerade gezeigten Bild. left, top: wo die linke obere Ecke des Bildes in den Koordinaten des Aufrufers liegt.</summary>
    public static Lantern Now(float left, float top) => Read("LightX") is { } x && Read("LightY") is { } y && Read("FaceX") is { } fx && Read("FaceY") is { } fy && Read("LightR2") is { } r && Read("LightStrength") is { } s
        ? new(left + x, top + y, fx, fy, r, s * LampLight.Flicker, Read("Ambient") ?? 0.06f) : null;

    private static float Smooth(float t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }

    public float At(float x, float y)
    {
        float dx = x - X, dy = y - Y, far = MathF.Sqrt(dx * dx + dy * dy);
        if (Reach <= 0 || Power <= 0 || far > Reach) return 0;
        float cone = (1 - Smooth((far - 0.35f * Reach) / (0.65f * Reach))) * (far < 1 ? 1 : Smooth(((dx * FaceX + dy * FaceY) / far - 0.45f) / 0.35f));
        return Math.Max(cone, 0.6f * (1 - Smooth((far - 4) / 10))) * Power;
    }

    /// <summary>So stark ist das Licht an dieser Stelle (0 bis 1), mit dem Grundlicht des Raums.</summary>
    public float Level(float x, float y) => Math.Min(1, Base + At(x, y));
}

/// <summary>
/// Welche Farbe Triforge aus der Staerke des Laternenlichts macht: schwach blaeulich, stark warm. Die Kurve ist mit den ueblichen Lichteinstellungen
/// auf der leeren Kachel gemessen; bei anderen Einstellungen wird sie im Spiel auf dem Streifen neben der Wand nachgelernt.
/// </summary>
internal sealed class LanternGlow
{
    private const float First = 0.06f, Step = 0.047f;
    private static readonly Vector3[] s_curve =
    {
        new(.034f, .034f, .047f), new(.061f, .066f, .092f), new(.095f, .100f, .132f), new(.131f, .136f, .173f), new(.171f, .175f, .216f), new(.214f, .216f, .257f), new(.258f, .257f, .297f),
        new(.307f, .303f, .338f), new(.359f, .350f, .380f), new(.415f, .402f, .423f), new(.471f, .452f, .462f), new(.533f, .507f, .505f), new(.592f, .558f, .543f), new(.661f, .619f, .586f),
        new(.729f, .679f, .628f), new(.798f, .739f, .667f), new(.853f, .787f, .708f), new(.900f, .832f, .748f), new(.951f, .879f, .789f), new(1.001f, .925f, .831f), new(1.060f, .979f, .877f),
    };
    private readonly Vector3?[] _factor = new Vector3?[s_curve.Length];
    private Vector3[] _all;

    private static Vector3 Along(Vector3[] of, float level)
    {
        float at = Math.Clamp((level - First) / Step, 0, of.Length - 1); int i = Math.Min((int)at, of.Length - 2);
        return Vector3.Lerp(of[i], of[i + 1], at - i);
    }

    private static Vector3 Usual(float level) => Along(s_curve, level) * Math.Min(1, level / First);

    public Vector3 Of(float level) => _all == null ? Usual(level) : Usual(level) * Along(_all, level);

    private const int Bright = 5;                       // ab hier ist das Licht hell genug, um daraus auf andere Stufen zu schliessen
    private Vector3 _gain = Vector3.One;

    /// <summary>strip: Messungen auf der leeren Kachel. room: irgendwo im Kegel, wegen der Waende ungenauer, aber gleich nach dem Betreten da.</summary>
    public void Learn(List<(float Level, Vector3 Light)> strip, List<(float Level, Vector3 Light)> room)
    {
        var rough = room.Where(s => s.Level > First + Bright * Step).Select(s => s.Light / Usual(s.Level)).ToArray();
        float Middle(Func<Vector3, float> of) => rough.Select(of).Order().ElementAt(rough.Length / 2);
        if (rough.Length >= 12) _gain = new Vector3(Middle(v => v.X), Middle(v => v.Y), Middle(v => v.Z));
        foreach (var knot in strip.GroupBy(s => (int)MathF.Round((s.Level - First) / Step)))
        {
            if (knot.Key < 0 || knot.Key >= s_curve.Length || knot.Count() < 4) continue;
            var now = knot.Aggregate(Vector3.Zero, (v, s) => v + s.Light / Usual(s.Level)) / knot.Count();
            _factor[knot.Key] = _factor[knot.Key] is { } was ? Vector3.Lerp(was, now, 0.3f) : now;
        }
        // wo noch nichts gemessen ist, gilt der naechste gemessene helle Wert, sonst der Schnitt aus dem Raum
        var known = Enumerable.Range(Bright, _factor.Length - Bright).Where(k => _factor[k] != null).ToArray();
        _all = Enumerable.Range(0, _factor.Length).Select(i => _factor[i] ?? (known.Length > 0 ? _factor[known.MinBy(k => Math.Abs(k - i))].Value : _gain)).ToArray();
    }
}
