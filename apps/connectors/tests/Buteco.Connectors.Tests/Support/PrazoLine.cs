namespace Buteco.Connectors.Tests.Support;

/// <summary>
/// A linha <c>[prazo]</c> (convenção da F4c2; change testes-com-relogio-real, #398, design D4): o trecho com
/// prazo de relógio real imprime a própria duração, que chega ao <c>.trx</c>. É a medida que decide a folga
/// de cada prazo, com a CPU da rodada, e não a suposição.
/// </summary>
public static class PrazoLine
{
    public static void Write(string callerFile, int callerLine, TimeSpan elapsed) =>
        Console.WriteLine($"[prazo] {Path.GetFileName(callerFile)}:{callerLine}: {elapsed.TotalMilliseconds:F0} ms");

    public static void Write(string label, TimeSpan elapsed) =>
        Console.WriteLine($"[prazo] {label}: {elapsed.TotalMilliseconds:F0} ms");
}
