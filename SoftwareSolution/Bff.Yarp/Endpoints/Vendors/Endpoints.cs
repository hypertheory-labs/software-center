
using Microsoft.AspNetCore.Http.HttpResults;
using VendorMessages;
using Wolverine.Http;

namespace Bff.Yarp.Endpoints.Vendors;

public record VendorCreateModel
{
    public required string Name { get; init; }
    

    public required string Url { get; init; }

    public required PointOfContact Poc { get; init; }
}


public static class Endpoints
{
    [WolverinePost("/api/vendors")]
    public static ( IResult, AddVendor) AddVendor(VendorCreateModel request)
    {
        var command = new AddVendor(Guid.NewGuid(), request.Name, "TODO", request.Url, request.Poc);
        return ( TypedResults.Ok(command.Id.ToString()), command);
    }
}