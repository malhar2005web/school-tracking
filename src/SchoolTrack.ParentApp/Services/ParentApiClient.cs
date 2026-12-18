using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using SchoolTrack.ParentApp.Models;
using SchoolTrack.Shared.Configuration;
using SchoolTrack.Shared.DTOs.Auth;
using SchoolTrack.Shared.DTOs.Boarding;
using SchoolTrack.Shared.DTOs.Devices;
using SchoolTrack.Shared.DTOs.Routes;
using SchoolTrack.Shared.DTOs.Trips;
using SchoolTrack.Shared.Models;

namespace SchoolTrack.ParentApp.Services;

public class ParentApiClient : IParentApiClient
{
    private readonly HttpClient _http;
    private readonly ParentAuthState _authState;
    private readonly BackendEndpointState _endpoint;
    private readonly ILogger<ParentApiClient> _logger;

    public ParentApiClient(HttpClient http, ParentAuthState authState, ILogger<ParentApiClient> logger, BackendEndpointState? endpoint = null)
    {
        _http = http;
        _authState = authState;
        _endpoint = endpoint ?? new BackendEndpointState("http://localhost:5101/");
        _logger = logger;
    }

    private void ApplyHeaders()
    {
        var session = _authState.CurrentSession;
        if (session != null && !string.IsNullOrWhiteSpace(session.AccessToken))
        {
            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
            _http.DefaultRequestHeaders.Remove("X-School-Id");
            _http.DefaultRequestHeaders.Add("X-School-Id", session.SchoolId.ToString());
        }
    }

    public async Task<ParentSession?> LoginWithPhoneAsync(string phoneNumber, string otpCode)
    {
        // Simulate remote OTP verification call
        await Task.Delay(100);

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
            RouteName: "Route 1001",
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

        var maya = new ChildProfileModel(
            StudentId: Guid.Parse("66666666-6666-6666-6666-666666666666"),
            FullName: "Maya Martinez",
            Grade: "Grade 1",
            ClassSection: "Class 1A",
            AdmissionNumber: "ST-88220",
            SchoolName: "Oakridge Elementary",
            AvatarUrl: "https://lh3.googleusercontent.com/aida-public/AB6AXuD9dKIaQUU9h42sNd8oUEUv43uMcsxluN1p-E8T706D56YLD-sfigov8-XaEzIlPhe9oVk1pI1tsG8GhEgV_CayKJWU9J2Q_WMssM1w3YUIf-d3fs9ExbONRN3qgVUuQVU9oIf4244keIKmANrbecnnPIn7jucmKiNvCB-YFRb3oao93xnf5sE5EmLHBCwtSSGwMmrp0-X1p0_eIfoRphvfmMP4dhSCaXVQo1MYwB4",
            RfidCardUid: "7C-12-E5-88",
            IsRfidCardActive: true,
            BusId: Guid.Parse("22222222-2222-2222-2222-222222222222"),
            BusNumber: "Bus #14",
            RouteName: "Morning Route A • Oakridge Bound",
            PrimaryDriverName: "Robert Jenkins",
            DriverPhoneNumber: "+1 (555) 329-8472",
            DriverAvatarUrl: "https://lh3.googleusercontent.com/aida-public/AB6AXuAFrPPwe8Q228TD2qqumI7mbdRj2huhzXJ4IIeNLkiVyNwREAD3fXB8WR9UWI-f8oqn-DfnM14NsLr_fA8gCMOJ7DyskjIurGpVIpCCrZMohsoTpDMxaSHZuKEm3D4xBsoHZz1e8tkLGYnm8lCsOnMbHDKIngoN98ofTTAb1SYpTPusgVlhuXGmx9FQ0fUtpb6TsaDZGIjALJusVxxi2cofTOGO4YO2J4TES6BjmVM",
            DriverRating: 4.9,
            MorningPickupStopName: "Oakridge & 5th Ave",
            MorningPickupTime: "07:42 AM",
            AfternoonDropOffStopName: "Home Front Porch",
            AfternoonDropOffTime: "03:45 PM",
            IsOnBus: true
        );

        return new ParentSession(
            ParentUserId: parentId,
            SchoolId: schoolId,
            FullName: "Rajesh Sharma",
            Email: "rajesh.sharma@family.schooltrack.in",
            PhoneNumber: phoneNumber,
            AccessToken: "demo-jwt-token-parent-rajesh",
            ExpiresAtUtc: DateTimeOffset.UtcNow.AddDays(7),
            LinkedChildren: new List<ChildProfileModel> { aarav }
        );
    }

