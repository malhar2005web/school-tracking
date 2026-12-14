using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SchoolTrack.Api.Extensions;
using SchoolTrack.Application.Features.Boarding;
using SchoolTrack.Domain.Interfaces;
using SchoolTrack.Shared.Constants;
using SchoolTrack.Shared.DTOs.Boarding;
using SchoolTrack.Shared.DTOs.Routes;
using SchoolTrack.Shared.Models;

namespace SchoolTrack.Api.Controllers;

/// <summary>
/// Secure mobile barcode scanning, offline batch synchronization, and live driver bus roster endpoints.
/// </summary>
[ApiController]
[Route(ApiRoutes.Boarding.Base)]
[Authorize]
public sealed class BoardingController : ControllerBase
{
    private readonly ProcessBarcodeScanCommandHandler _scanHandler;
    private readonly SyncOfflineBarcodeScansCommandHandler _syncHandler;
    private readonly GetDriverBusRosterQueryHandler _rosterHandler;
    private readonly GetBoardingAuditLogsQueryHandler _auditHandler;
    private readonly CompleteShiftAndStartNextTripCommandHandler _reachedSchoolHandler;
    private readonly RecordDriverLiveGpsCommandHandler _driverGpsHandler;
    private readonly OptimizeDriverRemainingRouteCommandHandler _driverReoptimizeHandler;
    private readonly ICurrentUser _currentUser;

