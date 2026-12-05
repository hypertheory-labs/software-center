using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;

/// <summary>
/// People, when the app starts, because without any nobody could do anything. And a button in the dashboard for everything else,
/// because sometimes you want to start without it. Or: aspire resource bff demo-data
/// </summary>
/// <remarks>
/// It signs in as Mary, Sue, Earl and the admin, and asks for things the way their pages do, so every rule applies.
/// WHY the ids never change: the same request gets the same answer, so it can be pressed twice, or again if it stopped halfway.
/// </remarks>
public static class DemoData
{
    /// <summary>Mary and Sue are managers, and Earl's a member.</summary>
    public static IResourceBuilder<T> WithDemoPeople<T>(this IResourceBuilder<T> bff) where T : IResourceWithEndpoints =>
        bff.OnResourceReady((resource, ready, cancellation) =>
        {
            // In the background, because it waits for People, and the BFF is ready without it.
            _ = Task.Run(async () =>
            {
                var log = ready.Services.GetRequiredService<ResourceLoggerService>().GetLogger(resource);
                for (var tries = 1; ; tries++)
                    try
                    {
                        await AddPeople(new Uri(bff.GetEndpoint("https").Url), cancellation);
                        log.LogInformation("Mary and Sue are managers, and Earl's a member.");
                        return;
                    }
                    // It's started, and that doesn't mean it's answering yet.
                    catch (Exception e) when (tries < 30 && IsOurs(e)) { await Task.Delay(TimeSpan.FromSeconds(2), cancellation); }
                    catch (Exception e) when (IsOurs(e))
                    {
                        log.LogError(e, "Mary, Sue and Earl can't do anything yet. The demo data button tries again.");
                        return;
                    }
            }, cancellation);
            return Task.CompletedTask;
        });

    private static bool IsOurs(Exception e) => e is HttpRequestException or TimeoutException or InvalidOperationException;

    private static async Task AddPeople(Uri bff, CancellationToken cancellation)
    {
        using var mary = await Someone.SignsIn(bff, "mary", cancellation);
        using var sue = await Someone.SignsIn(bff, "sue", cancellation);
        using var earl = await Someone.SignsIn(bff, "earl", cancellation);
        using var admin = await Someone.SignsIn(bff, "admin", cancellation);
        await admin.Is("Admin"); // or the BFF says no before People is asked

        await admin.Makes(31, "mary", "Manager");
        await admin.Makes(32, "sue", "Manager");
        await admin.Makes(33, "earl", "Member");
        await mary.Is("Manager");
        await sue.Is("Manager");
        await earl.Is("Member");
    }

    public static IResourceBuilder<T> WithDemoData<T>(this IResourceBuilder<T> bff) where T : IResourceWithEndpoints =>
        bff.WithCommand("demo-data", "Add demo data",
            async context =>
            {
                try
                {
                    await Add(new Uri(bff.GetEndpoint("https").Url), context.CancellationToken);
                    return CommandResults.Success("There's something in every part of the page now. Sign in as Mary, Sue or Earl.");
                }
                catch (Exception e) when (IsOurs(e))
                {
                    return CommandResults.Failure($"{e.Message} Nothing is lost: press it again and it carries on.");
                }
            },
            new CommandOptions
            {
                Description = "Asks for some vendors and items, as Mary, Sue and Earl would. Pressing it twice does no harm.",
                IconName = "DatabaseArrowUp",
                UpdateState = context => context.ResourceSnapshot.HealthStatus is HealthStatus.Healthy
                    ? ResourceCommandState.Enabled
                    : ResourceCommandState.Disabled,
            });

