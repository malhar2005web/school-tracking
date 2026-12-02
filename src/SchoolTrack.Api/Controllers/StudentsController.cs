using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SchoolTrack.Api.Extensions;
using SchoolTrack.Application.Features.Students;
using SchoolTrack.Domain.Interfaces;
using SchoolTrack.Shared.Barcodes;
using SchoolTrack.Shared.Constants;
using SchoolTrack.Shared.DTOs.Boarding;
using SchoolTrack.Shared.DTOs.Students;
using SchoolTrack.Shared.Models;

namespace SchoolTrack.Api.Controllers;

[ApiController]
[Route(ApiRoutes.Students.Base)]
[Authorize(Policy = AuthorizationExtensions.RequireSchoolAdmin)]
public sealed class StudentsController : ControllerBase
{
    private readonly CreateStudentCommandHandler _createStudentHandler;
    private readonly UpdateStudentCommandHandler _updateStudentHandler;
    private readonly GetStudentsQueryHandler _getStudentsHandler;
    private readonly GetStudentByIdQueryHandler _getStudentByIdHandler;
    private readonly GetAllStudentIdCardsQueryHandler _getAllIdCardsHandler;
    private readonly GetStudentIdCardByIdQueryHandler _getIdCardByIdHandler;
    private readonly RotateStudentBarcodeTokenCommandHandler _rotateBarcodeHandler;
    private readonly ICurrentUser _currentUser;

