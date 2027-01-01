using ApexPost.Api.Contracts;
using ApexPost.Api.Idempotency;
using ApexPost.Application.Intakes;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ApexPost.Api.Controllers;

/// <summary>
/// Week 10: counter intakes from the Branch app (UC2). The app saves each intake offline first and sends it from its
/// outbox with Idempotency-Key and X-Device-Id headers; the photo stays on the device.
/// </summary>
[ApiController]
[ApiVersionNeutral]
[Route("api/intakes")]
[Tags("Intakes")]
[Authorize]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized, "application/problem+json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError, "application/problem+json")]
public sealed class IntakesController(CounterIntakeService intakes) : ControllerBase
{
    /// <summary>Stores a counter intake for an existing shipment.</summary>
    /// <param name="request">The intake.</param>
    /// <param name="cancellationToken">Request abort token.</param>
    /// <response code="201">Stored; the Location header points to the new intake.</response>
    /// <response code="400">Validation failure.</response>
    /// <response code="404">Unknown tracking number.</response>
    /// <response code="409">A request with the same Idempotency-Key is still running.</response>
    [HttpPost(Name = "CreateIntake")]
    [Consumes("application/json")]
    [EndpointSummary("Store a counter intake")]
    [ProducesResponseType<IntakeResponse>(StatusCodes.Status201Created, "application/json")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    public async Task<ActionResult<IntakeResponse>> Create(CreateIntakeRequest request, CancellationToken cancellationToken)
    {
        var created = await intakes.CreateAsync(new CreateCounterIntakeCommand(
            request.TrackingNumber!,
            request.Condition!.Value,
            request.Notes,
            request.Latitude,
            request.Longitude,
            request.Accuracy,
            request.CapturedAt!.Value,
            Request.Headers[IdempotencyMiddleware.DeviceHeader].ToString(),
            Request.Headers[IdempotencyMiddleware.KeyHeader].ToString()), cancellationToken);

        return CreatedAtAction(nameof(Get), new { id = created.Id }, created.ToResponse());
    }

    /// <summary>Gets one counter intake.</summary>
    /// <param name="id">Intake id.</param>
    /// <param name="cancellationToken">Request abort token.</param>
    /// <response code="200">The intake.</response>
    /// <response code="404">Unknown id.</response>
    [HttpGet("{id:guid}", Name = "GetIntake")]
    [EndpointSummary("Get a counter intake")]
    [ProducesResponseType<IntakeResponse>(StatusCodes.Status200OK, "application/json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<IntakeResponse>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok((await intakes.GetAsync(id, cancellationToken)).ToResponse());
}
