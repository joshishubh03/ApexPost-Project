using ApexPost.Api.Contracts;
using ApexPost.Application.Courier;
using ApexPost.Api.Security;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApexPost.Api.Controllers.V2;

/// <summary>
/// Shipments API v2 - nested recipient, latestScan summary, status as a string enum. Same service as v1; only the
/// DTOs and mapping differ. Thin controller: bind, call <see cref="CourierShipmentService"/>, map, return.
/// </summary>
[ApiController]
[ApiVersion("2.0")]
[Route("api/v{version:apiVersion}/shipments")]
[Tags("Shipments")]
[Authorize] // any authenticated user may read; writes are narrowed per action below
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
public sealed class ShipmentsController(CourierShipmentService shipments) : ControllerBase
{
    /// <summary>Lists shipments (v2), newest first, with paging and optional status/city filters.</summary>
    /// <param name="query">page (default 1), pageSize (default 20, max 50), status, city.</param>
    /// <param name="cancellationToken">Request abort token.</param>
    /// <response code="200">One page of shipments.</response>
    /// <response code="400">Invalid paging or filter values.</response>
    [HttpGet(Name = "ListShipments")]
    [EndpointSummary("List shipments")]
    [ProducesResponseType<ShipmentPageResponseV2>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<ShipmentPageResponseV2>> List([FromQuery] ShipmentListQuery query, CancellationToken cancellationToken) =>
        Ok((await shipments.ListAsync(query.ToQuery(), cancellationToken)).ToResponseV2());

    /// <summary>Gets one shipment by tracking number.</summary>
    /// <param name="trackingNumber">APX-######## tracking number.</param>
    /// <param name="cancellationToken">Request abort token.</param>
    /// <response code="200">The shipment.</response>
    /// <response code="404">Unknown tracking number.</response>
    [HttpGet("{trackingNumber:trackingNumber}", Name = "GetShipment")]
    [EndpointSummary("Get a shipment")]
    [ProducesResponseType<ShipmentResponseV2>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<ShipmentResponseV2>> Get(string trackingNumber, CancellationToken cancellationToken) =>
        Ok((await shipments.GetAsync(trackingNumber, cancellationToken)).ToResponseV2());

    /// <summary>Creates a shipment in status Created.</summary>
    /// <param name="request">The new shipment.</param>
    /// <param name="cancellationToken">Request abort token.</param>
    /// <response code="401">Missing, invalid or expired token.</response>
    /// <response code="403">Admin role required.</response>
    /// <response code="201">Created; the Location header points to the new shipment.</response>
    /// <response code="400">Validation failure.</response>
    /// <response code="409">The tracking number already exists.</response>
    /// <response code="415">The body is not application/json.</response>
    [Authorize(Roles = ApexPostClaims.AdminRole)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [HttpPost(Name = "CreateShipment")]
    [Consumes("application/json")]
    [EndpointSummary("Create a shipment")]
    [ProducesResponseType<ShipmentResponseV2>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    public async Task<ActionResult<ShipmentResponseV2>> Create(CreateShipmentRequest request, CancellationToken cancellationToken)
    {
        var created = (await shipments.CreateAsync(request.ToCommand(), cancellationToken)).ToResponseV2();
        return CreatedAtAction(nameof(Get), new { version = "2", trackingNumber = created.TrackingNumber }, created);
    }

    /// <summary>Replaces the editable details (weight and recipient).</summary>
    /// <param name="trackingNumber">APX-######## tracking number.</param>
    /// <param name="request">The new details.</param>
    /// <param name="ifMatch">Optional version from a previous response; a different current version gives 409.</param>
    /// <param name="cancellationToken">Request abort token.</param>
    /// <response code="401">Missing, invalid or expired token.</response>
    /// <response code="403">Admin role required.</response>
    /// <response code="200">The updated shipment.</response>
    /// <response code="400">Validation failure.</response>
    /// <response code="404">Unknown tracking number.</response>
    /// <response code="409">Delivered/Failed shipments cannot be edited, or a concurrent change won.</response>
    /// <response code="415">The body is not application/json.</response>
    [Authorize(Roles = ApexPostClaims.AdminRole)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [HttpPut("{trackingNumber:trackingNumber}", Name = "ReplaceShipment")]
    [Consumes("application/json")]
    [EndpointSummary("Replace shipment details")]
    [ProducesResponseType<ShipmentResponseV2>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    public async Task<ActionResult<ShipmentResponseV2>> Replace(
        string trackingNumber,
        UpdateShipmentRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken)
    {
        if (await VersionConflictAsync(trackingNumber, ifMatch, cancellationToken) is { } conflict)
        {
            return conflict;
        }

        return Ok((await shipments.ReplaceAsync(trackingNumber, request.ToCommand(), cancellationToken)).ToResponseV2());
    }

    /// <summary>Changes the status only; must follow Created → PickedUp → InTransit → OutForDelivery → Delivered/Failed.</summary>
    /// <param name="trackingNumber">APX-######## tracking number.</param>
    /// <param name="request">The new status.</param>
    /// <param name="ifMatch">Optional version from a previous response; a different current version gives 409.</param>
    /// <param name="cancellationToken">Request abort token.</param>
    /// <response code="401">Missing, invalid or expired token.</response>
    /// <response code="403">Courier role required.</response>
    /// <response code="200">The updated shipment.</response>
    /// <response code="400">Missing or unknown status.</response>
    /// <response code="404">Unknown tracking number.</response>
    /// <response code="409">The transition is not allowed.</response>
    /// <response code="415">The body is not application/json.</response>
    [Authorize(Roles = ApexPostClaims.CourierRole)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [HttpPatch("{trackingNumber:trackingNumber}/status", Name = "UpdateShipmentStatus")]
    [Consumes("application/json")]
    [EndpointSummary("Change shipment status")]
    [ProducesResponseType<ShipmentResponseV2>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status415UnsupportedMediaType, "application/problem+json")]
    public async Task<ActionResult<ShipmentResponseV2>> UpdateStatus(
        string trackingNumber,
        UpdateStatusRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken)
    {
        // Week 10 (OF6): a change made offline carries the version the device last saw. If the server row changed
        // since then, answer 409 with the current shipment so the app can show both versions.
        if (await VersionConflictAsync(trackingNumber, ifMatch, cancellationToken) is { } conflict)
        {
            return conflict;
        }

        return Ok((await shipments.ChangeStatusAsync(trackingNumber, request.Status!.Value, cancellationToken)).ToResponseV2());
    }

    /// <summary>Null when If-Match is absent or matches; otherwise a 409 Problem Details with the current shipment.</summary>
    private async Task<ObjectResult?> VersionConflictAsync(string trackingNumber, string? ifMatch, CancellationToken cancellationToken)
    {
        var expected = ifMatch?.Trim().Trim('"');
        if (string.IsNullOrEmpty(expected) || expected == "*")
        {
            return null;
        }

        var current = await shipments.GetAsync(trackingNumber, cancellationToken);
        if (string.Equals(current.Version, expected, StringComparison.Ordinal))
        {
            return null;
        }

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = "The shipment was changed by someone else.",
            Detail = $"Shipment {current.TrackingNumber} is now {current.Status}. Keep the server's version or send your change again.",
            Type = "https://tools.ietf.org/html/rfc9110#section-15.5.10",
            Instance = HttpContext.Request.Path
        };
        problem.Extensions["current"] = current.ToResponseV2();
        return new ObjectResult(problem) { StatusCode = StatusCodes.Status409Conflict, ContentTypes = { "application/problem+json" } };
    }

    /// <summary>Deletes a shipment; only allowed while its status is Created.</summary>
    /// <param name="trackingNumber">APX-######## tracking number.</param>
    /// <param name="cancellationToken">Request abort token.</param>
    /// <response code="401">Missing, invalid or expired token.</response>
    /// <response code="403">Admin role required.</response>
    /// <response code="204">Deleted.</response>
    /// <response code="404">Unknown tracking number.</response>
    /// <response code="409">The shipment is no longer in status Created.</response>
    [Authorize(Roles = ApexPostClaims.AdminRole)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden, "application/problem+json")]
    [HttpDelete("{trackingNumber:trackingNumber}", Name = "DeleteShipment")]
    [EndpointSummary("Delete a shipment")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<IActionResult> Delete(string trackingNumber, CancellationToken cancellationToken)
    {
        await shipments.DeleteAsync(trackingNumber, cancellationToken);
        return NoContent();
    }
}
