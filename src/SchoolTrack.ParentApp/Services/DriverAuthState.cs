using SchoolTrack.DriverApp.Models;
using SchoolTrack.Shared.DTOs.Routes;

namespace SchoolTrack.DriverApp.Services;

public class DriverAuthState
{
    private DriverSession? _session;

    public event Action? OnChange;

    public bool IsAuthenticated => _session != null && !string.IsNullOrWhiteSpace(_session.AccessToken);

    public DriverSession? CurrentSession => _session;

    public Guid? ActiveTripId { get; private set; }

    public string CurrentShift { get; private set; } = "Morning";

    public DriverRemainingRouteDto? LatestRemainingRoute { get; private set; }

    public DateTimeOffset? LatestRemainingRouteUpdatedAtUtc { get; private set; }

    public bool IsInTransit => _session?.ShiftStatus == "InTransit";

    public bool IsCompleted => _session?.ShiftStatus == "Completed";

    public DriverAuthState()
    {
        InitializeDefaultDemoSession();
    }

    public void InitializeDefaultDemoSession()
    {
        var schoolId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var driverId = Guid.Parse("77777777-7777-7777-7777-777777777777");
        var busId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var routeId = Guid.Parse("88888888-8888-8888-8888-888888888888");

        _session = new DriverSession(
            DriverId: driverId,
            SchoolId: schoolId,
            FullName: "Ramesh Pawar",
            LicenseNumber: "driver1@schooltrack.in",
            PhoneNumber: "+919822090001",
            AvatarUrl: string.Empty,
            BusId: busId,
            BusNumber: "Bus 01",
            RouteId: routeId,
            RouteName: "Route 1001 • Ahan",
            AccessToken: "demo-driver-jwt-token-ramesh",
            ShiftStatus: "InTransit"
        );

        ActiveTripId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    }

    public void SetSession(DriverSession session)
    {
        _session = session;
        ActiveTripId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        NotifyStateChanged();
    }

    public void StartTrip()
    {
        if (_session != null)
        {
            _session = _session with { ShiftStatus = "InTransit" };
            NotifyStateChanged();
        }
    }

    public void CompleteTrip()
    {
        if (_session != null)
        {
            _session = _session with { ShiftStatus = "Completed" };
            NotifyStateChanged();
        }
    }

    public void SwitchShift(string shift)
    {
        CurrentShift = shift;
        if (_session != null)
        {
            var isEvening = shift.Equals("Evening", StringComparison.OrdinalIgnoreCase) || shift.Equals("Afternoon", StringComparison.OrdinalIgnoreCase);
            var routeName = isEvening
                ? "Evening Route 1001 • Ahan (Drop)"
                : "Morning Route 1001 • Ahan";
            var tripId = isEvening
                ? Guid.Parse("33333333-3333-3333-3333-333333333334")
                : Guid.Parse("33333333-3333-3333-3333-333333333333");

            _session = _session with
            {
                RouteName = routeName,
                ShiftStatus = "InTransit"
            };
            ActiveTripId = tripId;
            LatestRemainingRoute = null;
            LatestRemainingRouteUpdatedAtUtc = null;
            NotifyStateChanged();
        }
    }

    public void SetLatestRemainingRoute(DriverRemainingRouteDto? route)
    {
        LatestRemainingRoute = route;
        LatestRemainingRouteUpdatedAtUtc = route != null ? DateTimeOffset.UtcNow : null;
        NotifyStateChanged();
    }

    public void ResetTrip()
    {
        if (_session != null)
        {
            _session = _session with { ShiftStatus = "InTransit" };
            NotifyStateChanged();
        }
    }

    public void Logout()
    {
        _session = null;
        ActiveTripId = null;
        LatestRemainingRoute = null;
        LatestRemainingRouteUpdatedAtUtc = null;
        NotifyStateChanged();
    }

    public void NotifyStateChanged() => OnChange?.Invoke();
}

