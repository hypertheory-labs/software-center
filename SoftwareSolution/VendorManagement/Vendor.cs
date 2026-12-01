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
    
    
    public required PointOfContact Poc { get; set; } 
    
    /// <summary>
    /// This is the normalized name, which is the fqdn of the vendor, lowercased and with spaces replaced by dashes. This is used for routing and for ensuring uniqueness of vendor names.
    /// </summary>
    public required string NormalizedName { get; set; }
    
}


