using Microsoft.EntityFrameworkCore;
using SchoolTrack.Application.Common.Interfaces;
using SchoolTrack.Domain.Interfaces;
using SchoolTrack.Shared.Barcodes;
using SchoolTrack.Shared.DTOs.Boarding;

namespace SchoolTrack.Application.Features.Students;

public sealed record GetAllStudentIdCardsQuery(Guid SchoolId);

public sealed class GetAllStudentIdCardsQueryHandler
{
    private readonly IApplicationDbContext _context;
    private readonly IBarcodeTokenService _barcodeTokenService;
    private readonly IDateTimeProvider _dateTimeProvider;

    public GetAllStudentIdCardsQueryHandler(
        IApplicationDbContext context,
        IBarcodeTokenService barcodeTokenService,
        IDateTimeProvider dateTimeProvider)
    {
        _context = context;
        _barcodeTokenService = barcodeTokenService;
        _dateTimeProvider = dateTimeProvider;
    }

    public async Task<IReadOnlyList<StudentIdCardDto>> HandleAsync(
        GetAllStudentIdCardsQuery query,
        CancellationToken cancellationToken = default)
    {
        var school = await _context.Schools.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == query.SchoolId, cancellationToken);

        var students = await _context.Students
            .IgnoreQueryFilters()
            .Include(s => s.Class)
            .Include(s => s.AssignedBus)
            .Include(s => s.PrimaryParent).ThenInclude(p => p!.User)
            .Include(s => s.ParentLinks).ThenInclude(pl => pl.Parent).ThenInclude(p => p!.User)
            .Where(s => s.SchoolId == query.SchoolId && s.IsActive)
            .OrderBy(s => s.AdmissionNumber)
            .ToListAsync(cancellationToken);

        var cards = new List<StudentIdCardDto>(students.Count);
        bool anyTokenGenerated = false;

        foreach (var student in students)
        {
            var token = await EnsureAndDecryptTokenAsync(student, _barcodeTokenService, _dateTimeProvider.UtcNow);
            if (token.GeneratedNew) anyTokenGenerated = true;

            cards.Add(MapIdCardDto(student, school, token.PublicToken));
        }

        if (anyTokenGenerated)
        {
            await _context.SaveChangesAsync(cancellationToken);
        }

        return cards;
    }

    internal static async Task<(string PublicToken, bool GeneratedNew)> EnsureAndDecryptTokenAsync(
        Domain.Entities.Student student,
        IBarcodeTokenService tokenService,
        DateTimeOffset utcNow)
    {
        if (!string.IsNullOrWhiteSpace(student.BarcodeTokenEncrypted) && !string.IsNullOrWhiteSpace(student.BarcodeTokenHash))
        {
            return (tokenService.DecryptTokenForCard(student.BarcodeTokenEncrypted), false);
        }

        var rawToken = tokenService.GenerateOpaqueToken();
        student.BarcodeTokenHash = tokenService.HashToken(rawToken);
        student.BarcodeTokenEncrypted = tokenService.EncryptTokenForCard(rawToken);
        student.BarcodeTokenIssuedAt = utcNow;
        student.BarcodeTokenExpiresAt = utcNow.AddYears(2);
        student.IsBarcodeTokenRevoked = false;
        await Task.CompletedTask;
        return (rawToken, true);
    }

    internal static StudentIdCardDto MapIdCardDto(
        Domain.Entities.Student student,
        Domain.Entities.School? school,
        string publicToken)
    {
        var parent = student.PrimaryParent ?? student.ParentLinks.FirstOrDefault()?.Parent;
        var parentName = parent != null && !string.IsNullOrWhiteSpace(parent.FullName)
            ? parent.FullName
            : (parent?.User?.FullName ?? "Guardian");
        var parentPhone = parent?.PrimaryPhone ?? student.EmergencyContactPhone ?? string.Empty;

        return new StudentIdCardDto(
            CardPreviewKey: student.Id,
            SchoolName: school?.Name ?? "Springfield Public School",
            SchoolCode: school?.Code ?? "SPRINGFIELD",
            StudentName: student.FullName,
            AdmissionNumber: student.AdmissionNumber,
            RollNumber: student.RollNumber,
            ClassSection: student.Class != null ? $"{student.Class.Grade} - {student.Class.Division}" : "Unassigned",
            ParentName: parentName,
            ParentPhone: parentPhone,
            EmergencyContactPhone: student.EmergencyContactPhone,
            BusNumber: student.AssignedBus?.BusNumber ?? "Unassigned",
            BusRegistrationNumber: student.AssignedBus?.RegistrationNumber ?? "-",
            PhotoUrl: student.PhotoUrl,
            PublicBarcodeToken: publicToken,
            BarcodeFormat: "CODE_128",
            TokenIssuedAtUtc: student.BarcodeTokenIssuedAt,
            TokenExpiresAtUtc: student.BarcodeTokenExpiresAt,
            IsActive: student.IsActive && !student.IsBarcodeTokenRevoked);
    }
}

public sealed record GetStudentIdCardByIdQuery(Guid SchoolId, Guid StudentId);

public sealed class GetStudentIdCardByIdQueryHandler
{
    private readonly IApplicationDbContext _context;
    private readonly IBarcodeTokenService _barcodeTokenService;
    private readonly IDateTimeProvider _dateTimeProvider;

    public GetStudentIdCardByIdQueryHandler(
        IApplicationDbContext context,
        IBarcodeTokenService barcodeTokenService,
        IDateTimeProvider dateTimeProvider)
    {
        _context = context;
        _barcodeTokenService = barcodeTokenService;
        _dateTimeProvider = dateTimeProvider;
    }

