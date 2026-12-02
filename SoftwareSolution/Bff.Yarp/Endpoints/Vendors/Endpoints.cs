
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
    public static ( IResult, CreateVendor) AddVendor(VendorCreateModel request)
    {
        var command = new CreateVendor(Guid.NewGuid(), request.Name, request.Url, request.Poc, AddedBy: Guid.Empty) /* TODO: who */;
        return ( TypedResults.Ok(command.RequestId), command);
    }
}