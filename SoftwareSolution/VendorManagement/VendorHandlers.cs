using VendorMessages;

namespace VendorManagement;

public static class VendorHandler
{
    public static void Handle(AddVendor addVendor)
    {
        Console.WriteLine($"Vendor added: {addVendor.Id} - {addVendor.Name}");
    }
}