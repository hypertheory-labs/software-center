using Bobcat;
using Bobcat.Runtime;
using Bobcat.Xunit;
using VendorMessages;
using Wolverine.Bobcat;
using Wolverine.Runtime;

namespace VendorManagement.Tests;


[BobcatFeature("Vendor Management")]

public class AddingVendors(VendorManagementHost app) : WolverineScenario(app.Host)
{
    private CreateVendor _command = null!;
    
    [BobcatSpec]
    public async Task AddingAVendor()
    {

        var id = Guid.CreateVersion7();
        await GivenNoEventsFor<Vendor>(id);
        _command = new CreateVendor(id, "Test Vendor", "jeff@hypertheory.com", "https://hypertheory.com", new PointOfContact("Jeffry Gonzalez", "jeff@hypertheory.com", "123-456-7890"));

        await WhenReceived(_command);

        ThenEvents(typeof(VendorCreated), typeof(VendorCreatorAssigned), typeof(VendorUrlAdded), typeof(VendorPointOfContactAdded));

        await ThenProjectionIsCreated();
        
    }


    

    [Then("The projection is created")]
    public async Task ThenProjectionIsCreated()
    {
        // var actual = await ThenAggregate<Vendor>(_command.Id);
        //
        // Assert.NotNull(actual);
        //
        // Assert.Equal("Test Vendor", actual.Name);
        // Assert.Equal("https://hypertheory.com", actual.Url);
        // Assert.Equal("Jeffry Gonzalez", actual.Poc.Name);
        // Assert.Equal("jeff@hypertheory.com", actual.Poc.Email);
        // Assert.Equal("123-456-7890", actual.Poc.Phone);
       
    }
 

   
}