namespace Greengrocer.Client;

/// <summary>Console output for the tour.</summary>
internal static class Tour
{
    private static int step;

    public static void Step(string title)
    {
        Console.WriteLine();
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine($"{++step}. {title}");
        Console.ResetColor();
    }

    public static void Wire(string text)
    {
        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.WriteLine($"   {text}");
        Console.ResetColor();
    }

    public static void Show(string text) => Console.WriteLine($"   {text}");
}
