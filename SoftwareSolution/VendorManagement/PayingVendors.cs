using System.Net;
using JasperFx;
using JasperFx.Core;
using VendorMessages;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Marten;
using Wolverine.Runtime.Handlers;

namespace VendorManagement;

/// <summary>Asks Accounts Payable for an account. Saved with the vendor, and done afterwards.</summary>
public record OpenPayablesAccount(Guid VendorId, string Name);

/// <summary>Accounts Payable said yes.</summary>
public record PayablesAccountIsOpen(Guid VendorId, string AccountNumber);

/// <summary>Accounts Payable read it and said no. Asking again won't help.</summary>
public class PayablesRefused(HttpStatusCode status) : Exception($"Accounts Payable said no: {(int)status}");

/// <summary>Another team's API. It can be down, or slow, and it can't join our transaction.</summary>
/// <remarks>
/// WHY a factory, and not a typed HttpClient: Wolverine couldn't generate a handler that takes one
/// (6.67.0; see notes/critter-stack-questions.md).
/// </remarks>
public class AccountsPayable(IHttpClientFactory clients)
{
    private record Account(string AccountNumber);

    /// <remarks>
    /// WHY a PUT to our id for the vendor: if we get no reply, it may or may not have worked. This way we
    /// don't have to find out. We ask again, and there's still one account.
    /// </remarks>
    public async Task<string> Open(Guid vendorId, string name, CancellationToken cancellation)
    {
        using var http = clients.CreateClient(nameof(AccountsPayable));
        var response = await http.PutAsJsonAsync($"/vendor-accounts/{vendorId}", new { name }, cancellation);
        if ((int)response.StatusCode is >= 400 and < 500 and not 408 and not 429)
            throw new PayablesRefused(response.StatusCode);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<Account>(cancellation))!.AccountNumber;
    }
}

/// <summary>Makes the call, and nothing else: no transaction is open while we wait for somebody else.</summary>
public static class OpenPayablesAccountHandler
{
    // A no is for a person to look at (it's in the dead letters). Anything else, and we can't be sure, so we
    // ask again for as long as it takes. The vendor is there meanwhile; it just can't be paid.
    public static void Configure(HandlerChain chain)
    {
        chain.OnException<PayablesRefused>().MoveToErrorQueue();
        chain.OnException<Exception>().ScheduleRetryIndefinitely(1.Seconds(), 5.Seconds(), 30.Seconds(), 1.Minutes());
    }

    public static async Task<PayablesAccountIsOpen> Handle(
        OpenPayablesAccount command, AccountsPayable payables, CancellationToken cancellation) =>
        new(command.VendorId, await payables.Open(command.VendorId, command.Name, cancellation));
}

/// <summary>Writes down what they said, and tells everyone the vendor can be paid.</summary>
public static class PayablesAccountIsOpenHandler
{
    public static void Configure(HandlerChain chain) => chain.OnException<ConcurrencyException>().RetryTimes(5);

    public static (Events, OutgoingMessages) Handle(
        PayablesAccountIsOpen answer, [WriteAggregate(nameof(PayablesAccountIsOpen.VendorId))] Vendor vendor, TimeProvider time)
    {
        // Heard twice, or the vendor was removed while we waited.
        if (vendor.PayablesAccount is not null || vendor.RemovedBy is not null) return ([], []);

        // Everyone hears that it can be paid. The account number is our business.
        return (
            [new PayablesAccountOpened(vendor.Id, answer.AccountNumber, time.GetUtcNow())],
            [new VendorSummary(vendor.Id, vendor.Version + 1, vendor.Name, vendor.Url, vendor.Domain, CanBePaid: true)]);
    }
}
