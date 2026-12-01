using VendorMessages;

namespace VendorManagement;

public record VendorCreated(Guid Id, string Name);

public record VendorCreatorAssigned(string Sub);
public record VendorUrlAdded(string Url);
public record VendorPointOfContactAdded(PointOfContact Poc);