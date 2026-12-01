using Marten.Events.Aggregation;
using VendorMessages;

namespace VendorManagement;

public record Vendor
{
    public Guid Id { get;  set; }
    public string Name { get;  set; } = string.Empty;
    public int Version { get;  set; }
    public string Url { get; set; } = string.Empty;
    public string CreatedBy { get; set; } = string.Empty;
    
    public PointOfContact Poc { get; set; } = new PointOfContact("","", "");

    public static Vendor Create(VendorCreated vendor)
    {
        return new Vendor
        {
            Id = vendor.Id,
            Name = vendor.Name,
          
        };
    }
    
    public static Vendor Apply(VendorCreatorAssigned vendorCreatorAssigned, Vendor vendor)
    {
        return vendor with { CreatedBy = vendorCreatorAssigned.Sub };
    }
    public static Vendor Apply(VendorUrlAdded vendorUrlAdded, Vendor vendor)
    {
        return vendor with { Url = vendorUrlAdded.Url };
    }

    public static Vendor Apply(VendorPointOfContactAdded vendorPointOfContactAdded, Vendor vendor)
    {
        return vendor with { Poc = vendorPointOfContactAdded.Poc };
    }
}


