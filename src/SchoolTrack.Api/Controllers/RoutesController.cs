using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SchoolTrack.Api.Extensions;
using SchoolTrack.Application.Features.Routes;
using SchoolTrack.Domain.Interfaces;
using SchoolTrack.Shared.Constants;
using SchoolTrack.Shared.DTOs.Routes;
using SchoolTrack.Shared.Models;

namespace SchoolTrack.Api.Controllers;

[ApiController]
[Route(ApiRoutes.Routes.Base)]
[Authorize(Policy = AuthorizationExtensions.RequireTransportStaff)]
public sealed class RoutesController : ControllerBase
{
    private readonly CreateRouteCommandHandler _createRouteHandler;
    private readonly AddRouteStopCommandHandler _addRouteStopHandler;
    private readonly CreateRouteAssignmentCommandHandler _createAssignmentHandler;
    private readonly GetRoutesQueryHandler _getRoutesHandler;
    private readonly GetRouteByIdQueryHandler _getRouteByIdHandler;
    private readonly GenerateMultiBusOptimizationCommandHandler _optimizeFleetHandler;
    private readonly ApproveRouteOptimizationCommandHandler _approveOptimizationHandler;
    private readonly GetLatestRouteOptimizationQueryHandler _latestOptimizationHandler;
    private readonly ICurrentUser _currentUser;

