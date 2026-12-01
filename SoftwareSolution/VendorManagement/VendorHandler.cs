using Marten;
using VendorMessages;

namespace VendorManagement;

public static class VendorHandler
{
    public static VendorAdded Handle(AddVendor addVendor, IDocumentSession session)
    {
        session.Events.Append(addVendor.Id, new VendorCreated(addVendor.Id, addVendor.Name),
            new VendorCreatorAssigned(addVendor.AddedBySub),
            new VendorUrlAdded(addVendor.Url),
            new VendorPointOfContactAdded(addVendor.Poc));
        return new VendorAdded(addVendor.Id, addVendor.Name, addVendor.AddedBySub, addVendor.Url, addVendor.Poc);
        
    }
}