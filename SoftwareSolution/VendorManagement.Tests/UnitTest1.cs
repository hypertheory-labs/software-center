// [using Wolverinefx.Bobcat]

using Bobcat;
using Shouldly;
using VendorMessages;
using Wolverine;
using Wolverine.Bobcat;

namespace VendorManagement.Tests;

[BobcatFeature("Vendor Management")]

public class HandlerTests
{
    [Fact]
    public void Test1()
    {
        // Given I want to create a test vendor
        var command = new AddVendor(Guid.NewGuid(), "Test Vendor");
        
        // When I send the command to the VendorHandler
        var result = VendorHandler.Handle(command).ToList();

        // Then I should receive a VendorCreated event with the same Id and Name
        var eventCreated =result.ShouldHaveMessageOfType<VendorCreated>();
        eventCreated.ShouldNotBeNull();
        eventCreated.Id.ShouldBe(command.Id);
        eventCreated.Name.ShouldBe(command.Name);
    }
}