    private static async Task Add(Uri bff, CancellationToken cancellation)
    {
        await AddPeople(bff, cancellation); // again, in case that didn't work when the app started

        using var mary = await Someone.SignsIn(bff, "mary", cancellation);
        using var sue = await Someone.SignsIn(bff, "sue", cancellation);
        using var earl = await Someone.SignsIn(bff, "earl", cancellation);

        var jetBrains = await mary.AddsAVendor(1, "JetBrains", "https://www.jetbrains.com", "Robin Hill");
        var microsoft = await mary.AddsAVendor(2, "Microsoft", "https://www.microsoft.com", "Kim Reed");
        var acme = await mary.AddsAVendor(3, "Acme", "https://acme.example.com", "Pat Jones");
        var docker = await sue.AddsAVendor(4, "Docker", "https://www.docker.com", "Sam Field");
        await sue.AddsAVendor(5, "Hypertheory", "https://www.hypertheory.com", "Jeff Gonzalez");
        await sue.AddsAVendor(6, "JasperFx", "https://jasperfx.net", "Jeremy Miller");
        await sue.AddsAVendor(7, "JetBrains s.r.o.", "https://www.jetbrains.com/rider", "Robin Hill"); // no: Mary's has that domain

        var rider = await earl.Proposes(11, jetBrains, "Rider", "2026.3", "An IDE for .NET.");
        var code = await earl.Proposes(12, microsoft, "Visual Studio Code", "1.120", "An editor for nearly everything.");
        var skates = await earl.Proposes(13, acme, "Rocket Skates", "1.0", "For getting to meetings.");
        await earl.Proposes(14, docker, "Docker Desktop", "4.70", "Containers on your own machine."); // this one is left waiting

        await mary.Approves(21, rider, jetBrains, "Rider 2026.3");
        await sue.Approves(22, code, microsoft, "Visual Studio Code 1.120");
        await sue.TurnsDown(23, skates, "Rocket Skates 1.0", "We've seen what happens to the coyote.");
    }

    /// <summary>One of the people on the login page, without a browser.</summary>
    private sealed class Someone(HttpClient http, CancellationToken cancellation) : IDisposable
    {
        private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

        public static async Task<Someone> SignsIn(Uri bff, string name, CancellationToken cancellation)
        {
            var http = new HttpClient(new HttpClientHandler
            {
                AllowAutoRedirect = false, // .NET won't follow one from https to http, and the login page is http
                // It's our own development certificate, on this machine, and not everyone has trusted it.
                ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator,
            }) { BaseAddress = bff };

            var login = (await http.GetAsync("/bff/login", cancellation)).Headers.Location
                ?? throw new InvalidOperationException("The BFF didn't send us to the login page.");
            var page = await (await http.PostAsync(login, Form(("username", name)), cancellation))
                .EnsureSuccessStatusCode().Content.ReadAsStringAsync(cancellation);

            // What comes back is a form that a browser would send to the BFF by itself.
            var action = WebUtility.HtmlDecode(Regex.Match(page, "action=\"([^\"]+)\"").Groups[1].Value);
            var fields = Regex.Matches(page, "name=\"([^\"]+)\" value=\"([^\"]*)\"")
                .Select(m => (m.Groups[1].Value, WebUtility.HtmlDecode(m.Groups[2].Value)));
            await http.PostAsync(action, Form([.. fields]), cancellation);

            (await http.GetAsync("/api/intents", cancellation)).EnsureSuccessStatusCode(); // a 401 if that didn't work
            return new Someone(http, cancellation);
        }

        /// <summary>For the admin. If somebody has already said what they are, it's left alone.</summary>
        public async Task Makes(int number, string name, string role)
        {
            Person? person = null;
            await Until(async () =>
            {
                // Until People has heard that the admin turned up, it says no to this.
                var response = await http.GetAsync("/api/people", cancellation);
                if (response.IsSuccessStatusCode)
                    person = (await response.Content.ReadFromJsonAsync<Person[]>(cancellation))!.FirstOrDefault(p => p.Name == name);
                return person is not null;
            }, $"{name} to turn up (is people running?)");

            if (person is not { Version: 1 }) return;
            await Asks(number, "change-role", new { personId = person.Id, role, version = person.Version, name });
            if (await Answer(number, $"{name} to be a {role}") is { Status: not "accepted" } no)
                throw new InvalidOperationException($"{name}: {no.Reason}");
        }

        public Task Is(string role) => Until(
            async () => (await Get<User>("/api/user")).Claims.Any(c => c is { Type: "role" } && c.Value == role), $"the BFF to hear about a {role}");

        /// <returns>The vendor's id. If the answer is no, it's the vendor that was there already.</returns>
        public async Task<Guid> AddsAVendor(int number, string name, string url, string contact)
        {
            var email = $"{contact.Split(' ')[0].ToLowerInvariant()}@example.com";
            await Asks(number, "add-vendor", new { name, url, poc = new { name = contact, email, phone = "555-0100" } });
            var answer = await Answer(number, name);
            return answer.Made ?? answer.Existing ?? throw new InvalidOperationException($"{name}: {answer.Reason}");
        }

