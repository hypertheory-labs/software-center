namespace VendorMessages;


public record CreateVendor(Guid RequestId, string Name, string AddedBySub, string Url, PointOfContact Poc);

public record PointOfContact(string Name, string Email, string Phone);

public record VendorCreateAccepted(Guid Id, Guid RequestId);

public record VendorCreateRejected(Guid RequestId, string Reason);

public union VendorCreationResults(VendorCreateAccepted, VendorCreateRejected);