namespace VendorMessages;

/// <summary>Asks VendorManagement to add a vendor.</summary>
/// <param name="RequestId">
/// Made by whoever asks, and the same every time they ask for this. If the answer is yes, it
/// becomes the vendor's id, so asking twice can't add two.
/// </param>
/// <param name="AddedBy">The person who asked, by our id for them, which is worked out from their sub (UserId).</param>
public record CreateVendor(Guid RequestId, string Name, string Url, PointOfContact Poc, Guid AddedBy);

public record PointOfContact(string Name, string Email, string Phone);

// The answer to a CreateVendor: exactly one of these, and the same one however often it's asked.
public record VendorCreateAccepted(Guid RequestId, Guid VendorId);

/// <param name="ExistingVendorId">The vendor that already has the domain, when that's the reason.</param>
/// <remarks>
/// WHY a reason to branch on, and not a sentence: whoever asked knows who they're talking
/// to, so they write the words.
/// </remarks>
public record VendorCreateRejected(Guid RequestId, VendorRejection Reason, Guid? ExistingVendorId = null);

public enum VendorRejection
{
    UrlNotUsable,
    DomainAlreadyTaken,
}

public union VendorCreationResults(VendorCreateAccepted, VendorCreateRejected);

/// <summary>
/// What VendorManagement tells everyone about a vendor, whoever asked for it. Not what it
/// stores: that's its own business, and can change without breaking anyone.
/// </summary>
/// <param name="Domain">The URL's host, normalized. No two vendors share one.</param>
/// <param name="CanBePaid">
/// Accounts Payable has an account for it. This goes from no to yes and never back, so an old copy can
/// only be wrong by saying no.
/// </param>
public record VendorSummary(Guid Id, int Version, string Name, string Url, string Domain, bool CanBePaid = false);