        /// <returns>The item's id. There's no answer to wait for: that's up to a manager.</returns>
        public async Task<Guid> Proposes(int number, Guid vendorId, string name, string release, string description)
        {
            await Asks(number, "propose-item", new { vendorId, name, release, description },
                once: async () => (await Vendors()).Any(v => v.Id == vendorId), $"{name}'s vendor to be on the list");
            return Id(number);
        }

        public async Task Approves(int number, Guid itemId, Guid vendorId, string name)
        {
            // Our list can say the vendor can be paid before Catalog knows. Then the answer is "not yet", and that's
            // the answer to that request for good. So ask again, as a new one.
            for (var tries = 0; tries < 5; tries++)
            {
                var request = number + tries * 100;
                await Asks(request, "review-item", new { itemId, approve = true, reason = (string?)null, name },
                    once: async () => await IsWaiting(itemId) && (await Vendors()).Any(v => v.Id == vendorId && v.CanBePaid),
                    $"{name} to be waiting for a manager, with a vendor we can pay (is accounts-payable running?)");
                if ((await Answer(request, name)).Status == "accepted" || !await IsWaiting(itemId)) return;
                await Task.Delay(TimeSpan.FromSeconds(1), cancellation);
            }
            throw new TimeoutException($"{name} still can't be approved.");
        }

        public async Task TurnsDown(int number, Guid itemId, string name, string reason)
        {
            await Asks(number, "review-item", new { itemId, approve = false, reason, name },
                once: () => IsWaiting(itemId), $"{name} to be waiting for a manager");
            await Answer(number, name);
        }

        /// <param name="once">What has to be true first. If they've asked before, it was.</param>
        private async Task Asks(int number, string kind, object ask, Func<Task<bool>>? once = null, string waitingFor = "")
        {
            var askedBefore = (await http.GetAsync($"/api/intents/{Id(number)}", cancellation)).IsSuccessStatusCode;
            if (once is not null && !askedBefore) await Until(once, waitingFor);

            using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/intents/{kind}") { Content = JsonContent.Create(ask) };
            request.Headers.Add("Idempotency-Key", Id(number).ToString());
            var response = await http.SendAsync(request, cancellation);
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException($"{kind} {number}: {await response.Content.ReadAsStringAsync(cancellation)}");
        }

        private async Task<Intent> Answer(int number, string about)
        {
            Intent? intent = null;
            await Until(async () => (intent = await Get<Intent>($"/api/intents/{Id(number)}")).Status != "pending", $"an answer about {about}");
            return intent!;
        }

        private async Task Until(Func<Task<bool>> isTrue, string what)
        {
            var giveUp = DateTimeOffset.UtcNow + Patience;
            while (!await isTrue())
            {
                if (DateTimeOffset.UtcNow > giveUp) throw new TimeoutException($"Still waiting for {what}.");
                await Task.Delay(200, cancellation);
            }
        }

        private async Task<bool> IsWaiting(Guid itemId) => (await Get<Item[]>("/api/catalog/proposed")).Any(i => i.Id == itemId);
        private async Task<Vendor[]> Vendors() => (await Get<VendorList>("/api/vendors")).Vendors;
        private async Task<T> Get<T>(string path) => (await http.GetFromJsonAsync<T>(path, cancellation))!;

        private static Guid Id(int number) => Guid.Parse($"de300000-0000-4000-8000-{number:D12}");
        private static FormUrlEncodedContent Form(params (string Name, string Value)[] fields) =>
            new(fields.Select(f => KeyValuePair.Create(f.Name, f.Value)));

        public void Dispose() => http.Dispose();
    }

    // Only what we look at.
    private record Intent(string Status, string? Reason, Guid? Made, Guid? Existing);
    private record Vendor(Guid Id, bool CanBePaid);
    private record VendorList(Vendor[] Vendors);
    private record Item(Guid Id);
    private record Person(Guid Id, string Name, int Version);
    private record User(Claim[] Claims);
    private record Claim(string Type, string Value);
}
