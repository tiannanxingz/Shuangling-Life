using System;
using System.Windows;

// Each excursion is confined to the monitor on which it started. A user drag,
// a new command or a task always takes precedence. No global input hooks.
internal sealed class Outing
{
    internal readonly double Home, Destination;
    internal readonly int Rest;
    internal int Leg;
    internal bool Returning { get { return Leg == 2; } }
    internal double Duration { get { return Leg == 1 ? 2.6 : Math.Max(2.3, Math.Abs(Destination-Home) / (Returning ? 104 : 70)); } }
    internal Outing(double start, double left, double right, double distance, int rest)
    {
        Home = Math.Max(left, Math.Min(right, start));
        Rest = rest;
        double l = Home - left, r = right - Home;
        // Settle nearer the closest edge for a nap. Prefer open space for a walk.
        bool toRight = rest == 0 ? r >= l : r < l;
        Destination = Home + (toRight ? Math.Min(distance, r) : -Math.Min(distance, l));
    }
    internal double Position(double seconds)
    {
        if (Leg == 1) return Destination;
        double p = Choreography.Ease(seconds / Duration);
        return Returning ? Destination + (Home - Destination)*p : Home + (Destination - Home)*p;
    }
}

partial class Hero
{
    Outing trip;
    double nextTrip = 55;
    internal void Roaming(bool enable)
    {
        pref.Roam = enable;
        nextTrip = real.Elapsed.TotalSeconds + 4;
        if (!enable && trip != null) EndWalk();
    }
    bool StartWalk(int rest = 0)
    {
        if (life == null || pref.Mode != 0 || paused || reacting || focus != WorkState.Free ||
            down || moving || panel != null || voice != null || gallery?.IsVisible == true ||
            !IsVisible || bridge != null || id != desired || trip != null || click.IsEnabled || IsMouseOver) return false;
        if (rest == 0 && (life.Period == "深夜" || life.Data.Energy < 42 || life.Data.Sleepiness > 70 ||
            life.Data.Fullness < 38 || id == 6 || id == 7 || id == 8)) return false;
        var area = Monitor();
        var route = new Outing(Left, area.Left, Math.Max(area.Left, area.Right - Width),
            Math.Min(320, 305 * sizes[pref.Size]), rest);
        nextTrip = real.Elapsed.TotalSeconds + random.Next(240, 421);
        if (Math.Abs(route.Destination - Left) < 40) return false;
        trip = route;
        if (id == 10) t = elapsed = 0;
        else Select(10, false);
        return true;
    }
    void StopWalk()
    {
        if (trip == null) return;
        trip = null;
        nextTrip = real.Elapsed.TotalSeconds + 240;
    }
    void EndWalk()
    {
        if (trip == null) return;
        StopWalk();
        if (pref.Mode == 0 && !reacting) Select(30, false);
    }
    void StepWalk()
    {
        if (down || moving || IsMouseOver || click.IsEnabled) { StopWalk(); return; }
        if (panel != null || gallery?.IsVisible == true || voice != null)
        {
            EndWalk();
            return;
        }
        var route = trip;
        if (route.Leg != 1)
        {
            double x = route.Position(t);
            if (Math.Abs(Left - x) > .3 || t >= route.Duration) Left = x;
        }
        if (t < route.Duration) return;
        if (route.Rest != 0 || route.Returning)
        {
            StopWalk();
            KeepVisible();
            Select(route.Rest != 0 ? route.Rest : 30, false);
        }
        else
        {
            route.Leg++;
            Select(route.Returning ? 27 : 30, false);
        }
    }
}
