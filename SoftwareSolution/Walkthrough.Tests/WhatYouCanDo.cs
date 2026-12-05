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

        // It's something the admin asked for, so it's on their page (plans/2026-12-05-muslin.md).
        await admin.IsTold($"Make {_pat} a manager", "Done");
        await admin.GoesToTheirOwnPage();
        await admin.SeesOnTheirPage($"Make {_pat} a manager", "Done");

        await admin.GoesTo("People");
        await admin.Makes(_pat, "Newcomer");
        await pat.CantAskForAVendor();
    }

    /// <summary>
    /// Everybody has a copy of what they need, so without People everyone is what they were, and that's all. The admin can
    /// still ask for a change: it waits for People.
    /// </summary>
    [Fact]
    public async Task Without_People_everyone_is_what_they_were_and_a_change_waits()
    {
        var sam = $"sam-{_pat}";
        await app.SomebodyNew(sam);
        var admin = await app.TheAdmin();
        await admin.GoesTo("People");
        await admin.Finds(sam);
        // Mary is made a manager a few seconds after the app starts. Without People, she'd never become one.
        var mary = await app.Mary();

        await app.Stop("people");
        try
        {
            await app.SomebodyNew(_pat); // gets in, and the message that says so waits
            await mary.AsksForAVendor($"Acme {_pat}", $"https://{_pat}.example.com");
            await mary.IsTold($"Acme {_pat}", "Yes");

            await admin.AsksToMake(sam, "Member");
            await admin.IsTold($"Make {sam} a member", "Waiting for an answer");
        }
        finally
        {
            await app.Start("people");
        }

        await admin.IsTold($"Make {sam} a member", "Done");
        await admin.Is(sam, "Member");
        await admin.Finds(_pat);
    }
}
