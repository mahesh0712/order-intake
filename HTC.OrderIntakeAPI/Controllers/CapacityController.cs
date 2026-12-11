using HTC.OrderIntakeAPI.Operations;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace HTC.OrderIntakeAPI.Controllers;

[ApiController]
[Route("stores")]
public sealed class CapacityController(ISender sender) : ControllerBase
{
    [HttpGet("{storeId}/capacity/{date}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCapacity(
        string storeId,
        DateOnly date,
        CancellationToken cancellationToken)
    {
        var capacity = await sender.Send(
            new GetStoreCapacityQuery(storeId, date),
            cancellationToken);
        return capacity is null ? NotFound() : Ok(capacity);
    }
}