    public RoutesController(
        CreateRouteCommandHandler createRouteHandler,
        AddRouteStopCommandHandler addRouteStopHandler,
        CreateRouteAssignmentCommandHandler createAssignmentHandler,
        GetRoutesQueryHandler getRoutesHandler,
        GetRouteByIdQueryHandler getRouteByIdHandler,
        GenerateMultiBusOptimizationCommandHandler optimizeFleetHandler,
        ApproveRouteOptimizationCommandHandler approveOptimizationHandler,
        GetLatestRouteOptimizationQueryHandler latestOptimizationHandler,
        ICurrentUser currentUser)
    {
        _createRouteHandler = createRouteHandler;
        _addRouteStopHandler = addRouteStopHandler;
        _createAssignmentHandler = createAssignmentHandler;
        _getRoutesHandler = getRoutesHandler;
        _getRouteByIdHandler = getRouteByIdHandler;
        _optimizeFleetHandler = optimizeFleetHandler;
        _approveOptimizationHandler = approveOptimizationHandler;
        _latestOptimizationHandler = latestOptimizationHandler;
        _currentUser = currentUser;
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationExtensions.RequireSchoolAdmin)]
    [ProducesResponseType(typeof(ApiResponse<RouteDto>), StatusCodes.Status201Created)]
    public async Task<ActionResult<ApiResponse<RouteDto>>> CreateRoute(
        [FromBody] CreateRouteRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreateRouteCommand(request.Name, request.Code, request.DirectionType);
        var result = await _createRouteHandler.HandleAsync(command, cancellationToken);

        return CreatedAtAction(
            nameof(GetRouteById),
            new { id = result.Id },
            ApiResponse<RouteDto>.Ok(result, "Route created successfully.", HttpContext.TraceIdentifier));
    }

    [HttpPost(ApiRoutes.Routes.Stops)]
    [Authorize(Policy = AuthorizationExtensions.RequireSchoolAdmin)]
    [ProducesResponseType(typeof(ApiResponse<RouteStopDto>), StatusCodes.Status201Created)]
    public async Task<ActionResult<ApiResponse<RouteStopDto>>> AddRouteStop(
        [FromRoute] Guid id,
        [FromBody] AddRouteStopRequest request,
        CancellationToken cancellationToken)
    {
        var command = new AddRouteStopCommand(
            id,
            request.StopName,
            request.SequenceOrder,
            request.Latitude,
            request.Longitude,
            request.ScheduledOffsetMinutes,
            request.GeofenceRadiusMeters);

        var result = await _addRouteStopHandler.HandleAsync(command, cancellationToken);
        return Ok(ApiResponse<RouteStopDto>.Ok(result, "Route stop added.", HttpContext.TraceIdentifier));
    }

    [HttpPost(ApiRoutes.Routes.Assignments)]
    [Authorize(Policy = AuthorizationExtensions.RequireSchoolAdmin)]
    [ProducesResponseType(typeof(ApiResponse<RouteAssignmentDto>), StatusCodes.Status201Created)]
    public async Task<ActionResult<ApiResponse<RouteAssignmentDto>>> CreateAssignment(
        [FromBody] CreateRouteAssignmentRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreateRouteAssignmentCommand(
            request.RouteId,
            request.BusId,
            request.DriverId,
            request.Shift,
            request.EffectiveFrom,
            request.EffectiveTo);

        var result = await _createAssignmentHandler.HandleAsync(command, cancellationToken);
        return Ok(ApiResponse<RouteAssignmentDto>.Ok(result, "Route assignment scheduled.", HttpContext.TraceIdentifier));
    }

    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<RouteDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<RouteDto>>>> GetRoutes(CancellationToken cancellationToken)
    {
        var result = await _getRoutesHandler.HandleAsync(new GetRoutesQuery(), cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<RouteDto>>.Ok(result, "Routes retrieved.", HttpContext.TraceIdentifier));
    }

    [HttpGet(ApiRoutes.Routes.Id)]
    [ProducesResponseType(typeof(ApiResponse<RouteDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<RouteDto>>> GetRouteById(
        [FromRoute] Guid id,
        CancellationToken cancellationToken)
    {
        var result = await _getRouteByIdHandler.HandleAsync(new GetRouteByIdQuery(id), cancellationToken);
        return Ok(ApiResponse<RouteDto>.Ok(result, "Route details retrieved.", HttpContext.TraceIdentifier));
    }

    [HttpPost(ApiRoutes.Routes.OptimizeFleet)]
    [Authorize(Policy = AuthorizationExtensions.RequireSchoolAdmin)]
    [ProducesResponseType(typeof(ApiResponse<OptimizedFleetProposalDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<OptimizedFleetProposalDto>>> OptimizeFleetRoutes(
        [FromBody] OptimizeFleetRoutesRequest? request,
        CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue || !_currentUser.SchoolId.HasValue)
            return Unauthorized(ApiResponse<OptimizedFleetProposalDto>.Fail("Admin context required.", HttpContext.TraceIdentifier));

        var req = request ?? new OptimizeFleetRoutesRequest();
        var result = await _optimizeFleetHandler.HandleAsync(
            new GenerateMultiBusOptimizationCommand(
                _currentUser.SchoolId.Value,
                _currentUser.UserId.Value,
                req.Shift,
                req.AllowCrossBusTransfer,
                req.EnforceStrictCapacity,
                req.ObjectiveMode,
                req.MaxRouteDurationMinutes,
                req.UseLiveParentPickupLocations),
            cancellationToken);

        return Ok(ApiResponse<OptimizedFleetProposalDto>.Ok(result, "Multi-bus route optimization preview generated.", HttpContext.TraceIdentifier));
    }

    [HttpPost(ApiRoutes.Routes.ApproveOptimization)]
    [Authorize(Policy = AuthorizationExtensions.RequireSchoolAdmin)]
    [ProducesResponseType(typeof(ApiResponse<OptimizedFleetProposalDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<OptimizedFleetProposalDto>>> ApproveFleetOptimization(
        [FromRoute] Guid proposalId,
        CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue || !_currentUser.SchoolId.HasValue)
            return Unauthorized(ApiResponse<OptimizedFleetProposalDto>.Fail("Admin context required.", HttpContext.TraceIdentifier));

        var result = await _approveOptimizationHandler.HandleAsync(
            new ApproveRouteOptimizationCommand(_currentUser.SchoolId.Value, proposalId, _currentUser.UserId.Value),
            cancellationToken);

        return Ok(ApiResponse<OptimizedFleetProposalDto>.Ok(result, "Optimized fleet routes approved and locked.", HttpContext.TraceIdentifier));
    }

    [HttpGet(ApiRoutes.Routes.LatestOptimization)]
    [ProducesResponseType(typeof(ApiResponse<OptimizedFleetProposalDto?>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<OptimizedFleetProposalDto?>>> GetLatestFleetOptimization(CancellationToken cancellationToken)
    {
        if (!_currentUser.SchoolId.HasValue)
            return Unauthorized(ApiResponse<OptimizedFleetProposalDto?>.Fail("School tenant context required.", HttpContext.TraceIdentifier));

        var result = await _latestOptimizationHandler.HandleAsync(
            new GetLatestRouteOptimizationQuery(_currentUser.SchoolId.Value),
            cancellationToken);

        return Ok(ApiResponse<OptimizedFleetProposalDto?>.Ok(result, "Latest route optimization proposal retrieved.", HttpContext.TraceIdentifier));
    }
}

