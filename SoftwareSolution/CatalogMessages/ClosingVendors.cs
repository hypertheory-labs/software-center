namespace CatalogMessages;

// Between VendorManagement and Catalog, while a vendor is being removed. People never see these.

/// <summary>If this vendor has no active items, take no new ones.</summary>
/// <param name="RemovalId">Which removal this is for. The same every time it's asked.</param>
public record CloseVendor(Guid RemovalId, Guid VendorId);

/// <summary>That removal isn't happening, so take items again.</summary>
/// <remarks>It can arrive before the CloseVendor it undoes. Then that one, when it comes, does nothing.</remarks>
public record ReopenVendor(Guid RemovalId, Guid VendorId);

// The answer to a CloseVendor. (There's none to a ReopenVendor: nobody is waiting for one.)

/// <summary>There were no active items, and there won't be any.</summary>
public record VendorIsClosed(Guid RemovalId, Guid VendorId);

/// <param name="Count">Approved, or waiting for a manager.</param>
public record VendorHasItems(Guid RemovalId, Guid VendorId, int Count);