    public StudentsController(
        CreateStudentCommandHandler createStudentHandler,
        UpdateStudentCommandHandler updateStudentHandler,
        GetStudentsQueryHandler getStudentsHandler,
        GetStudentByIdQueryHandler getStudentByIdHandler,
        GetAllStudentIdCardsQueryHandler getAllIdCardsHandler,
        GetStudentIdCardByIdQueryHandler getIdCardByIdHandler,
        RotateStudentBarcodeTokenCommandHandler rotateBarcodeHandler,
        ICurrentUser currentUser)
    {
        _createStudentHandler = createStudentHandler;
        _updateStudentHandler = updateStudentHandler;
        _getStudentsHandler = getStudentsHandler;
        _getStudentByIdHandler = getStudentByIdHandler;
        _getAllIdCardsHandler = getAllIdCardsHandler;
        _getIdCardByIdHandler = getIdCardByIdHandler;
        _rotateBarcodeHandler = rotateBarcodeHandler;
        _currentUser = currentUser;
    }

    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<StudentDto>), StatusCodes.Status201Created)]
    public async Task<ActionResult<ApiResponse<StudentDto>>> CreateStudent(
        [FromBody] CreateStudentRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreateStudentCommand(
            request.ClassId,
            request.AdmissionNumber,
            request.FirstName,
            request.LastName,
            request.PhotoUrl,
            request.Gender,
            request.DateOfBirth,
            request.EmergencyContactPhone,
            request.SeatNumber);

        var result = await _createStudentHandler.HandleAsync(command, cancellationToken);

        return CreatedAtAction(
            nameof(GetStudentById),
            new { id = result.Id },
            ApiResponse<StudentDto>.Ok(result, "Student registered successfully.", HttpContext.TraceIdentifier));
    }

    [HttpPut(ApiRoutes.Students.Id)]
    [ProducesResponseType(typeof(ApiResponse<StudentDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<StudentDto>>> UpdateStudent(
        [FromRoute] Guid id,
        [FromBody] UpdateStudentRequest request,
        CancellationToken cancellationToken)
    {
        var command = new UpdateStudentCommand(
            id,
            request.ClassId,
            request.FirstName,
            request.LastName,
            request.PhotoUrl,
            request.EmergencyContactPhone,
            request.SeatNumber,
            request.IsActive);

        var result = await _updateStudentHandler.HandleAsync(command, cancellationToken);
        return Ok(ApiResponse<StudentDto>.Ok(result, "Student updated successfully.", HttpContext.TraceIdentifier));
    }

    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<StudentDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<StudentDto>>>> GetStudents(CancellationToken cancellationToken)
    {
        var result = await _getStudentsHandler.HandleAsync(new GetStudentsQuery(), cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<StudentDto>>.Ok(result, "Students retrieved.", HttpContext.TraceIdentifier));
    }

    [HttpGet(ApiRoutes.Students.Id)]
    [ProducesResponseType(typeof(ApiResponse<StudentDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<StudentDto>>> GetStudentById(
        [FromRoute] Guid id,
        CancellationToken cancellationToken)
    {
        var result = await _getStudentByIdHandler.HandleAsync(new GetStudentByIdQuery(id), cancellationToken);
        return Ok(ApiResponse<StudentDto>.Ok(result, "Student details retrieved.", HttpContext.TraceIdentifier));
    }

    [HttpGet(ApiRoutes.Students.IdCards)]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<StudentIdCardDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<StudentIdCardDto>>>> GetAllIdCards(CancellationToken cancellationToken)
    {
        if (!_currentUser.SchoolId.HasValue)
            return Unauthorized(ApiResponse<IReadOnlyList<StudentIdCardDto>>.Fail("School tenant context required.", HttpContext.TraceIdentifier));

        var result = await _getAllIdCardsHandler.HandleAsync(new GetAllStudentIdCardsQuery(_currentUser.SchoolId.Value), cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<StudentIdCardDto>>.Ok(result, "Student ID cards generated.", HttpContext.TraceIdentifier));
    }

    [HttpGet(ApiRoutes.Students.StudentIdCard)]
    [ProducesResponseType(typeof(ApiResponse<StudentIdCardDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<StudentIdCardDto>>> GetIdCardById(
        [FromRoute] Guid id,
        CancellationToken cancellationToken)
    {
        if (!_currentUser.SchoolId.HasValue)
            return Unauthorized(ApiResponse<StudentIdCardDto>.Fail("School tenant context required.", HttpContext.TraceIdentifier));

        var result = await _getIdCardByIdHandler.HandleAsync(new GetStudentIdCardByIdQuery(_currentUser.SchoolId.Value, id), cancellationToken);
        return Ok(ApiResponse<StudentIdCardDto>.Ok(result, "Student ID card generated.", HttpContext.TraceIdentifier));
    }

    [HttpGet(ApiRoutes.Students.StudentIdCardSvg)]
    [Produces("image/svg+xml")]
    public async Task<IActionResult> GetIdCardBarcodeSvg(
        [FromRoute] Guid id,
        CancellationToken cancellationToken)
    {
        if (!_currentUser.SchoolId.HasValue)
            return Unauthorized();

        var card = await _getIdCardByIdHandler.HandleAsync(new GetStudentIdCardByIdQuery(_currentUser.SchoolId.Value, id), cancellationToken);
        var svg = Code128BarcodeGenerator.GenerateSvg(card.PublicBarcodeToken, height: 80, showText: true);
        Response.Headers.ContentDisposition = $"inline; filename=\"barcode-{card.AdmissionNumber}.svg\"";
        return Content(svg, "image/svg+xml; charset=utf-8");
    }

    [HttpPost(ApiRoutes.Students.RotateBarcode)]
    [ProducesResponseType(typeof(ApiResponse<StudentIdCardDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<StudentIdCardDto>>> RotateBarcodeToken(
        [FromRoute] Guid id,
        CancellationToken cancellationToken)
    {
        if (!_currentUser.SchoolId.HasValue)
            return Unauthorized(ApiResponse<StudentIdCardDto>.Fail("School tenant context required.", HttpContext.TraceIdentifier));

        var result = await _rotateBarcodeHandler.HandleAsync(new RotateStudentBarcodeTokenCommand(_currentUser.SchoolId.Value, id), cancellationToken);
        return Ok(ApiResponse<StudentIdCardDto>.Ok(result, "Barcode token rotated securely.", HttpContext.TraceIdentifier));
    }
}

