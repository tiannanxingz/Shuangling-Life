using System;

// This console test has no UI, desktop startup code, network access or artwork.
internal static class SessionFormatTests
{
    public static int Main(string[] args)
    {
        try
        {
            HarnessRuntime.Initialize();
            if (args.Length == 1 && args[0] == "--local-summary")
                return HarnessRuntime.Check();
            TaskFeed.Verify();
            Console.WriteLine("Harness session and balance fixtures passed.");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }
}
