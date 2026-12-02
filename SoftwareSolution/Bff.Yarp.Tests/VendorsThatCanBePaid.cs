using Alba;
using Bff.Yarp.Vendors;
using Microsoft.Extensions.DependencyInjection;
using VendorMessages;
using Wolverine;

namespace Bff.Yarp.Tests;

public class VendorsThatCanBePaid(BffHost app)
{
    private readonly Guid _vendor = Guid.NewGuid();
    private VendorSummary Created => new(_vendor, 1, "Acme", $"https://{_vendor:N}.example.com", $"{_vendor:N}.example.com");
    private VendorSummary Payable => Created with { Version = 2, CanBePaid = true };

    private async Task<VendorListView> TheList() => (await app.Host.Scenario(s =>
    {
        s.Get.Url("/api/vendors");
        s.WithRequestHeader(HeaderSignIn.Header, "mary SoftwareCenter Manager");
    })).ReadAsJson<VendorListView>()!;

    private async Task Receive(params object[] messages)
    {
        foreach (var message in messages)
        {
            await using var scope = app.Host.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(message);
        }
    }

    [Fact]
    public async Task The_list_says_so_and_its_version_moves_on_once()
    {
        await Receive(Created);
        var before = await TheList();
        Assert.False(before.Vendors.Single(v => v.Id == _vendor).CanBePaid);

        await Receive(Payable, Payable);

        var after = await TheList();
        Assert.Equal(before.Version + 1, after.Version);
        Assert.True(after.Vendors.Single(v => v.Id == _vendor).CanBePaid);
    }

    [Fact]
    public async Task Older_news_arriving_later_doesnt_take_it_back()
    {
        await Receive(Payable, Created);

        Assert.True((await TheList()).Vendors.Single(v => v.Id == _vendor).CanBePaid);
    }
}