    public async Task<ParentSession?> LoginWithEmailAsync(string email, string password)
    {
        try
        {
            var res = await _http.PostAsJsonAsync(_endpoint.BuildUri("/api/v1/auth/login"), new LoginRequest(email, password));
            if (res.IsSuccessStatusCode)
            {
                var body = await res.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>();
                if (body?.Data != null)
                {
                    var auth = body.Data;
                    var children = new List<ChildProfileModel>();

                    using var req = new HttpRequestMessage(HttpMethod.Get, _endpoint.BuildUri("/api/v1/parents/children/id-cards"));
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
                    if (auth.User.SchoolId.HasValue)
                        req.Headers.Add("X-School-Id", auth.User.SchoolId.Value.ToString());

                    string pickupDisplay = "Assigned Bus Stop";
                    string dropDisplay = "Home Stop";
                    ParentPickupLocationDto? savedPickup = null;
                    try
                    {
                        using var pickupReq = new HttpRequestMessage(HttpMethod.Get, _endpoint.BuildUri("/api/v1/parents/pickup-location"));
                        pickupReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
                        if (auth.User.SchoolId.HasValue)
                            pickupReq.Headers.Add("X-School-Id", auth.User.SchoolId.Value.ToString());
                        var pickupRes = await _http.SendAsync(pickupReq);
                        if (pickupRes.IsSuccessStatusCode)
                        {
                            var pickupBody = await pickupRes.Content.ReadFromJsonAsync<ApiResponse<ParentPickupLocationDto>>();
                            savedPickup = pickupBody?.Data;
                            if (savedPickup?.Latitude is decimal pLat && savedPickup.Longitude is decimal pLng)
                            {
                                var lbl = savedPickup.Label?.Trim();
                                var formatted = string.IsNullOrWhiteSpace(lbl) || lbl.Equals("Home Phone GPS", StringComparison.OrdinalIgnoreCase)
                                    ? $"Home GPS ({pLat:F5}, {pLng:F5})"
                                    : (lbl.Contains('(') ? lbl : $"{lbl} ({pLat:F5}, {pLng:F5})");
                                pickupDisplay = formatted;
                                dropDisplay = formatted;
                            }
                        }
                    }
                    catch { }

                    var cardsRes = await _http.SendAsync(req);
                    if (cardsRes.IsSuccessStatusCode)
                    {
                        var cardsBody = await cardsRes.Content.ReadFromJsonAsync<ApiResponse<List<StudentIdCardDto>>>();
                        if (cardsBody?.Data != null)
                        {
                            foreach (var card in cardsBody.Data)
                            {
                                children.Add(new ChildProfileModel(
                                    StudentId: card.CardPreviewKey,
                                    FullName: card.StudentName,
                                    Grade: card.ClassSection,
                                    ClassSection: card.ClassSection,
                                    AdmissionNumber: card.AdmissionNumber,
                                    SchoolName: card.SchoolName,
                                    AvatarUrl: card.PhotoUrl ?? string.Empty,
                                    RfidCardUid: card.PublicBarcodeToken,
                                    IsRfidCardActive: card.IsActive,
                                    BusId: Guid.Empty,
                                    BusNumber: card.BusNumber,
                                    RouteName: $"{card.BusNumber} Route",
                                    PrimaryDriverName: card.BusNumber == "Bus 02" ? "Vikram Deshmukh" : "Ramesh Pawar",
                                    DriverPhoneNumber: card.BusNumber == "Bus 02" ? "+919822090002" : "+919822090001",
                                    DriverAvatarUrl: string.Empty,
                                    DriverRating: 4.9,
                                    MorningPickupStopName: pickupDisplay,
                                    MorningPickupTime: "07:45 AM",
                                    AfternoonDropOffStopName: dropDisplay,
                                    AfternoonDropOffTime: "03:30 PM",
                                    IsOnBus: false
                                ));
                            }
                        }
                    }

                    var session = new ParentSession(
                        ParentUserId: auth.User.Id,
                        SchoolId: auth.User.SchoolId ?? Guid.Parse("11111111-1111-1111-1111-111111111111"),
                        FullName: auth.User.FullName,
                        Email: auth.User.Email,
                        PhoneNumber: auth.User.PhoneNumber ?? email,
                        AccessToken: auth.AccessToken,
                        ExpiresAtUtc: auth.ExpiresAtUtc,
                        LinkedChildren: children);

                    _authState.SetSession(session);
                    if (savedPickup != null)
                        _authState.SetPickupLocation(savedPickup);
                    return session;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Live API login call failed; falling back to demo parent session.");
        }

        return await LoginWithPhoneAsync("+1 (555) 019-2834", "8421");
    }

    public async Task<ChildActiveTripModel?> GetChildActiveTripAsync(Guid studentId, string shift = "Morning")
    {
        var effectiveShift = string.IsNullOrWhiteSpace(shift) ? _authState.CurrentShift : shift;

        try
        {
            ApplyHeaders();
            var liveRes = await _http.GetFromJsonAsync<ApiResponse<ParentChildLiveTripDto>>(
                _endpoint.BuildUri($"/api/v1/parents/children/{studentId}/live-trip?shift={Uri.EscapeDataString(effectiveShift)}"));

            if (liveRes?.Data != null)
            {
                return MapLiveTripToModel(liveRes.Data);
            }

            var res = await _http.GetFromJsonAsync<ApiResponse<LatestBusLocationDto>>(
                _endpoint.BuildUri($"/api/v1/buses/{Guid.Parse("22222222-2222-2222-2222-222222222222")}/location"));
            if (res?.Data != null)
            {
                var loc = res.Data;
                return BuildActiveTrip(loc.Latitude, loc.Longitude, loc.SpeedKmh, loc.Heading, effectiveShift);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "API GetChildActiveTrip failed; using simulated telemetry.");
        }

        return BuildActiveTrip(18.520400m, 73.856700m, 28.5m, 45m, effectiveShift);
    }

    private ChildActiveTripModel MapLiveTripToModel(ParentChildLiveTripDto live)
    {
        var waypoints = live.Stops.Select((s, idx) => new TripWaypointModel(
            s.SequenceOrder,
            s.StopName,
            s.Latitude,
            s.Longitude,
            $"Stop #{s.SequenceOrder}",
            s.IsCompleted,
            s.IsCurrentNext,
            s.IsChildStop)).ToList();

        var totalStops = Math.Max(1, waypoints.Count);
        var completedCount = waypoints.Count(w => w.IsCompleted);
        var currentStopIdx = Math.Max(1, waypoints.FirstOrDefault(w => w.IsCurrentNext)?.SequenceOrder ?? completedCount + 1);
        var pct = (int)Math.Clamp(Math.Round((completedCount / (double)totalStops) * 100.0), 0, 100);
        var etaMins = live.EstimatedMinutesAway ?? Math.Max(2, (live.ChildStopSequence - currentStopIdx + 1) * 5);
        var etaClock = DateTimeOffset.Now.AddMinutes(etaMins).ToString("hh:mm tt");

        var boardingPhase = live.BoardingStatus switch
        {
            "BOARDED" => "OnboardTransit",
            "DROPPED_OFF" => "SafelyDelivered",
            _ => "BeforePickup"
        };

        var inOut = live.BoardingStatus switch
        {
            "BOARDED" => "IN (On-Bus • Live GPS)",
            "DROPPED_OFF" => "OUT (Safely Delivered)",
            _ => "WAITING AT STOP"
        };

        var pickupEta = live.DistanceToChildStopKm.HasValue
            ? $"{etaMins} mins ({live.DistanceToChildStopKm.Value:0.2} km • {etaClock})"
            : $"{etaMins} mins ({etaClock})";

        var busLat = live.BusLatitude ?? live.ChildStopLatitude;
        var busLng = live.BusLongitude ?? live.ChildStopLongitude;
        var hasLiveGps = live.BusLatitude.HasValue && live.BusLongitude.HasValue;
        var nextStop = waypoints.FirstOrDefault(w => w.IsCurrentNext)?.StopName ?? live.ChildStopName;

        return new ChildActiveTripModel(
            TripId: Guid.NewGuid(),
            SchoolId: _authState.CurrentSession?.SchoolId ?? Guid.Empty,
            BusId: _authState.ActiveChild?.BusId ?? Guid.Empty,
            BusNumber: live.BusNumber,
            RouteName: live.RouteName,
            DriverName: live.DriverName,
            DriverPhone: live.DriverPhone,
            DriverAvatarUrl: string.Empty,
            DriverRating: 4.9,
            CurrentLatitude: busLat,
            CurrentLongitude: busLng,
            SpeedKmh: live.SpeedKmh,
            HeadingDegrees: 0m,
            CurrentStreetLocation: hasLiveGps
                ? $"Live GPS ({busLat:F4}, {busLng:F4})"
                : $"Assigned Stop: {live.ChildStopName}",
            ApproachingStopName: nextStop,
            EstimatedArrivalTime: etaClock,
            MinutesRemaining: etaMins,
            CurrentStopIndex: currentStopIdx,
            TotalStops: totalStops,
            CompletionPercentage: pct,
            IsLive: hasLiveGps,
            WeatherStatus: live.IsStopOverrideActive && !string.IsNullOrWhiteSpace(live.OverrideNote)
                ? live.OverrideNote
                : "Fleet GPS Tracking Active",
            LastRfidBoardingInfo: $"{live.StudentName}: {live.BoardingStatus}",
            LastUpdated: live.BusLastUpdatedUtc ?? DateTimeOffset.UtcNow,
            Waypoints: waypoints,
            Shift: live.Shift,
            ChildBoardingPhase: boardingPhase,
            ChildInOutStatus: inOut,
            PickupStopEtaText: pickupEta,
            DestinationEtaText: etaClock,
            DestinationName: live.Shift.Equals("Morning", StringComparison.OrdinalIgnoreCase)
                ? "Springfield Public School"
                : live.ChildStopName,
            IsTripClosed: live.TripStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase),
            ClosedAt: null,
            SafeArrivalSummary: live.OverrideNote,
            ChildPickupStopName: live.ChildStopName);
    }

    private ChildActiveTripModel BuildActiveTrip(decimal lat, decimal lng, decimal speed, decimal heading, string shift)
    {
        var isMorning = shift.Equals("Morning", StringComparison.OrdinalIgnoreCase);
        var isClosed = _authState.IsTripClosed;
        var activeChild = _authState.ActiveChild;
        var childOnBus = activeChild?.IsOnBus ?? (!isClosed);

        List<TripWaypointModel> waypoints;
        string routeName;
        string destName;
        string approachingStop;
        string etaTime;
        int minsRemaining;
        int currentStopIndex;
        int totalStops;
        int completionPercent;
        string lastRfidInfo;
        string boardingPhase;
        string inOutStatus;
        string pickupStopEta;
        string destinationEta;

        if (isMorning)
        {
            routeName = "Morning Route A • Oakridge Bound (School)";
            destName = "Oakridge Elementary Campus";
            totalStops = 6;

            if (isClosed)
            {
                currentStopIndex = 6;
                completionPercent = 100;
                approachingStop = "Oakridge Elementary Campus (Arrived)";
                etaTime = "08:12 AM";
                minsRemaining = 0;
                boardingPhase = "SafelyDelivered";
                inOutStatus = "OUT (Safe Arrival at School)";
                pickupStopEta = "Completed at 07:42 AM";
                destinationEta = "Arrived safely at 08:12 AM";
                lastRfidInfo = "Safe Arrival Verified • Gate Tap at 08:12 AM";

                waypoints = new List<TripWaypointModel>
                {
                    new(1, "Oakridge & 5th Ave (Leo's Stop)", 37.7720m, -122.4220m, "07:42 AM", true, false, true),
                    new(2, "Oakridge Blvd & Pine St", 37.7735m, -122.4205m, "07:48 AM", true, false, false),
                    new(3, "Maple Crest Corner", 37.7749m, -122.4194m, "07:55 AM", true, false, false),
                    new(4, "Sunset Meadow Way", 37.7765m, -122.4178m, "08:02 AM", true, false, false),
                    new(5, "West River Gate", 37.7780m, -122.4160m, "08:05 AM", true, false, false),
                    new(6, "Oakridge Elementary Campus", 37.7795m, -122.4140m, "08:12 AM", true, true, false)
                };
            }
            else if (!childOnBus)
            {
                // Bus hasn't reached Leo's stop yet (Phase 1: Bus jar pickup point la nahi pohocli tar approx reaching time)
                currentStopIndex = 1;
                completionPercent = 15;
                approachingStop = "Oakridge & 5th Ave (Leo's Stop)";
                etaTime = "07:42 AM";
                minsRemaining = 7;
                boardingPhase = "BeforePickup";
                inOutStatus = "WAITING (At Pickup Stop)";
                pickupStopEta = "7 mins (07:42 AM)";
                destinationEta = "38 mins (08:15 AM)";
                lastRfidInfo = "Waiting for bus arrival at Oakridge & 5th Ave";

                waypoints = new List<TripWaypointModel>
                {
                    new(1, "Oakridge & 5th Ave (Leo's Stop)", 37.7720m, -122.4220m, "07:42 AM", false, true, true),
                    new(2, "Oakridge Blvd & Pine St", 37.7735m, -122.4205m, "07:48 AM", false, false, false),
                    new(3, "Maple Crest Corner", 37.7749m, -122.4194m, "07:55 AM", false, false, false),
                    new(4, "Sunset Meadow Way", 37.7765m, -122.4178m, "08:02 AM", false, false, false),
                    new(5, "West River Gate", 37.7780m, -122.4160m, "08:05 AM", false, false, false),
                    new(6, "Oakridge Elementary Campus", 37.7795m, -122.4140m, "08:15 AM", false, false, false)
                };
            }
            else
            {
                // Child has been picked up, bus is en route (Phase 2: pickup point varun nighali tar approx reaching time)
                currentStopIndex = 4;
                completionPercent = 65;
                approachingStop = "Sunset Meadow Way";
                etaTime = "08:05 AM";
                minsRemaining = 8;
                boardingPhase = "OnboardTransit";
                inOutStatus = "IN (On-Bus • Safe Transit)";
                pickupStopEta = "Picked up at 07:42 AM (Verified)";
                destinationEta = "18 mins (08:15 AM)";
                lastRfidInfo = "Tapped in at 07:42 AM (Oakridge & 5th Ave)";

                waypoints = new List<TripWaypointModel>
                {
                    new(1, "Oakridge & 5th Ave (Leo's Stop)", 37.7720m, -122.4220m, "07:42 AM", true, false, true),
                    new(2, "Oakridge Blvd & Pine St", 37.7735m, -122.4205m, "07:48 AM", true, false, false),
                    new(3, "Maple Crest Corner", 37.7749m, -122.4194m, "07:55 AM", true, false, false),
                    new(4, "Sunset Meadow Way", 37.7765m, -122.4178m, "08:02 AM", false, true, false),
                    new(5, "West River Gate", 37.7780m, -122.4160m, "08:05 AM", false, false, false),
                    new(6, "Oakridge Elementary Campus", 37.7795m, -122.4140m, "08:15 AM", false, false, false)
                };
            }
        }
        else
        {
            // Evening Shift (Returning from School - Yetana)
            routeName = "Evening Route B • Neighborhood Bound (Home)";
            destName = "Home Front Porch";
            totalStops = 6;

            if (isClosed)
            {
                currentStopIndex = 6;
                completionPercent = 100;
                approachingStop = "Home Front Porch (Arrived)";
                etaTime = "03:35 PM";
                minsRemaining = 0;
                boardingPhase = "SafelyDelivered";
                inOutStatus = "OUT (Deboarded at Home)";
                pickupStopEta = "Boarded at 03:02 PM";
                destinationEta = "Delivered safely at 03:35 PM";
                lastRfidInfo = "Safe Home Delivery • Parent Handover Confirmed";

                waypoints = new List<TripWaypointModel>
                {
                    new(1, "Oakridge Campus Gate (Departure)", 37.7795m, -122.4140m, "03:00 PM", true, false, false),
                    new(2, "West River Gate", 37.7780m, -122.4160m, "03:08 PM", true, false, false),
                    new(3, "Sunset Meadow Way", 37.7765m, -122.4178m, "03:15 PM", true, false, false),
                    new(4, "Maple Crest Corner", 37.7749m, -122.4194m, "03:22 PM", true, false, false),
                    new(5, "Oakridge Blvd & Pine St", 37.7735m, -122.4205m, "03:28 PM", true, false, false),
                    new(6, "Home Front Porch (Leo's Drop)", 37.7720m, -122.4220m, "03:35 PM", true, true, true)
                };
            }
            else if (!childOnBus)
            {
                // Child waiting at school for boarding
                currentStopIndex = 1;
                completionPercent = 10;
                approachingStop = "Oakridge Campus Gate (Boarding)";
                etaTime = "03:00 PM";
                minsRemaining = 5;
                boardingPhase = "BeforePickup";
                inOutStatus = "WAITING (At School Gate)";
                pickupStopEta = "Boarding starts in 5 mins (03:00 PM)";
                destinationEta = "40 mins (03:35 PM)";
                lastRfidInfo = "Waiting for afternoon boarding at Campus Gate";

                waypoints = new List<TripWaypointModel>
                {
                    new(1, "Oakridge Campus Gate (Departure)", 37.7795m, -122.4140m, "03:00 PM", false, true, false),
                    new(2, "West River Gate", 37.7780m, -122.4160m, "03:08 PM", false, false, false),
                    new(3, "Sunset Meadow Way", 37.7765m, -122.4178m, "03:15 PM", false, false, false),
                    new(4, "Maple Crest Corner", 37.7749m, -122.4194m, "03:22 PM", false, false, false),
                    new(5, "Oakridge Blvd & Pine St", 37.7735m, -122.4205m, "03:28 PM", false, false, false),
                    new(6, "Home Front Porch (Leo's Drop)", 37.7720m, -122.4220m, "03:35 PM", false, false, true)
                };
            }
            else
            {
                // Child boarded evening bus, heading home (Dual-phase ETA: reaching home)
                currentStopIndex = 4;
                completionPercent = 60;
                approachingStop = "Maple Crest Corner";
                etaTime = "03:22 PM";
                minsRemaining = 12;
                boardingPhase = "OnboardTransit";
                inOutStatus = "IN (On-Bus • Homeward Bound)";
                pickupStopEta = "Departed School at 03:02 PM";
                destinationEta = "13 mins (03:35 PM)";
                lastRfidInfo = "Afternoon Boarding Scanned at 03:02 PM";

                waypoints = new List<TripWaypointModel>
                {
                    new(1, "Oakridge Campus Gate (Departure)", 37.7795m, -122.4140m, "03:00 PM", true, false, false),
                    new(2, "West River Gate", 37.7780m, -122.4160m, "03:08 PM", true, false, false),
                    new(3, "Sunset Meadow Way", 37.7765m, -122.4178m, "03:15 PM", true, false, false),
                    new(4, "Maple Crest Corner", 37.7749m, -122.4194m, "03:22 PM", false, true, false),
                    new(5, "Oakridge Blvd & Pine St", 37.7735m, -122.4205m, "03:28 PM", false, false, false),
                    new(6, "Home Front Porch (Leo's Drop)", 37.7720m, -122.4220m, "03:35 PM", false, false, true)
                };
            }
        }

        var safeSummary = isClosed
            ? (isMorning
                ? $"{activeChild?.FullName ?? "Leo"} safely arrived at Oakridge Elementary Campus at 08:12 AM. Verified by RFID Gate Tap. Morning trip closed."
                : $"{activeChild?.FullName ?? "Leo"} safely reached Home Front Porch at 03:35 PM. Deboarded bus #14. Evening trip closed.")
            : null;

        return new ChildActiveTripModel(
            TripId: Guid.Parse("33333333-3333-3333-3333-333333333333"),
            SchoolId: Guid.Parse("11111111-1111-1111-1111-111111111111"),
            BusId: Guid.Parse("22222222-2222-2222-2222-222222222222"),
            BusNumber: "Bus #14",
            RouteName: routeName,
            DriverName: "Robert Jenkins",
            DriverPhone: "+1 (555) 329-8472",
            DriverAvatarUrl: "https://lh3.googleusercontent.com/aida-public/AB6AXuAFrPPwe8Q228TD2qqumI7mbdRj2huhzXJ4IIeNLkiVyNwREAD3fXB8WR9UWI-f8oqn-DfnM14NsLr_fA8gCMOJ7DyskjIurGpVIpCCrZMohsoTpDMxaSHZuKEm3D4xBsoHZz1e8tkLGYnm8lCsOnMbHDKIngoN98ofTTAb1SYpTPusgVlhuXGmx9FQ0fUtpb6TsaDZGIjALJusVxxi2cofTOGO4YO2J4TES6BjmVM",
            DriverRating: 4.9,
            CurrentLatitude: lat,
            CurrentLongitude: lng,
            SpeedKmh: isClosed ? 0 : speed,
            HeadingDegrees: heading,
            CurrentStreetLocation: isClosed ? destName : (isMorning ? "Maple Crest Corner near Elm St" : "West River Pkwy near Maple"),
            ApproachingStopName: approachingStop,
            EstimatedArrivalTime: etaTime,
            MinutesRemaining: minsRemaining,
            CurrentStopIndex: currentStopIndex,
            TotalStops: totalStops,
            CompletionPercentage: completionPercent,
            IsLive: !isClosed,
            WeatherStatus: "Clear 68°F",
            LastRfidBoardingInfo: lastRfidInfo,
            LastUpdated: DateTimeOffset.UtcNow,
            Waypoints: waypoints,
            Shift: shift,
            ChildBoardingPhase: boardingPhase,
            ChildInOutStatus: inOutStatus,
            PickupStopEtaText: pickupStopEta,
            DestinationEtaText: destinationEta,
            DestinationName: destName,
            IsTripClosed: isClosed,
            ClosedAt: _authState.ClosedAt,
            SafeArrivalSummary: safeSummary
        );
    }

    public async Task<List<RfidTransitLogModel>> GetChildRfidLogsAsync(Guid studentId, DateTime date)
    {
        await Task.Delay(50);

        var today = DateTimeOffset.UtcNow.Date;
        return new List<RfidTransitLogModel>
        {
            new(
                Guid.NewGuid(),
                new DateTimeOffset(today.Year, today.Month, today.Day, 7, 42, 0, TimeSpan.Zero),
                "07:42 AM",
                "Boarded Bus #14",
                "Oakridge & 5th Ave • Stop 1",
                "Boarding",
                "Bus #14",
                "Robert Jenkins",
                true,
                "https://lh3.googleusercontent.com/aida-public/AB6AXuBMWwFRkXo0XUcxllkBsKX_Qzc2hG1T0WdCWidGDJryI7xwRivgTym3aCxq0O6KjerTLbTTaSbBJ0POcUe9MFxFKTbXNr3LeYyQFCHVzL-dOVfCXnHpBsrOujSJk2h7xTXcv378Td40PcJdvLenUQ4cGud6JN6zLx-pZnTlzM6aCdUJMCrfhKc3McmgJQAb08dPnR52RNt_tg31BawhU2xb2zQT6MWTIDZoXh0ViGU",
                "Bus RFID Reader Ingested • Status: Verified OK"
            ),
            new(
                Guid.NewGuid(),
                new DateTimeOffset(today.Year, today.Month, today.Day, 7, 52, 0, TimeSpan.Zero),
                "07:52 AM",
                "Transit Gateway RFID Receiver",
                "Oakridge Blvd Transit Checkpoint",
                "EnRouteCheckpoint",
                "Bus #14",
                "Robert Jenkins",
                true,
                null,
                "Seatbelt & RFID telemetry active in-transit"
            ),
            new(
                Guid.NewGuid(),
                new DateTimeOffset(today.Year, today.Month, today.Day, 8, 5, 0, TimeSpan.Zero),
                "08:05 AM",
                "School Arrival & Gate Tap",
                "Oakridge West Turnstile #2",
                "SchoolGate",
                "Bus #14",
                "School Gate Staff",
                true,
                null,
                "Morning arrival logged • Safe on campus"
            )
        };
    }

    public async Task<bool> ReportAbsenceAsync(AbsenceReportRequest request)
    {
        await Task.Delay(100);
        _logger.LogInformation("Absence reported for Student {StudentId} on {Date:yyyy-MM-dd}: {Reason} - {Details}",
            request.StudentId, request.Date, request.Reason, request.Details);
        return true;
    }

    public async Task<ParentSafetySettings> GetSafetySettingsAsync(Guid studentId)
    {
        await Task.Delay(30);
        return new ParentSafetySettings();
    }

    public async Task<bool> SaveSafetySettingsAsync(Guid studentId, ParentSafetySettings settings)
    {
        await Task.Delay(50);
        _logger.LogInformation("Saved safety settings for student {StudentId}", studentId);
        return true;
    }

    public async Task<List<ParentNotificationModel>> GetNotificationsAsync()
    {
        try
        {
            ApplyHeaders();
            var res = await _http.GetFromJsonAsync<ApiResponse<List<ParentNotificationItemDto>>>(_endpoint.BuildUri("/api/v1/parents/notifications"));
            if (res?.Data != null)
            {
                return res.Data.Select(n => new ParentNotificationModel(
                    n.Id,
                    n.Title,
                    n.Message,
                    n.OccurredAtUtc,
                    n.EventType == "DROPPING" ? "General" : "Boarding",
                    n.IsRead,
                    n.StudentName)).ToList();
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "API GetNotifications failed; returning demo fallback notifications.");
        }

        return new List<ParentNotificationModel>
        {
            new(Guid.NewGuid(), "Leo Boarded Bus #14", "Leo scanned his RFID card at Oakridge & 5th Ave at 07:42 AM. Bus #14 is on schedule.", DateTimeOffset.UtcNow.AddMinutes(-20), "Boarding", false, "Leo Martinez"),
            new(Guid.NewGuid(), "Traffic Cleared", "Morning traffic cleared on Pine St corridor. ETA updated to 08:05 AM.", DateTimeOffset.UtcNow.AddMinutes(-12), "RouteAlert", false, "Leo Martinez"),
            new(Guid.NewGuid(), "Safe Arrival Streak", "Leo has reached a 5-day on-time transit streak!", DateTimeOffset.UtcNow.AddHours(-24), "General", true, "Leo Martinez"),
            new(Guid.NewGuid(), "Spring Schedule Notice", "Daylight savings transit timings take effect next Monday.", DateTimeOffset.UtcNow.AddDays(-2), "General", true, "All Students")
        };
    }

    public async Task<bool> MarkNotificationReadAsync(Guid notificationId)
    {
        try
        {
            ApplyHeaders();
            var res = await _http.PostAsync(_endpoint.BuildUri($"/api/v1/parents/notifications/{notificationId}/read"), null);
            if (res.IsSuccessStatusCode) return true;
        }
        catch { }
        return true;
    }

    public async Task<bool> TriggerEmergencyAlertAsync(Guid studentId, string reason)
    {
        await Task.Delay(100);
        _logger.LogWarning("EMERGENCY SOS ALERT triggered by parent for Student {StudentId}: {Reason}", studentId, reason);
        return true;
    }

    public async Task<List<AuthorizedGuardianModel>> GetAuthorizedGuardiansAsync(Guid studentId)
    {
        await Task.Delay(30);
        return new List<AuthorizedGuardianModel>
        {
            new(
                Guid.NewGuid(),
                "Sarah Martinez",
                "Mother (Primary)",
                "+1 (555) 019-2834",
                "https://lh3.googleusercontent.com/aida-public/AB6AXuDHDGGSb8ANzaCZHCqofS-D-q4PgE7LT1WDcNKEqXolmjZqzx7dVVsLOLj85ClQIyilXqCh1xf1tJkV8gKAjJl1_u4HtkDaiDkJLDGFcZWLsXzPvZwzKer8q8QksP-Qtn77MSo-jbMHx3Rv4Hei7m60y6xO321AHTZVm3-QFuxk0U03SJKd2ZlyuyTxQXYbOWTRwgEwJQBdCNMqwEJ0qxUON7pENAhrXVPYmVOgXRA",
                true,
                true
            ),
            new(
                Guid.NewGuid(),
                "David Martinez",
                "Father",
                "+1 (555) 019-2835",
                "https://lh3.googleusercontent.com/aida-public/AB6AXuAc8EXRAgYThWGqeZWKiHwwSZsJZuWwfV56NAihw8hVfP_WmudWpC73Nj-E49HFiBFuaufBTuw3SXfaTPSnGdqCsFx7oPOnEUoXWOGI6Cn7lzuCcz1Crr2ptaIEDQbTFLBMLTv-adVc7-tzVHszItCEf-qJjwr__afL4eBnaUgh9l7FbtFP9cMJu2OTcKRR4daweXL8hOUCdhDavt1YCk4DPKzXiG8Ubvg8CHmcgFs",
                false,
                true
            ),
            new(
                Guid.NewGuid(),
                "Elena Martinez",
                "Grandmother",
                "+1 (555) 019-2839",
                "https://lh3.googleusercontent.com/aida-public/AB6AXuDpLlyM0Broza9BqnBbgTBAhdP3Au4u0jnjcOLNGAdsbzyys417O6aUyWehYNuaZRB1Mw9wTMP6v4ayUVn7a7HCb5CzC1tZ-FIX8_ogG6eud--sgGqXEm9Czvb6keRmAvRFhCGJX7n6Haf8n8QYIVKOHMVDVeLxhflWT1wURn1ztnBhIQlcS23F9GdrI1EL9ckoZScqDdjZK3zPdY_hFHH0KgsDnxmc0xc7si-9LnQ",
                false,
                true
            )
        };
    }

    public async Task<bool> CloseParentTripAsync(Guid studentId)
    {
        await Task.Delay(50);
        _authState.CompleteTrip();
        return true;
    }

    public async Task<bool> ToggleSimulationChildBoardingStateAsync(Guid studentId, string nextState)
    {
        await Task.Delay(30);
        var isOnBus = nextState.Equals("OnboardTransit", StringComparison.OrdinalIgnoreCase);
        var inOut = nextState switch
        {
            "BeforePickup" => "WAITING (At Pickup Stop)",
            "OnboardTransit" => "IN (On-Bus • Safe Transit)",
            "SafelyDelivered" => "OUT (Safely Deboarded)",
            _ => "IN (On-Bus)"
        };
        _authState.UpdateActiveChildStatus(inOut, isOnBus);
        return true;
    }

    public async Task<List<StudentIdCardDto>> GetChildrenIdCardsAsync()
    {
        try
        {
            ApplyHeaders();
            var res = await _http.GetFromJsonAsync<ApiResponse<List<StudentIdCardDto>>>(_endpoint.BuildUri("/api/v1/parents/children/id-cards"));
            if (res?.Data != null && res.Data.Count > 0)
                return res.Data;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "API GetChildrenIdCards failed; falling back to local profile card.");
        }

        var list = new List<StudentIdCardDto>();
        foreach (var child in _authState.LinkedChildren)
        {
            list.Add(new StudentIdCardDto(
                CardPreviewKey: child.StudentId,
                SchoolName: child.SchoolName,
                SchoolCode: "SPRINGFIELD",
                StudentName: child.FullName,
                AdmissionNumber: child.AdmissionNumber,
                RollNumber: null,
                ClassSection: child.ClassSection,
                ParentName: _authState.CurrentSession?.FullName ?? "Parent",
                ParentPhone: _authState.CurrentSession?.PhoneNumber ?? string.Empty,
                EmergencyContactPhone: null,
                BusNumber: child.BusNumber,
                BusRegistrationNumber: child.BusNumber == "Bus 02" ? "MH12ST0202" : "MH12ST0101",
                PhotoUrl: child.AvatarUrl,
                PublicBarcodeToken: child.RfidCardUid,
                BarcodeFormat: "CODE_128",
                TokenIssuedAtUtc: DateTimeOffset.UtcNow,
                TokenExpiresAtUtc: DateTimeOffset.UtcNow.AddYears(2),
                IsActive: child.IsRfidCardActive));
        }
        return list;
    }

