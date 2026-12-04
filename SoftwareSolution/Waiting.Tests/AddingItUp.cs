namespace Waiting.Tests;

/// <summary>Only the arithmetic. It works something out, so it can be tested by itself.</summary>
public class AddingItUp
{
    private static readonly DateTimeOffset Monday = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void The_middle_one_the_longest_and_whoever_is_still_waiting()
    {
        var waits = new Waits()
            .Hear("a", "proposed", Monday).Hear("a", "approved", Monday.AddMinutes(5))
            .Hear("b", "proposed", Monday).Hear("b", "turneddown", Monday.AddHours(3))
            .Hear("c", "proposed", Monday).Hear("c", "approved", Monday.AddDays(4))
            .Hear("d", "proposed", Monday.AddDays(2));

        Assert.Equal(
            """
            How long do people wait for a manager?

            Decided: 3. The one in the middle waited 3 hours, and the longest 4 days.
            Still waiting: 1. The longest so far is 5 days.
            """, waits.InWords(Monday.AddDays(7)));
    }

    [Fact]
    public void Its_the_first_time_that_counts_and_retiring_isnt_deciding()
    {
        var waits = new Waits()
            .Hear("a", "proposed", Monday).Hear("a", "proposed", Monday.AddHours(1))
            .Hear("a", "approved", Monday.AddHours(2)).Hear("a", "approved", Monday.AddDays(9))
            .Hear("a", "retired", Monday.AddDays(30));

        Assert.Contains("Decided: 1. The one in the middle waited 2 hours, and the longest 2 hours.", waits.InWords(Monday));
    }

    [Fact]
    public void A_manager_was_looking()
    {
        var waits = new Waits().Hear("a", "proposed", Monday).Hear("a", "approved", Monday.AddMilliseconds(900));

        Assert.Contains("the longest a moment.", waits.InWords(Monday));
    }

    [Fact]
    public void Nobody_has_asked_for_anything()
    {
        var words = new Waits().InWords(Monday);

        Assert.Contains("Decided: 0.", words);
        Assert.Contains("Still waiting: 0.", words);
    }
}
