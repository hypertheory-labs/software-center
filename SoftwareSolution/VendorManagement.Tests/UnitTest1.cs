// [using Wolverinefx.Bobcat]

using Bobcat;
using Wolverine.Bobcat;

namespace VendorManagement.Tests;

[BobcatFeature("Vendor Management")]

public class UnitTest1(VendorManagementHost host) : IClassFixture<VendorManagementHost>
{
    [Fact]
    public void Test1()
    {
        // GivenEvents
        Assert.True(true);
    }
}