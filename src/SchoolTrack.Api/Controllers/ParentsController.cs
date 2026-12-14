using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SchoolTrack.Api.Extensions;
using SchoolTrack.Application.Features.Parents;
using SchoolTrack.Application.Features.Students;
using SchoolTrack.Domain.Interfaces;
using SchoolTrack.Shared.Constants;
using SchoolTrack.Shared.DTOs.Boarding;
using SchoolTrack.Shared.DTOs.Parents;
using SchoolTrack.Shared.DTOs.Routes;
using SchoolTrack.Shared.Models;

namespace SchoolTrack.Api.Controllers;

[ApiController]
[Route(ApiRoutes.Parents.Base)]
[Authorize]
public sealed class ParentsController : ControllerBase
{
    private readonly CreateParentCommandHandler _createParentHandler;
    private readonly LinkStudentCommandHandler _linkStudentHandler;
    private readonly GetParentsQueryHandler _getParentsHandler;
    private readonly GetParentNotificationsQueryHandler _getNotificationsHandler;
    private readonly MarkParentNotificationReadCommandHandler _markReadHandler;
    private readonly GetParentChildrenIdCardsQueryHandler _getChildrenIdCardsHandler;
    private readonly GetParentStopOptionsQueryHandler _getStopOptionsHandler;
    private readonly ChangeStudentStopCommandHandler _changeStopHandler;
    private readonly GetParentPickupLocationQueryHandler _getPickupLocationHandler;
    private readonly UpdateParentPickupLocationCommandHandler _updatePickupLocationHandler;
    private readonly GetParentChildLiveTripQueryHandler _getChildLiveTripHandler;
    private readonly ICurrentUser _currentUser;

    public ParentsController(
        CreateParentCommandHandler createParentHandler,
        LinkStudentCommandHandler linkStudentHandler,
        GetParentsQueryHandler getParentsHandler,
        GetParentNotificationsQueryHandler getNotificationsHandler,
        MarkParentNotificationReadCommandHandler markReadHandler,
        GetParentChildrenIdCardsQueryHandler getChildrenIdCardsHandler,
        GetParentStopOptionsQueryHandler getStopOptionsHandler,
        ChangeStudentStopCommandHandler changeStopHandler,
        GetParentPickupLocationQueryHandler getPickupLocationHandler,
        UpdateParentPickupLocationCommandHandler updatePickupLocationHandler,
        GetParentChildLiveTripQueryHandler getChildLiveTripHandler,
        ICurrentUser currentUser)
    {
        _createParentHandler = createParentHandler;
        _linkStudentHandler = linkStudentHandler;
        _getParentsHandler = getParentsHandler;
        _getNotificationsHandler = getNotificationsHandler;
        _markReadHandler = markReadHandler;
        _getChildrenIdCardsHandler = getChildrenIdCardsHandler;
        _getStopOptionsHandler = getStopOptionsHandler;
        _changeStopHandler = changeStopHandler;
        _getPickupLocationHandler = getPickupLocationHandler;
        _updatePickupLocationHandler = updatePickupLocationHandler;
        _getChildLiveTripHandler = getChildLiveTripHandler;
        _currentUser = currentUser;
    }

    [HttpPost]
    [Authorize(Policy = AuthorizationExtensions.RequireSchoolAdmin)]
    [ProducesResponseType(typeof(ApiResponse<ParentDto>), StatusCodes.Status201Created)]
    public async Task<ActionResult<ApiResponse<ParentDto>>> CreateParent(
        [FromBody] CreateParentRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreateParentCommand(
            request.FullName,
            request.Email,
            request.Password,
            request.PrimaryPhone,
            request.AlternatePhone,
            request.EmergencyContactName,
            request.EmergencyContactPhone,
            request.Address);

        var result = await _createParentHandler.HandleAsync(command, cancellationToken);
        return CreatedAtAction(
            nameof(GetParents),
            new { id = result.Id },
            ApiResponse<ParentDto>.Ok(result, "Parent registered successfully.", HttpContext.TraceIdentifier));
    }

