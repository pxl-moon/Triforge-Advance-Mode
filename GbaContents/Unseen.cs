using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Grafikblaetter des Spiels lesen und ersetzen, ohne Spuren zu hinterlassen. Im japanischen Spiel merkt sich der Entpacker drei Bytes in 200 bis 202 (Triforge: DecompressorPointerKept), und genau dort zaehlen
/// der Vorspann und die Spielstand-Auswahl: wer dort jede Sekunde ein Blatt ansieht, haelt sie an. Auch beim Ersetzen entpackt Triforge das Blatt noch einmal. Gefunden hat es der Chat von Broadcast Mode.
/// </summary>
internal static class Unseen
{
    public static T Peek<T>(Func<T> read)
    {
        var ram = Game.Memory.g_ram;
        var (a, b, c) = (ram[200], ram[201], ram[202]);
        try { return read(); }
        finally { (ram[200], ram[201], ram[202]) = (a, b, c); }
    }
    public static void Peek(Action change) => Peek(() => { change(); return true; });
}