    public async Task<StudentIdCardDto> HandleAsync(GetStudentIdCardByIdQuery query, CancellationToken cancellationToken = default)
    {
        var school = await _context.Schools.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == query.SchoolId, cancellationToken);

        var student = await _context.Students
            .IgnoreQueryFilters()
            .Include(s => s.Class)
            .Include(s => s.AssignedBus)
            .Include(s => s.PrimaryParent).ThenInclude(p => p!.User)
            .Include(s => s.ParentLinks).ThenInclude(pl => pl.Parent).ThenInclude(p => p!.User)
            .FirstOrDefaultAsync(s => s.Id == query.StudentId && s.SchoolId == query.SchoolId, cancellationToken)
            ?? throw new KeyNotFoundException($"Student '{query.StudentId}' was not found.");

        var token = await GetAllStudentIdCardsQueryHandler.EnsureAndDecryptTokenAsync(student, _barcodeTokenService, _dateTimeProvider.UtcNow);
        if (token.GeneratedNew)
        {
            await _context.SaveChangesAsync(cancellationToken);
        }

        return GetAllStudentIdCardsQueryHandler.MapIdCardDto(student, school, token.PublicToken);
    }
}

public sealed record GetParentChildrenIdCardsQuery(Guid SchoolId, Guid ParentUserId);

public sealed class GetParentChildrenIdCardsQueryHandler
{
    private readonly IApplicationDbContext _context;
    private readonly IBarcodeTokenService _barcodeTokenService;
    private readonly IDateTimeProvider _dateTimeProvider;

    public GetParentChildrenIdCardsQueryHandler(
        IApplicationDbContext context,
        IBarcodeTokenService barcodeTokenService,
        IDateTimeProvider dateTimeProvider)
    {
        _context = context;
        _barcodeTokenService = barcodeTokenService;
        _dateTimeProvider = dateTimeProvider;
    }

    public async Task<IReadOnlyList<StudentIdCardDto>> HandleAsync(
        GetParentChildrenIdCardsQuery query,
        CancellationToken cancellationToken = default)
    {
        var school = await _context.Schools.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == query.SchoolId, cancellationToken);

        var parent = await _context.Parents
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.UserId == query.ParentUserId && p.SchoolId == query.SchoolId, cancellationToken)
            ?? throw new KeyNotFoundException("Parent profile not found.");

        var students = await _context.Students
            .IgnoreQueryFilters()
            .Include(s => s.Class)
            .Include(s => s.AssignedBus)
            .Include(s => s.PrimaryParent).ThenInclude(p => p!.User)
            .Include(s => s.ParentLinks).ThenInclude(pl => pl.Parent).ThenInclude(p => p!.User)
            .Where(s => s.SchoolId == query.SchoolId &&
                        (s.ParentId == parent.Id || s.ParentLinks.Any(pl => pl.ParentId == parent.Id)))
            .OrderBy(s => s.AdmissionNumber)
            .ToListAsync(cancellationToken);

        var cards = new List<StudentIdCardDto>(students.Count);
        bool anyTokenGenerated = false;

        foreach (var student in students)
        {
            var token = await GetAllStudentIdCardsQueryHandler.EnsureAndDecryptTokenAsync(student, _barcodeTokenService, _dateTimeProvider.UtcNow);
            if (token.GeneratedNew) anyTokenGenerated = true;
            cards.Add(GetAllStudentIdCardsQueryHandler.MapIdCardDto(student, school, token.PublicToken));
        }

        if (anyTokenGenerated)
        {
            await _context.SaveChangesAsync(cancellationToken);
        }

        return cards;
    }
}

public sealed record RotateStudentBarcodeTokenCommand(Guid SchoolId, Guid StudentId);

public sealed class RotateStudentBarcodeTokenCommandHandler
{
    private readonly IApplicationDbContext _context;
    private readonly IBarcodeTokenService _barcodeTokenService;
    private readonly IDateTimeProvider _dateTimeProvider;

    public RotateStudentBarcodeTokenCommandHandler(
        IApplicationDbContext context,
        IBarcodeTokenService barcodeTokenService,
        IDateTimeProvider dateTimeProvider)
    {
        _context = context;
        _barcodeTokenService = barcodeTokenService;
        _dateTimeProvider = dateTimeProvider;
    }

    public async Task<StudentIdCardDto> HandleAsync(RotateStudentBarcodeTokenCommand command, CancellationToken cancellationToken = default)
    {
        var school = await _context.Schools.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == command.SchoolId, cancellationToken);

        var student = await _context.Students
            .IgnoreQueryFilters()
            .Include(s => s.Class)
            .Include(s => s.AssignedBus)
            .Include(s => s.PrimaryParent).ThenInclude(p => p!.User)
            .Include(s => s.ParentLinks).ThenInclude(pl => pl.Parent).ThenInclude(p => p!.User)
            .FirstOrDefaultAsync(s => s.Id == command.StudentId && s.SchoolId == command.SchoolId, cancellationToken)
            ?? throw new KeyNotFoundException($"Student '{command.StudentId}' was not found.");

        var utcNow = _dateTimeProvider.UtcNow;
        var rawToken = _barcodeTokenService.GenerateOpaqueToken();
        student.BarcodeTokenHash = _barcodeTokenService.HashToken(rawToken);
        student.BarcodeTokenEncrypted = _barcodeTokenService.EncryptTokenForCard(rawToken);
        student.BarcodeTokenIssuedAt = utcNow;
        student.BarcodeTokenExpiresAt = utcNow.AddYears(2);
        student.IsBarcodeTokenRevoked = false;

        await _context.SaveChangesAsync(cancellationToken);
        return GetAllStudentIdCardsQueryHandler.MapIdCardDto(student, school, rawToken);
    }
}
