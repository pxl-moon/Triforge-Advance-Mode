using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace GbaContents;

/// <summary>
/// Im GBA-Spiel gehoert jeder Ton zu einer festen Gruppe, und je Gruppe klingt immer nur einer: Der neue beendet den alten, ausser der alte hat Vorrang
/// (12B36C, Tabelle 1F98D0). Alles Summen, Kraehen und Knurren der Gegner teilt sich eine Gruppe. Triforge legt die Toene von Mods dagegen uebereinander,
/// bis zu 32: Ein Schwarm Bienen klang dadurch wie ein lauter Hall. Beenden kann die Schnittstelle fuer Mods einen Ton nicht, darum der Griff in seine Liste.
/// </summary>
internal sealed class ToneGroups
{
    private const BindingFlags All = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly Type s_audio = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Triforge.Game")?.GetType("Triforge.ZeldaGame.Audio");
    private static readonly IList s_voices = s_audio?.GetField("s_voices", All)?.GetValue(null) as IList;
    private static readonly MethodInfo s_load = s_audio?.GetMethod("Load", All, new[] { typeof(string) });
    private static readonly Action s_lock = s_audio?.GetMethod("ZeldaApuLock", All, Type.EmptyTypes)?.CreateDelegate<Action>();
    private static readonly Action s_unlock = s_audio?.GetMethod("ZeldaApuUnlock", All, Type.EmptyTypes)?.CreateDelegate<Action>();

    private readonly Dictionary<int, (int Number, string Path)> _last = new();       // Gruppe -> der Ton, der dort zuletzt begann
    private readonly uint[] _table;

    public ToneGroups(uint[] table) => _table = table;

    /// <summary>Passt Triforges Tonteil noch? Sonst klingt es wie frueher, alles uebereinander.</summary>
    public static bool Works => s_voices != null && s_load != null && s_lock != null && s_unlock != null;

    /// <summary>Darf dieser Ton jetzt beginnen? Wenn ja, ist der alte seiner Gruppe danach still.</summary>
    public bool Begin(int number, string path)
    {
        if (!Works || number >= _table.Length) return true;
        uint tone = _table[number];
        int group = (int)(tone >> 16 & 0xFF);
        if (_last.TryGetValue(group, out var old))
        {
            object track = s_load.Invoke(null, new object[] { old.Path });
            s_lock();
            try
            {
                for (int i = s_voices.Count - 1; i >= 0; i--)
                {
                    if (s_voices[i] is not ITuple voice || !ReferenceEquals(voice[0], track)) continue;
                    if ((tone & 0x10000000) != 0 && old.Number == number || Rank(tone) < Rank(_table[old.Number])) return false;
                    s_voices.RemoveAt(i);
                }
            }
            finally { s_unlock(); }
        }
        _last[group] = (number, path);
        return true;
    }

    private static int Rank(uint tone) => (tone & 0x04000000) != 0 ? 2 : (tone & 0x02000000) != 0 ? 0 : 1;
}
