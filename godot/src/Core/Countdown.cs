namespace SpaceGarden.Core;

// A wait shown counting down live once it's under a minute (Jeremy, Dec 3, from the beta: "ETA under 1m" told a
// player nothing), steady second by second. The wait comes in as an estimate, again at each refresh: for genes it's
// the genes still lacking at the rate they arrive now, which stands still between deliveries and drops as one lands,
// so shown as it comes it would stall and leap. Instead the countdown runs on the clock, and takes the estimate
// again only when they part by more than Slack (a rate that really changed: a lab planted or pruned, a Bloomling
// blooming): then it jumps to it, up or down, once. Never under 1 s while the estimate says it's still to come.
public sealed class Countdown
{
    // Counted down live below this, in seconds; above it the estimate shows as it comes (in minutes).
    public const double Range = 60;
    // How far apart the count and the estimate may drift before the count takes the estimate: this share of it, or
    // MinSlack seconds, whichever is more.
    public const double Slack = 0.25, MinSlack = 4;

    double? shown;
    double shownAt;

    // The wait to show now, in seconds (null: none to show, as the estimate), given the latest estimate and the clock
    // (in seconds, any origin).
    public double? Track(double? estimate, double now)
    {
        if (estimate is not { } target || target <= 0 || target >= Range || shown is not { } last || last >= Range)
            return Set(estimate, now);
        double ticked = Math.Max(1, last - (now - shownAt));
        return Math.Abs(target - ticked) > Math.Max(MinSlack, target * Slack) ? Set(target, now) : Set(ticked, now);
    }

    double? Set(double? value, double now)
    {
        shown = value;
        shownAt = now;
        return value;
    }
}
