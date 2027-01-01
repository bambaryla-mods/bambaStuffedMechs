using System;
using BSMR.Tests;

internal static class Program
{
    private static int Main()
    {
        Console.WriteLine($"BSMR tests against {typeof(Verse.Def).Assembly.GetName().Name}");
        ShortHashRegistrationTests.Run();
        if (ShortHashRegistrationTests.Failures.Count > 0)
        {
            Console.WriteLine($"\n{ShortHashRegistrationTests.Failures.Count} test(s) failed.");
            return 1;
        }
        Console.WriteLine("\nAll tests passed.");
        return 0;
    }
}