    public async Task<List<SchoolBusStopOptionDto>> GetStopOptionsAsync()
    {
        try
        {
            ApplyHeaders();
            var res = await _http.GetFromJsonAsync<ApiResponse<List<SchoolBusStopOptionDto>>>(_endpoint.BuildUri("/api/v1/parents/stop-options"));
            if (res?.Data != null)
                return res.Data;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "GetStopOptionsAsync failed.");
        }

        return new List<SchoolBusStopOptionDto>();
    }

    public async Task<ParentStopChangeResponseDto?> ChangeStudentStopAsync(Guid studentId, ParentStopChangeRequest request)
    {
        try
        {
            ApplyHeaders();
            var res = await _http.PostAsJsonAsync(_endpoint.BuildUri($"/api/v1/parents/children/{studentId}/change-stop"), request);
            if (res.IsSuccessStatusCode)
            {
                var body = await res.Content.ReadFromJsonAsync<ApiResponse<ParentStopChangeResponseDto>>();
                return body?.Data;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "ChangeStudentStopAsync failed for {StudentId}", studentId);
        }

        return null;
    }

    public async Task<ParentPickupLocationDto?> GetPickupLocationAsync()
    {
        try
        {
            ApplyHeaders();
            var res = await _http.GetFromJsonAsync<ApiResponse<ParentPickupLocationDto>>(
                _endpoint.BuildUri("/api/v1/parents/pickup-location"));
            if (res?.Data != null)
            {
                _authState.SetPickupLocation(res.Data);
            }
            return res?.Data;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "GetPickupLocationAsync failed.");
            return null;
        }
    }

    public async Task<ParentPickupLocationDto?> UpdatePickupLocationAsync(UpdateParentPickupLocationRequest request)
    {
        try
        {
            ApplyHeaders();
            var res = await _http.PutAsJsonAsync(
                _endpoint.BuildUri("/api/v1/parents/pickup-location"),
                request);
            if (res.IsSuccessStatusCode)
            {
                var body = await res.Content.ReadFromJsonAsync<ApiResponse<ParentPickupLocationDto>>();
                if (body?.Data != null)
                {
                    _authState.SetPickupLocation(body.Data);
                }
                return body?.Data;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "UpdatePickupLocationAsync failed.");
        }

        return null;
    }
}
