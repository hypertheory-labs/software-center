namespace VendorMessages;

public record AddVendor(Guid Id, string Name, string AddedBySub, string Url, PointOfContact Poc);

public record PointOfContact(string Name, string Email, string Phone);

public record VendorAdded(Guid Id, string Name, string AddedBySub, string Url, PointOfContact Poc);