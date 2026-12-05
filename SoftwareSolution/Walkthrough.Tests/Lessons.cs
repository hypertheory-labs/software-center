namespace Walkthrough.Tests;

/// <summary>What this app is for showing, one idea at a time. The thinking is in notes/guide.md.</summary>
public class Lessons(RunningApp app) : IDisposable
{
    // A policy breaks things quietly: a style that's missing, a button that does half its job.
    public void Dispose() => Assert.Empty(app.TakeWhatWasBlocked());

    // Every lesson has names of its own, because they share the app.
    private readonly string _tag = Guid.NewGuid().ToString("N")[..6];
    private string Vendor => $"Acme {_tag}";
    private string Address => $"https://{_tag}.example.com";
    private string Item => $"Rocket {_tag}";

    /// <summary>
    /// The id is made when you start filling in the form, not when you send it. So if the reply is
    /// lost, the page can send it again without asking for two.
    /// </summary>
    [Fact]
    public async Task Asking_twice_is_asking_once()
    {
        var mary = await app.Mary();
        var keys = new List<string>();
        var sentAgain = new TaskCompletionSource();
        await mary.Page.RouteAsync("**/api/intents/add-vendor", async route =>
        {
            keys.Add(route.Request.Headers["idempotency-key"]);
            var reply = await route.FetchAsync(); // the server got it, and answered...
            if (keys.Count == 1) await route.AbortAsync(); // ...but the answer never made it back
            else
            {
                await route.FulfillAsync(new() { Response = reply });
                sentAgain.TrySetResult();
            }
        });

        await mary.AsksForAVendor(Vendor, Address);

        // She may be told before the page sends it again: the answer comes on the event stream too.
        await mary.IsTold(Vendor, "Yes");
        await sentAgain.Task.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
        await mary.IsTold(Vendor, "Yes");
        await mary.SeesTheVendor(Vendor);
        Assert.Equal(2, keys.Count);
        Assert.Single(keys.Distinct());
    }

    /// <summary>
    /// The page has a copy of the BFF's copy of the list. It can be old. All that costs is a no that
    /// could have come sooner, and we can say why.
    /// </summary>
    [Fact]
    public async Task Your_list_was_old_and_thats_ok()
    {
        var sue = await app.Sue();
        var mary = await app.Mary();
        await sue.StartsAskingForAVendor($"Sue's {_tag}");

        await mary.AsksForAVendor(Vendor, Address);
        await mary.IsTold(Vendor, "Yes");
        await sue.SeesTheVendor(Vendor); // without doing anything
        await sue.FillsInTheRest(Address);

        await sue.IsWarned($"{Vendor} is already at");
        await sue.Asks(); // it's only a hint: the page isn't the one that decides
        await sue.IsTold($"Sue's {_tag}", "No", $"{Vendor} was added at", "while you were filling this in");
    }

    /// <summary>The request is saved before it's sent on, so it doesn't matter who's awake.</summary>
    [Fact]
    public async Task The_service_is_down_and_the_request_isnt_lost()
    {
        var mary = await app.Mary();
        await mary.GoesTo("Vendors");
        await app.Stop("vendors");
        try
        {
            await mary.AsksForAVendor(Vendor, Address);
            await mary.IsTold(Vendor, "Waiting for an answer");
            await mary.Reloads();
            await mary.IsTold(Vendor, "Waiting for an answer");
        }
        finally
        {
            await app.Start("vendors");
        }

        await mary.IsTold(Vendor, "Yes");
    }

    /// <summary>
    /// "Pending" mustn't mean "forgotten". The BFF asks again by itself, then says that it's late. It never says
    /// no, because it isn't the one that decides, and the answer still counts when it comes.
    /// </summary>
    [Fact]
    public async Task If_nobody_answers_you_are_told()
    {
        var mary = await app.Mary();
        await mary.GoesTo("Vendors");
        await app.Stop("vendors");
        try
        {
            await mary.AsksForAVendor(Vendor, Address);
            await mary.IsTold(Vendor, "Waiting for an answer", "This is taking longer than it should.");
        }
        finally
        {
            await app.Start("vendors");
        }

        await mary.IsTold(Vendor, "Yes");
        await mary.SeesTheVendor(Vendor); // it was asked for twice, and there's one
    }

    /// <summary>
    /// Accounts Payable is another team's, and a vendor needs an account there. We don't need it to say
    /// yes: we add the vendor, and go on asking. What can't be done yet is on the page, not in the way.
    /// </summary>
    [Fact]
    public async Task Their_system_is_down_and_ours_isnt()
    {
        var mary = await app.Mary();
        await app.Stop("accounts-payable");
        try
        {
            await mary.AsksForAVendor(Vendor, Address);
            await mary.IsTold(Vendor, "Yes");
            await mary.SeesItCantBePaidYet(Vendor);
        }
        finally
        {
            await app.Start("accounts-payable");
        }

        await mary.SeesItCanBePaid(Vendor); // without doing anything
    }

    /// <summary>Nothing is held open while it waits: no transaction, no lock, no request. It could be days.</summary>
    [Fact]
    public async Task The_answer_can_wait_for_a_person()
    {
        var (mary, earl) = (await app.Mary(), await app.Earl());
        await mary.AsksForAVendor(Vendor, Address);
        await mary.IsTold(Vendor, "Yes");
        await mary.SeesItCanBePaid(Vendor);

        await earl.ProposesAnItem(Vendor, Item);
        await earl.IsTold(Item, "Waiting for a manager");
        await earl.Reloads();
        await earl.IsTold(Item, "Waiting for a manager");

        await mary.GoesTo("Catalog");
        await mary.Approves(Item);

        await earl.IsTold(Item, "Yes");
        await earl.SeesInTheCatalog(Item);
    }

