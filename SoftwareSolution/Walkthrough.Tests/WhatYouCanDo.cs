using System.Diagnostics;

namespace Walkthrough.Tests;

/// <summary>The identity provider says who you are. What you can do is ours to say (plans/2026-12-04-nankeen.md).</summary>
public class WhatYouCanDo(RunningApp app) : IDisposable
{
    public void Dispose() => Assert.Empty(app.TakeWhatWasBlocked());

    private readonly string _pat = $"pat-{Guid.NewGuid().ToString("N")[..6]}";

    /// <summary>Nobody invited Pat, and Pat does nothing but sign in. The rest happens on the admin's page.</summary>
    [Fact]
    public async Task The_buttons_appear()
    {
        var pat = await app.SomebodyNew(_pat);
        await pat.GoesTo("Vendors");
        await pat.CantAskForAVendor();

        var admin = await app.TheAdmin();
        await admin.GoesTo("People");
        var clicked = Stopwatch.StartNew();
        await admin.Makes(_pat, "Manager");
        await pat.CanAskForAVendor();
        TestContext.Current.TestOutputHelper?.WriteLine($"From the click to the form: {clicked.ElapsedMilliseconds} ms");

        await admin.Makes(_pat, "Newcomer");
        await pat.CantAskForAVendor();
    }

    /// <summary>Everybody has a copy of what they need, so without People nobody's role can change, and that's all.</summary>
    [Fact]
    public async Task Without_People_everyone_is_what_they_were()
    {
        await app.Stop("people");
        try
        {
            await app.SomebodyNew(_pat); // gets in, and the message that says so waits
            var mary = await app.Mary();
            await mary.AsksForAVendor($"Acme {_pat}", $"https://{_pat}.example.com");
            await mary.IsTold($"Acme {_pat}", "Yes");
        }
        finally
        {
            await app.Start("people");
        }

        var admin = await app.TheAdmin();
        await admin.GoesTo("People");
        await admin.Finds(_pat);
    }
}