    [HttpPost(ApiRoutes.Parents.LinkStudent)]
    [Authorize(Policy = AuthorizationExtensions.RequireSchoolAdmin)]
    [ProducesResponseType(typeof(ApiResponse<string>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<string>>> LinkStudent(
        [FromRoute] Guid id,
        [FromBody] LinkStudentRequest request,
        CancellationToken cancellationToken)
    {
        var command = new LinkStudentCommand(
            id,
            request.StudentId,
            request.Relationship,
            request.IsPrimaryGuardian,
            request.CanAuthorizePickup);

        await _linkStudentHandler.HandleAsync(command, cancellationToken);
        return Ok(ApiResponse<string>.Ok("Student linked to parent successfully.", "Success", HttpContext.TraceIdentifier));
    }

    [HttpGet]
    [Authorize(Policy = AuthorizationExtensions.RequireSchoolAdmin)]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<ParentDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ParentDto>>>> GetParents(CancellationToken cancellationToken)
    {
        var result = await _getParentsHandler.HandleAsync(new GetParentsQuery(), cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<ParentDto>>.Ok(result, "Parents retrieved.", HttpContext.TraceIdentifier));
    }

    [HttpGet(ApiRoutes.Parents.Notifications)]
    [Authorize(Policy = AuthorizationExtensions.RequireParent)]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<ParentNotificationItemDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<ParentNotificationItemDto>>>> GetMyNotifications(
        [FromQuery] int take = 50,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUser.UserId.HasValue)
            return Unauthorized(ApiResponse<IReadOnlyList<ParentNotificationItemDto>>.Fail("Parent user context required.", HttpContext.TraceIdentifier));

        var result = await _getNotificationsHandler.HandleAsync(new GetParentNotificationsQuery(_currentUser.UserId.Value, take), cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<ParentNotificationItemDto>>.Ok(result, "Parent notifications retrieved.", HttpContext.TraceIdentifier));
    }

    [HttpPost(ApiRoutes.Parents.MarkNotificationRead)]
    [Authorize(Policy = AuthorizationExtensions.RequireParent)]
    [ProducesResponseType(typeof(ApiResponse<bool>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<bool>>> MarkNotificationRead(
        [FromRoute] Guid notificationId,
        CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue)
            return Unauthorized(ApiResponse<bool>.Fail("Parent user context required.", HttpContext.TraceIdentifier));

        var updated = await _markReadHandler.HandleAsync(new MarkParentNotificationReadCommand(_currentUser.UserId.Value, notificationId), cancellationToken);
        return Ok(ApiResponse<bool>.Ok(updated, updated ? "Notification marked read." : "Notification not found.", HttpContext.TraceIdentifier));
    }

    [HttpGet(ApiRoutes.Parents.ChildrenIdCards)]
    [Authorize(Policy = AuthorizationExtensions.RequireParent)]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<StudentIdCardDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<StudentIdCardDto>>>> GetMyChildrenIdCards(CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue || !_currentUser.SchoolId.HasValue)
            return Unauthorized(ApiResponse<IReadOnlyList<StudentIdCardDto>>.Fail("Parent context required.", HttpContext.TraceIdentifier));

        var result = await _getChildrenIdCardsHandler.HandleAsync(
            new GetParentChildrenIdCardsQuery(_currentUser.SchoolId.Value, _currentUser.UserId.Value),
            cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<StudentIdCardDto>>.Ok(result, "Children ID cards retrieved.", HttpContext.TraceIdentifier));
    }

    [HttpGet(ApiRoutes.Parents.StopOptions)]
    [Authorize(Policy = AuthorizationExtensions.RequireParent)]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<SchoolBusStopOptionDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<SchoolBusStopOptionDto>>>> GetStopOptions(CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue || !_currentUser.SchoolId.HasValue)
            return Unauthorized(ApiResponse<IReadOnlyList<SchoolBusStopOptionDto>>.Fail("Parent context required.", HttpContext.TraceIdentifier));

        var result = await _getStopOptionsHandler.HandleAsync(
            new GetParentStopOptionsQuery(_currentUser.SchoolId.Value),
            cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<SchoolBusStopOptionDto>>.Ok(result, "School bus stop options retrieved.", HttpContext.TraceIdentifier));
    }

    [HttpPost(ApiRoutes.Parents.ChangeStop)]
    [Authorize(Policy = AuthorizationExtensions.RequireParent)]
    [ProducesResponseType(typeof(ApiResponse<ParentStopChangeResponseDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<ParentStopChangeResponseDto>>> ChangeStudentStop(
        [FromRoute] Guid studentId,
        [FromBody] ParentStopChangeRequest request,
        CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue || !_currentUser.SchoolId.HasValue)
            return Unauthorized(ApiResponse<ParentStopChangeResponseDto>.Fail("Parent context required.", HttpContext.TraceIdentifier));

        var result = await _changeStopHandler.HandleAsync(
            new ChangeStudentStopCommand(
                _currentUser.UserId.Value,
                _currentUser.SchoolId.Value,
                studentId,
                request.TargetStopId,
                request.Shift,
                request.Reason),
            cancellationToken);
        return Ok(ApiResponse<ParentStopChangeResponseDto>.Ok(result, result.Message, HttpContext.TraceIdentifier));
    }

    [HttpGet(ApiRoutes.Parents.PickupLocation)]
    [Authorize(Policy = AuthorizationExtensions.RequireParent)]
    [ProducesResponseType(typeof(ApiResponse<ParentPickupLocationDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<ParentPickupLocationDto>>> GetPickupLocation(CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue || !_currentUser.SchoolId.HasValue)
            return Unauthorized(ApiResponse<ParentPickupLocationDto>.Fail("Parent context required.", HttpContext.TraceIdentifier));

        var result = await _getPickupLocationHandler.HandleAsync(
            new GetParentPickupLocationQuery(_currentUser.UserId.Value, _currentUser.SchoolId.Value),
            cancellationToken);
        return Ok(ApiResponse<ParentPickupLocationDto>.Ok(result, "Parent pickup GPS retrieved.", HttpContext.TraceIdentifier));
    }

    [HttpPut(ApiRoutes.Parents.PickupLocation)]
    [Authorize(Policy = AuthorizationExtensions.RequireParent)]
    [ProducesResponseType(typeof(ApiResponse<ParentPickupLocationDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<ParentPickupLocationDto>>> UpdatePickupLocation(
        [FromBody] UpdateParentPickupLocationRequest request,
        CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue || !_currentUser.SchoolId.HasValue)
            return Unauthorized(ApiResponse<ParentPickupLocationDto>.Fail("Parent context required.", HttpContext.TraceIdentifier));

        var result = await _updatePickupLocationHandler.HandleAsync(
            new UpdateParentPickupLocationCommand(
                _currentUser.UserId.Value,
                _currentUser.SchoolId.Value,
                request.Latitude,
                request.Longitude,
                request.Label),
            cancellationToken);
        return Ok(ApiResponse<ParentPickupLocationDto>.Ok(result, "Parent pickup GPS saved to database.", HttpContext.TraceIdentifier));
    }

    [HttpGet(ApiRoutes.Parents.ChildLiveTrip)]
    [Authorize(Policy = AuthorizationExtensions.RequireParent)]
    [ProducesResponseType(typeof(ApiResponse<ParentChildLiveTripDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<ParentChildLiveTripDto>>> GetChildLiveTrip(
        [FromRoute] Guid studentId,
        [FromQuery] string shift = "Morning",
        CancellationToken cancellationToken = default)
    {
        if (!_currentUser.UserId.HasValue || !_currentUser.SchoolId.HasValue)
            return Unauthorized(ApiResponse<ParentChildLiveTripDto>.Fail("Parent context required.", HttpContext.TraceIdentifier));

        var result = await _getChildLiveTripHandler.HandleAsync(
            new GetParentChildLiveTripQuery(_currentUser.UserId.Value, _currentUser.SchoolId.Value, studentId, shift),
            cancellationToken);
        return Ok(ApiResponse<ParentChildLiveTripDto>.Ok(result, "Live child trip status retrieved.", HttpContext.TraceIdentifier));
    }
}