    /// <summary>A decision is a request too. Both managers saw it waiting, and both were right to decide.</summary>
    [Fact]
    public async Task Two_managers_decide_and_one_counts()
    {
        var (mary, sue, earl) = (await app.Mary(), await app.Sue(), await app.Earl());
        await mary.AsksForAVendor(Vendor, Address);
        await mary.IsTold(Vendor, "Yes");
        await mary.SeesItCanBePaid(Vendor);
        await earl.ProposesAnItem(Vendor, Item);

        // Hold both decisions until both are made, then let them go together.
        var bothDecided = new TaskCompletionSource();
        var decisions = 0;
        foreach (var manager in new[] { mary, sue })
        {
            await manager.GoesTo("Catalog");
            await manager.SeesWaitingForAManager(Item);
            await manager.Page.RouteAsync("**/api/intents/review-item", async route =>
            {
                if (Interlocked.Increment(ref decisions) == 2) bothDecided.SetResult();
                await bothDecided.Task;
                await route.ContinueAsync();
            });
        }

        await Task.WhenAll(mary.Approves(Item), sue.Approves(Item));

        const string counted = "Done", tooLate = "It had already been approved.";
        string[] heard =
        [
            await mary.HearsAbout($"Approve {Item}", counted, tooLate),
            await sue.HearsAbout($"Approve {Item}", counted, tooLate),
        ];
        Assert.Equal([counted, tooLate], heard.Order());
        await earl.IsTold(Item, "Yes"); // once, whoever it was
    }

    /// <summary>
    /// Catalog hears which vendors can be paid, and keeps its own copy. Being payable never goes back, so an
    /// old copy can only say "not yet" when it could have said yes. Nobody's work is lost: the item goes on waiting.
    /// </summary>
    [Fact]
    public async Task A_no_can_turn_into_a_yes()
    {
        var (mary, earl) = (await app.Mary(), await app.Earl());
        await app.Stop("accounts-payable");
        try
        {
            await mary.AsksForAVendor(Vendor, Address);
            await mary.IsTold(Vendor, "Yes");
            await earl.ProposesAnItem(Vendor, Item); // costs nothing, so there's no need to wait
            await mary.GoesTo("Catalog");
            await mary.Approves(Item);
            await mary.IsTold($"Approve {Item}", "No", "We can't pay that vendor yet.");
            await earl.IsTold(Item, "Waiting for a manager"); // the no was Mary's
        }
        finally
        {
            await app.Start("accounts-payable");
        }

        await mary.GoesTo("Vendors");
        await mary.SeesItCanBePaid(Vendor);
        await mary.GoesTo("Catalog");
        await mary.Approves(Item);
        await earl.IsTold(Item, "Yes");
        await earl.SeesInTheCatalog(Item);
    }

    /// <summary>
    /// VendorManagement has the vendor and Catalog has its items, so removing one is a conversation. This
    /// is when the other side doesn't answer: give up, say so, and undo whatever it may still do.
    /// </summary>
    [Fact]
    public async Task No_transaction_covers_this_so_it_can_be_undone()
    {
        var (mary, earl) = (await app.Mary(), await app.Earl());
        await mary.AsksForAVendor(Vendor, Address);
        await mary.IsTold(Vendor, "Yes");

        await app.Stop("catalog");
        try
        {
            await mary.RemovesTheVendor(Vendor);
            await mary.IsTold($"Remove {Vendor}", "We couldn't check the catalog, so nothing was removed.");
        }
        finally
        {
            await app.Start("catalog");
        }

        // Catalog now gets "close it" and "never mind", and ends up open.
        await mary.SeesTheVendor(Vendor);
        await earl.ProposesAnItem(Vendor, Item);
        await mary.GoesTo("Catalog");
        await mary.SeesWaitingForAManager(Item);
    }

    /// <summary>
    /// Everything you've asked for is on your own page, and what's still waiting is at the top. The other pages only
    /// list what's about them. Making somebody a manager isn't there yet: it isn't an intent (plans/2026-12-05-challis.md).
    /// </summary>
    [Fact]
    public async Task Everything_you_asked_for_is_on_your_own_page()
    {
        var mary = await app.Mary();
        await mary.AsksForAVendor(Vendor, Address);
        await mary.IsTold(Vendor, "Yes");
        await mary.SeesItCanBePaid(Vendor);

        await mary.ProposesAnItem(Vendor, Item);
        await mary.IsTold(Item, "Waiting for a manager");
        await mary.IsntToldHere(Vendor);

        // Newer, and decided.
        await mary.AsksForAVendor($"{Vendor} too", $"https://{_tag}-too.example.com");
        await mary.IsTold($"{Vendor} too", "Yes");

        await mary.GoesToTheirOwnPage();
        await mary.SeesOnTheirPage(Item, "Waiting for a manager");
        await mary.SeesOnTheirPage($"{Vendor} too", "Yes");
        Assert.True(await mary.SeesAboveOnTheirPage(Item, $"{Vendor} too")); // still waiting, so it's at the top
    }
}
