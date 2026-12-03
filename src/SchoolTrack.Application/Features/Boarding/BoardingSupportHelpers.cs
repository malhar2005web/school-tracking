using Microsoft.EntityFrameworkCore;
using SchoolTrack.Application.Common.Interfaces;
using SchoolTrack.Domain.Constants;
using SchoolTrack.Domain.Entities;

namespace SchoolTrack.Application.Features.Boarding;

/// <summary>
/// Shared helper routines for driver-to-bus resolution, school-local dates, and shift normalization.
/// </summary>
internal static class BoardingSupportHelpers
{
    public sealed record BusDriverContact(Guid DriverId, string DriverName, string DriverPhone);

    public static string NormalizeShift(string? rawShift)
    {
        if (string.Equals(rawShift?.Trim(), "Evening", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(rawShift?.Trim(), TripShifts.Afternoon, StringComparison.OrdinalIgnoreCase))
        {
            return TripShifts.Afternoon;
        }
        return TripShifts.Morning;
    }

    public static string FormatDisplayShift(string? shift) =>
        NormalizeShift(shift) == TripShifts.Afternoon ? "Evening" : "Morning";

    public static DateOnly ResolveSchoolLocalDate(DateTimeOffset utcTime, string? timeZoneId)
    {
        var tz = ResolveTimeZone(timeZoneId);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(utcTime, tz).Date);
    }

    public static TimeZoneInfo ResolveTimeZone(string? timeZoneId)
    {
        if (!string.IsNullOrWhiteSpace(timeZoneId))
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            }
            catch
            {
                // Fall back to IST / UTC
            }
        }

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");
        }
        catch
        {
            return TimeZoneInfo.Utc;
        }
    }

    public static async Task<Dictionary<Guid, BusDriverContact>> ResolveBusDriversMapAsync(
        IApplicationDbContext context,
        Guid schoolId,
        CancellationToken cancellationToken)
    {
        var buses = await context.Buses
            .IgnoreQueryFilters()
            .Where(b => b.SchoolId == schoolId && b.IsActive)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var currentAssignments = await context.BusAssignments
            .IgnoreQueryFilters()
            .Include(ba => ba.Driver).ThenInclude(d => d!.User)
            .Where(ba => ba.SchoolId == schoolId && ba.IsCurrent)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var driverIds = buses.Where(b => b.DriverId.HasValue).Select(b => b.DriverId!.Value).Distinct().ToList();
        var fallbackDrivers = driverIds.Count > 0
            ? await context.Drivers
                .IgnoreQueryFilters()
                .Include(d => d.User)
                .Where(d => driverIds.Contains(d.Id))
                .AsNoTracking()
                .ToDictionaryAsync(d => d.Id, cancellationToken)
            : new Dictionary<Guid, Driver>();

        var result = new Dictionary<Guid, BusDriverContact>();
        foreach (var bus in buses)
        {
            var assign = currentAssignments.FirstOrDefault(ba => ba.BusId == bus.Id && ba.Driver != null);
            Driver? drv = assign?.Driver;
            if (drv == null && bus.DriverId.HasValue && fallbackDrivers.TryGetValue(bus.DriverId.Value, out var fb))
            {
                drv = fb;
            }

            if (drv != null)
            {
                var name = drv.User?.FullName ?? "Assigned Driver";
                var phone = !string.IsNullOrWhiteSpace(drv.Phone) ? drv.Phone : (drv.User?.PhoneNumber ?? string.Empty);
                result[bus.Id] = new BusDriverContact(drv.Id, name, phone);
            }
        }

        return result;
    }

    public static async Task<Bus?> FindCoveringBusForRouteAsync(
        IApplicationDbContext context,
        Guid schoolId,
        Guid routeId,
        CancellationToken cancellationToken)
    {
        var directBus = await context.Buses
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(b => b.SchoolId == schoolId && b.IsActive && b.RouteId == routeId, cancellationToken);
        if (directBus != null)
            return directBus;

        var routeAssignment = await context.RouteAssignments
            .IgnoreQueryFilters()
            .Include(ra => ra.Bus)
            .Where(ra => ra.SchoolId == schoolId && ra.RouteId == routeId && ra.IsActive)
            .OrderByDescending(ra => ra.EffectiveFrom)
            .FirstOrDefaultAsync(cancellationToken);

        return routeAssignment?.Bus;
    }

    public static async Task<StudentStopOverride?> GetActiveStopOverrideAsync(
        IApplicationDbContext context,
        Guid schoolId,
        Guid studentId,
        DateOnly serviceDate,
        string shift,
        CancellationToken cancellationToken)
    {
        var normalizedShift = NormalizeShift(shift);
        return await context.StudentStopOverrides
            .IgnoreQueryFilters()
            .Include(o => o.OriginalBus)
            .Include(o => o.TargetBus)
            .Include(o => o.TargetStop)
            .Where(o => o.SchoolId == schoolId &&
                        o.StudentId == studentId &&
                        o.ServiceDate == serviceDate &&
                        o.Shift == normalizedShift &&
                        o.IsActive)
            .OrderByDescending(o => o.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
