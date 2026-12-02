using Marten;
using VendorMessages;
using Wolverine;

namespace VendorManagement;

public static class VendorHandler
{
    public static async Task<OutgoingMessages> Handle(CreateVendor createVendor, IDocumentSession session)
    {
        var url = NormalizeUrl(createVendor.Url);
        var exists = await session.Query<Vendor>().AnyAsync(x => x.NormalizedName == url);
        var messages = new OutgoingMessages();
        
        if (exists)
        {
            messages.Add(new VendorCreateRejected(createVendor.RequestId, $"Vendor with url {url} already exists"));
        }
        else
        {
            var vendor = new Vendor()
            {
                Id =Guid.NewGuid(),
                Name = createVendor.Name,
                Url = createVendor.Url,
                CreatedBy = createVendor.AddedBySub,
                Poc = createVendor.Poc,
                NormalizedName = url
                
            };
             session.Store(vendor);
             await session.SaveChangesAsync();
            messages.Add(new VendorCreateAccepted(vendor.Id, createVendor.RequestId));
            messages.Add(vendor);
        }
        return messages;
    }
    
    private static string NormalizeUrl(string url)
    {
        var uri = new Uri(url);
        return uri.Host.ToLowerInvariant();
    }
}