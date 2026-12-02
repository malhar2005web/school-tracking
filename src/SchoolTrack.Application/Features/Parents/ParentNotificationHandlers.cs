using Microsoft.EntityFrameworkCore;
using SchoolTrack.Application.Common.Interfaces;
using SchoolTrack.Domain.Interfaces;
using SchoolTrack.Shared.DTOs.Boarding;

namespace SchoolTrack.Application.Features.Parents;

public sealed record GetParentNotificationsQuery(Guid ParentUserId, int Take = 50);

public sealed class GetParentNotificationsQueryHandler
{
    private readonly IApplicationDbContext _context;

    public GetParentNotificationsQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<ParentNotificationItemDto>> HandleAsync(
        GetParentNotificationsQuery query,
        CancellationToken cancellationToken = default)
    {
        var items = await _context.ParentNotifications
            .IgnoreQueryFilters()
            .Include(n => n.Student)
            .Where(n => n.ParentUserId == query.ParentUserId)
            .OrderByDescending(n => n.OccurredAt)
            .Take(Math.Clamp(query.Take, 1, 100))
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return items.Select(n => new ParentNotificationItemDto(
            Id: n.Id,
            Title: n.Title,
            Message: n.Message,
            StudentName: n.Student?.FullName ?? "Student",
            BusNumber: n.BusNumber,
            EventType: n.EventType,
            Latitude: n.Latitude,
            Longitude: n.Longitude,
            LocationLabel: n.LocationLabel,
            DeliveryChannel: n.DeliveryChannel,
            PushProviderStatus: n.PushProviderStatus,
            IsRead: n.IsRead,
            OccurredAtUtc: n.OccurredAt)).ToList();
    }
}

public sealed record MarkParentNotificationReadCommand(Guid ParentUserId, Guid NotificationId);

public sealed class MarkParentNotificationReadCommandHandler
{
    private readonly IApplicationDbContext _context;
    private readonly IDateTimeProvider _dateTimeProvider;

    public MarkParentNotificationReadCommandHandler(IApplicationDbContext context, IDateTimeProvider dateTimeProvider)
    {
        _context = context;
        _dateTimeProvider = dateTimeProvider;
    }

    public async Task<bool> HandleAsync(MarkParentNotificationReadCommand command, CancellationToken cancellationToken = default)
    {
        var notif = await _context.ParentNotifications
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(n => n.Id == command.NotificationId && n.ParentUserId == command.ParentUserId, cancellationToken);

        if (notif == null) return false;

        notif.IsRead = true;
        notif.ReadAt = _dateTimeProvider.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
