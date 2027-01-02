using System;

internal static class FollowTests
{
    static void Check(bool ok)
    {
        if (!ok) throw new Exception("Unexpected desktop lifecycle transition");
    }
    static int Main()
    {
        var chat = new FollowState();
        var other = new FollowState();
        Check(chat.Next(true, false) == Transition.None);
        Check(chat.Next(true, true) == Transition.Open);
        Check(chat.Next(true, true) == Transition.None);
        Check(other.Next(true, true) == Transition.Open);
        Check(chat.Next(true, false) == Transition.None);
        Check(chat.Next(true, null) == Transition.None);
        Check(chat.Next(true, true) == Transition.None);
        Check(chat.Next(true, false) == Transition.None);
        Check(chat.Next(true, false) == Transition.None);
        Check(chat.Next(true, false) == Transition.Close);
        Check(other.Next(true, true) == Transition.None);
        Check(chat.Next(true, false) == Transition.None);
        Check(chat.Next(true, true) == Transition.Open);
        Check(chat.Next(false, true) == Transition.None);
        Check(chat.Next(false, false) == Transition.None);
        Check(chat.Next(true, true) == Transition.Open);
        Console.WriteLine("Independent startup, exit, debounce, disable and reopen fixtures passed.");
        return 0;
    }
}
