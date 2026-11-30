using VendorMessages;

namespace VendorManagement;

public static class VendorHandler
{
    public static IEnumerable<object> Handle(AddVendor addVendor)
    {
        Console.WriteLine($"Vendor added: {addVendor.Id} - {addVendor.Name}");
        yield return new VendorCreated(addVendor.Id, addVendor.Name);
    }
}

public record VendorCreated(Guid Id, string Name);