    public BoardingController(
        ProcessBarcodeScanCommandHandler scanHandler,
        SyncOfflineBarcodeScansCommandHandler syncHandler,
        GetDriverBusRosterQueryHandler rosterHandler,
        GetBoardingAuditLogsQueryHandler auditHandler,
        CompleteShiftAndStartNextTripCommandHandler reachedSchoolHandler,
        RecordDriverLiveGpsCommandHandler driverGpsHandler,
        OptimizeDriverRemainingRouteCommandHandler driverReoptimizeHandler,
        ICurrentUser currentUser)
    {
        _scanHandler = scanHandler;
        _syncHandler = syncHandler;
        _rosterHandler = rosterHandler;
        _auditHandler = auditHandler;
        _reachedSchoolHandler = reachedSchoolHandler;
        _driverGpsHandler = driverGpsHandler;
        _driverReoptimizeHandler = driverReoptimizeHandler;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Verifies a scanned 1D student ID barcode token, validates driver bus assignment,
    /// prevents duplicate boarding for the trip, records GPS &amp; server timestamp, and notifies parents.
    /// </summary>
    [HttpPost(ApiRoutes.Boarding.ScanBarcode)]
    [Authorize(Policy = AuthorizationExtensions.RequireDriver)]
    [EnableRateLimiting(RateLimitingExtensions.BarcodeScanPolicy)]
    [ProducesResponseType(typeof(ApiResponse<BarcodeScanResponseDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<BarcodeScanResponseDto>>> ScanBarcode(
        [FromBody] BarcodeScanRequest request,
        CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue || !_currentUser.SchoolId.HasValue)
        {
            return Unauthorized(ApiResponse<BarcodeScanResponseDto>.Fail("Driver authentication context missing.", HttpContext.TraceIdentifier));
        }

        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var command = new ProcessBarcodeScanCommand(
            DriverUserId: _currentUser.UserId.Value,
            SchoolId: _currentUser.SchoolId.Value,
            BarcodeToken: request.BarcodeToken,
            Latitude: request.Latitude,
            Longitude: request.Longitude,
            DeviceId: request.DeviceId,
            EventType: request.EventType,
            ClientCapturedAtUtc: request.ClientCapturedAtUtc,
            IpAddress: ip);

        var result = await _scanHandler.HandleAsync(command, cancellationToken);
        return Ok(ApiResponse<BarcodeScanResponseDto>.Ok(result, result.Message, HttpContext.TraceIdentifier));
    }

    /// <summary>
    /// Synchronizes queued offline barcode scans with full server-side verification and duplicate protection.
    /// </summary>
    [HttpPost(ApiRoutes.Boarding.SyncOffline)]
    [Authorize(Policy = AuthorizationExtensions.RequireDriver)]
    [EnableRateLimiting(RateLimitingExtensions.BarcodeScanPolicy)]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<BarcodeScanResponseDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<BarcodeScanResponseDto>>>> SyncOfflineScans(
        [FromBody] OfflineBarcodeSyncRequest request,
        CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue || !_currentUser.SchoolId.HasValue)
        {
            return Unauthorized(ApiResponse<IReadOnlyList<BarcodeScanResponseDto>>.Fail("Driver authentication context missing.", HttpContext.TraceIdentifier));
        }

        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var command = new SyncOfflineBarcodeScansCommand(
            _currentUser.UserId.Value,
            _currentUser.SchoolId.Value,
            request.Scans,
            ip);

        var results = await _syncHandler.HandleAsync(command, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<BarcodeScanResponseDto>>.Ok(results, "Offline scans processed.", HttpContext.TraceIdentifier));
    }

    /// <summary>
    /// Returns live attendance and student roster strictly for the authenticated driver's assigned bus.
    /// </summary>
    [HttpGet(ApiRoutes.Boarding.DriverRoster)]
    [Authorize(Policy = AuthorizationExtensions.RequireDriver)]
    [ProducesResponseType(typeof(ApiResponse<DriverBusRosterDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<DriverBusRosterDto>>> GetDriverRoster(CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue || !_currentUser.SchoolId.HasValue)
        {
            return Unauthorized(ApiResponse<DriverBusRosterDto>.Fail("Driver authentication context missing.", HttpContext.TraceIdentifier));
        }

        var roster = await _rosterHandler.HandleAsync(
            new GetDriverBusRosterQuery(_currentUser.UserId.Value, _currentUser.SchoolId.Value),
            cancellationToken);

        return Ok(ApiResponse<DriverBusRosterDto>.Ok(roster, "Driver bus roster retrieved.", HttpContext.TraceIdentifier));
    }

    /// <summary>
    /// Returns boarding audit trail records with GPS coordinates and device metadata for transport monitoring.
    /// </summary>
    [HttpGet(ApiRoutes.Boarding.AuditLogs)]
    [Authorize(Policy = AuthorizationExtensions.RequireTransportStaff)]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<BoardingAttendanceAuditDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<BoardingAttendanceAuditDto>>>> GetAuditLogs(
        [FromQuery] int take = 50,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUser.SchoolId.HasValue)
        {
            return Unauthorized(ApiResponse<IReadOnlyList<BoardingAttendanceAuditDto>>.Fail("School tenant context missing.", HttpContext.TraceIdentifier));
        }

        var logs = await _auditHandler.HandleAsync(
            new GetBoardingAuditLogsQuery(_currentUser.SchoolId.Value, take),
            cancellationToken);

        return Ok(ApiResponse<IReadOnlyList<BoardingAttendanceAuditDto>>.Ok(logs, "Boarding audit logs retrieved.", HttpContext.TraceIdentifier));
    }

    /// <summary>
    /// Marks the active trip (e.g. Morning pickup) complete when the bus reaches school and opens a fresh Evening/next-shift trip so boarding scans reset to 0/N.
    /// </summary>
    [HttpPost(ApiRoutes.Boarding.ReachedSchool)]
    [Authorize(Policy = AuthorizationExtensions.RequireDriver)]
    [ProducesResponseType(typeof(ApiResponse<ReachedSchoolResponseDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<ReachedSchoolResponseDto>>> ReachedSchool(
        [FromBody] ReachedSchoolRequest? request,
        CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue || !_currentUser.SchoolId.HasValue)
        {
            return Unauthorized(ApiResponse<ReachedSchoolResponseDto>.Fail("Driver authentication context missing.", HttpContext.TraceIdentifier));
        }

        var result = await _reachedSchoolHandler.HandleAsync(
            new CompleteShiftAndStartNextTripCommand(
                _currentUser.UserId.Value,
                _currentUser.SchoolId.Value,
                request?.CurrentShift,
                request?.Latitude,
                request?.Longitude),
            cancellationToken);

        return Ok(ApiResponse<ReachedSchoolResponseDto>.Ok(result, result.Message, HttpContext.TraceIdentifier));
    }

    /// <summary>
    /// Streams live phone GPS coordinates from the authenticated driver console to latest_bus_locations &amp; SignalR.
    /// </summary>
    [HttpPost(ApiRoutes.Boarding.DriverLocation)]
    [Authorize(Policy = AuthorizationExtensions.RequireDriver)]
    [ProducesResponseType(typeof(ApiResponse<DriverLiveGpsResponseDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<DriverLiveGpsResponseDto>>> UpdateDriverLocation(
        [FromBody] DriverLiveGpsRequest request,
        CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue || !_currentUser.SchoolId.HasValue)
            return Unauthorized(ApiResponse<DriverLiveGpsResponseDto>.Fail("Driver authentication context missing.", HttpContext.TraceIdentifier));

        var result = await _driverGpsHandler.HandleAsync(
            new RecordDriverLiveGpsCommand(
                _currentUser.UserId.Value,
                _currentUser.SchoolId.Value,
                request.Latitude,
                request.Longitude,
                request.SpeedKmh,
                request.Heading,
                request.AccuracyMeters),
            cancellationToken);

        return Ok(ApiResponse<DriverLiveGpsResponseDto>.Ok(result, "Live driver GPS recorded.", HttpContext.TraceIdentifier));
    }

    /// <summary>
    /// Re-orders ONLY the remaining unboarded stops of this driver's bus from the driver's live location back to School.
    /// </summary>
    [HttpPost(ApiRoutes.Boarding.OptimizeDriverRoute)]
    [Authorize(Policy = AuthorizationExtensions.RequireDriver)]
    [ProducesResponseType(typeof(ApiResponse<DriverRemainingRouteDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<DriverRemainingRouteDto>>> ReoptimizeRemainingRoute(
        [FromBody] DriverRemainingRouteOptimizeRequest? request,
        CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue || !_currentUser.SchoolId.HasValue)
            return Unauthorized(ApiResponse<DriverRemainingRouteDto>.Fail("Driver authentication context missing.", HttpContext.TraceIdentifier));

        var result = await _driverReoptimizeHandler.HandleAsync(
            new OptimizeDriverRemainingRouteCommand(
                _currentUser.UserId.Value,
                _currentUser.SchoolId.Value,
                request?.CurrentLatitude,
                request?.CurrentLongitude,
                request?.Shift),
            cancellationToken);

        return Ok(ApiResponse<DriverRemainingRouteDto>.Ok(result, "Remaining stops re-optimized via OR-Tools + OSRM.", HttpContext.TraceIdentifier));
    }
}
