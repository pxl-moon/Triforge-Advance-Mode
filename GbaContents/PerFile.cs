namespace GbaContents;

/// <summary>Ein Wert, den jeder Spielstand fuer sich haben kann. Get gibt -1, wenn gerade keiner laeuft oder er keinen eigenen hat: dann gilt die Einstellung aus dem Menue.</summary>
internal sealed record PerFile(Func<int> Get, Action<int> Set);
