using SchoolTrack.ParentApp.Models;
using SchoolTrack.Shared.DTOs.Routes;

namespace SchoolTrack.ParentApp.Services;

public class ParentAuthState
{
    private ParentSession? _session;
    private ChildProfileModel? _activeChild;
    private ParentPickupLocationDto? _latestPickupLocation;
    private string _currentShift = "Morning";
    private bool _isTripClosed = false;
    private DateTimeOffset? _closedAt;

    public event Action? OnChange;

    public bool IsAuthenticated => _session != null && !string.IsNullOrWhiteSpace(_session.AccessToken);

    public ParentSession? CurrentSession => _session;

    public ChildProfileModel? ActiveChild => _activeChild;

    public ParentPickupLocationDto? LatestPickupLocation => _latestPickupLocation;

    public string? PickupLocationDisplay => FormatPickupDisplay(_latestPickupLocation);

    public IReadOnlyList<ChildProfileModel> LinkedChildren => _session?.LinkedChildren ?? Array.Empty<ChildProfileModel>();

    public string CurrentShift => _currentShift;

    public bool IsTripClosed => _isTripClosed;

    public DateTimeOffset? ClosedAt => _closedAt;

    public ParentAuthState()
    {
        // Initialize with default demo session matching Stitch UI specifications
        InitializeDefaultDemoSession();
    }

    public void InitializeDefaultDemoSession()
    {
        var schoolId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var parentId = Guid.Parse("44444444-4444-4444-4444-444444444444");

        var aarav = new ChildProfileModel(
            StudentId: Guid.Parse("55555555-5555-5555-5555-555555555555"),
            FullName: "Aarav Sharma",
            Grade: "Grade 4",
            ClassSection: "Grade 4 - A",
            AdmissionNumber: "ST-2026-001",
            SchoolName: "Springfield Public School",
            AvatarUrl: string.Empty,
            RfidCardUid: "9483232701",
            IsRfidCardActive: true,
            BusId: Guid.Parse("22222222-2222-2222-2222-222222222222"),
            BusNumber: "Bus 01",
            RouteName: "Route 1001 • Ahan",
            PrimaryDriverName: "Ramesh Pawar",
            DriverPhoneNumber: "+919822090001",
            DriverAvatarUrl: string.Empty,
            DriverRating: 4.9,
            MorningPickupStopName: "Anand Nagar Stop",
            MorningPickupTime: "07:40 AM",
            AfternoonDropOffStopName: "Anand Nagar Stop",
            AfternoonDropOffTime: "03:30 PM",
            IsOnBus: false
        );

        var ananya = new ChildProfileModel(
            StudentId: Guid.Parse("66666666-6666-6666-6666-666666666666"),
            FullName: "Ananya Sharma",
            Grade: "Grade 2",
            ClassSection: "Grade 2 - B",
            AdmissionNumber: "ST-2026-002",
            SchoolName: "Springfield Public School",
            AvatarUrl: string.Empty,
            RfidCardUid: "5502604597",
            IsRfidCardActive: true,
            BusId: Guid.Parse("22222222-2222-2222-2222-222222222222"),
            BusNumber: "Bus 01",
            RouteName: "Route 1001 • Ahan",
            PrimaryDriverName: "Ramesh Pawar",
            DriverPhoneNumber: "+919822090001",
            DriverAvatarUrl: string.Empty,
            DriverRating: 4.9,
            MorningPickupStopName: "Anand Nagar Stop",
            MorningPickupTime: "07:40 AM",
            AfternoonDropOffStopName: "Anand Nagar Stop",
            AfternoonDropOffTime: "03:30 PM",
            IsOnBus: false
        );

        _session = new ParentSession(
            ParentUserId: parentId,
            SchoolId: schoolId,
            FullName: "Rajesh Sharma",
            Email: "rajesh.sharma@family.schooltrack.in",
            PhoneNumber: "+919822011101",
            AccessToken: "demo-parent-token-rajesh",
            ExpiresAtUtc: DateTimeOffset.UtcNow.AddDays(7),
            LinkedChildren: new List<ChildProfileModel> { aarav, ananya }
        );

        _activeChild = aarav;
    }

    public void SetSession(ParentSession session)
    {
        _session = session;
        _activeChild = session.LinkedChildren.FirstOrDefault();
        NotifyStateChanged();
    }

