using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Toene des Spiels ohne eigenen Namen in der API. Welcher wohin gehoert, steht in der ROM: ihre Nummern sind den SNES-Toenen
/// ueber die Stellen zugeordnet, an denen beide Fassungen dasselbe tun (Liste in STUDIE.md). 100 = zweiter Kanal, 200 = dritter.
/// </summary>
internal static class Tones
{
    /// <summary>Was es nur auf dem GBA gibt, beim Entpacken aus der ROM des Spielers erzeugt (GbaPack.Sound): 18 ein Schild zerbricht, 2F den Flug abbrechen, 4E ein Schwert steigt auf, 4F sie werden eins, Dauertoene d2 sie fliegen aus, d1 sie kreisen, m21 die Musik zur Liste am Ende.</summary>
    public static readonly string[] Files = { "18", "2F", "4E", "4F", "d1", "d2", "m21" };       // 2F

    /// <summary>Musik im Palast: die ROM spielt 10 (steht am Eingang 85), 0D bei Bossen, 1F am Ende. Es sind dieselben Stuecke wie diese des SNES.</summary>
    public const MusicTrack Palace = (MusicTrack)0x16, Boss = (MusicTrack)0x15, Ending = (MusicTrack)0x21, Silent = (MusicTrack)0xF1, Stop = (MusicTrack)0xF0;

    public const SoundEffect Whoosh = (SoundEffect)0x109;      // Bumerang (ROM 1D)
    public const SoundEffect Bomb = (SoundEffect)0x10C;        // Explosion (29)
    public const SoundEffect Dig = (SoundEffect)0x112;         // Schaufel (24)
    public const SoundEffect BossDies = (SoundEffect)0x222;    // (79)
    public const SoundEffect Knock = (SoundEffect)0x229;       // (5B)

    /// <summary>Der Trefferton richtet sich nach den Marken der Figur (C504A).</summary>
    public static SoundEffect HitOn(Sprite s) =>
        (Game.Memory.sprite_flags[s.Slot] & 2) != 0 ? (SoundEffect)0x221 : (Game.Memory.sprite_flags5[s.Slot] & 0x10) != 0 ? (SoundEffect)0x21C : (SoundEffect)0x208;
}