    public void SelectChild(Guid studentId)
    {
        if (_session != null)
        {
            var match = _session.LinkedChildren.FirstOrDefault(c => c.StudentId == studentId);
            if (match != null)
            {
                _activeChild = match;
                NotifyStateChanged();
            }
        }
    }

    public void SwitchShift(string shift)
    {
        _currentShift = shift;
        _isTripClosed = false;
        _closedAt = null;

        if (_activeChild != null)
        {
            var isMorning = shift.Equals("Morning", StringComparison.OrdinalIgnoreCase);
            var inOut = isMorning ? "IN (On-Bus)" : "IN (On-Bus)";
            _activeChild = _activeChild with
            {
                CurrentShift = shift,
                InOutStatus = inOut,
                IsOnBus = true
            };
        }

        NotifyStateChanged();
    }

    public void CompleteTrip()
    {
        _isTripClosed = true;
        _closedAt = DateTimeOffset.UtcNow;
        if (_activeChild != null)
        {
            _activeChild = _activeChild with
            {
                InOutStatus = "OUT (Safe Arrival)",
                IsOnBus = false,
                LastStatusChangeAt = _closedAt
            };
        }
        NotifyStateChanged();
    }

    public void ReopenTrip()
    {
        _isTripClosed = false;
        _closedAt = null;
        if (_activeChild != null)
        {
            _activeChild = _activeChild with
            {
                InOutStatus = "IN (On-Bus)",
                IsOnBus = true
            };
        }
        NotifyStateChanged();
    }

    public void UpdateChildPickupStop(string newStopName, string newEtaTime)
    {
        if (_activeChild != null)
        {
            if (_currentShift.Equals("Morning", StringComparison.OrdinalIgnoreCase))
            {
                _activeChild = _activeChild with
                {
                    MorningPickupStopName = newStopName,
                    MorningPickupTime = newEtaTime
                };
            }
            else
            {
                _activeChild = _activeChild with
                {
                    AfternoonDropOffStopName = newStopName,
                    AfternoonDropOffTime = newEtaTime
                };
            }
            NotifyStateChanged();
        }
    }

    public void UpdateActiveChildStatus(string inOutStatus, bool isOnBus)
    {
        if (_activeChild != null)
        {
            _activeChild = _activeChild with
            {
                InOutStatus = inOutStatus,
                IsOnBus = isOnBus,
                LastStatusChangeAt = DateTimeOffset.UtcNow
            };
            NotifyStateChanged();
        }
    }

    public void Logout()
    {
        _session = null;
        _activeChild = null;
        _latestPickupLocation = null;
        NotifyStateChanged();
    }

    public void SetPickupLocation(ParentPickupLocationDto? pickup)
    {
        var prevDisplay = FormatPickupDisplay(_latestPickupLocation);
        _latestPickupLocation = pickup;
        var nextDisplay = FormatPickupDisplay(pickup);

        if (!string.IsNullOrWhiteSpace(nextDisplay) && _session != null)
        {
            var updatedChildren = _session.LinkedChildren
                .Select(c => c with
                {
                    MorningPickupStopName = nextDisplay,
                    AfternoonDropOffStopName = nextDisplay
                })
                .ToList();
            _session = _session with { LinkedChildren = updatedChildren };
            if (_activeChild != null)
            {
                _activeChild = updatedChildren.FirstOrDefault(c => c.StudentId == _activeChild.StudentId)
                    ?? updatedChildren.FirstOrDefault();
            }
        }

        if (!string.Equals(prevDisplay, nextDisplay, StringComparison.Ordinal))
        {
            NotifyStateChanged();
        }
    }

    private static string? FormatPickupDisplay(ParentPickupLocationDto? pickup)
    {
        if (pickup?.Latitude is not decimal lat || pickup.Longitude is not decimal lng)
            return null;

        var label = pickup.Label?.Trim();
        if (string.IsNullOrWhiteSpace(label) || label.Equals("Home Phone GPS", StringComparison.OrdinalIgnoreCase))
            return $"Home GPS ({lat:F5}, {lng:F5})";

        return label.Contains('(') ? label : $"{label} ({lat:F5}, {lng:F5})";
    }

    public void NotifyStateChanged() => OnChange?.Invoke();
}

