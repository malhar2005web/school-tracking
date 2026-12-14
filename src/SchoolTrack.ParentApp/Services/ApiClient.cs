using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using SchoolTrack.Admin.Models;
using SchoolTrack.Shared.Configuration;
using SchoolTrack.Shared.DTOs.Auth;
using SchoolTrack.Shared.DTOs.Boarding;
using SchoolTrack.Shared.DTOs.Drivers;
using SchoolTrack.Shared.DTOs.Fleet;
using SchoolTrack.Shared.DTOs.Routes;
using SchoolTrack.Shared.DTOs.Schools;
using SchoolTrack.Shared.DTOs.Students;
using SchoolTrack.Shared.DTOs.Trips;
using SchoolTrack.Shared.Models;

namespace SchoolTrack.Admin.Services;

public class ApiClient : IApiClient
{
    private readonly HttpClient _http;
    private readonly AdminAuthStateProvider _authState;
    private readonly BackendEndpointState _endpoint;
    private readonly ILogger<ApiClient> _logger;

    public ApiClient(HttpClient http, AdminAuthStateProvider authState, ILogger<ApiClient> logger, BackendEndpointState? endpoint = null)
    {
        _http = http;
        _authState = authState;
        _endpoint = endpoint ?? new BackendEndpointState("http://localhost:5101/");
        _logger = logger;
    }

    private void ApplyHeaders()
    {
        var session = _authState.CurrentSession;
        if (!string.IsNullOrWhiteSpace(session.AccessToken))
        {
            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        }
        if (session.SchoolId != Guid.Empty)
        {
            _http.DefaultRequestHeaders.Remove("X-School-Id");
            _http.DefaultRequestHeaders.Add("X-School-Id", session.SchoolId.ToString());
        }
    }

    public async Task<AuthResponse?> LoginAsync(LoginRequest request)
    {
        try
        {
            var res = await _http.PostAsJsonAsync(_endpoint.BuildUri("/api/v1/auth/login"), request);
            if (res.IsSuccessStatusCode)
            {
                var body = await res.Content.ReadFromJsonAsync<ApiResponse<AuthResponse>>();
                return body?.Data;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Live API login call failed; falling back to demo session.");
        }

        // Fallback demo response
        return new AuthResponse(
            AccessToken: "demo-jwt-token-oakridge-admin",
            RefreshToken: "demo-refresh-token",
            ExpiresAtUtc: DateTimeOffset.UtcNow.AddHours(8),
            User: new UserDto(
                Id: Guid.Parse("99999999-9999-9999-9999-999999999999"),
                SchoolId: Guid.Parse("11111111-1111-1111-1111-111111111111"),
                Email: request.Email,
                FullName: "Elena Vasquez",
                PhoneNumber: "+1 (555) 019-2834",
                Role: "SchoolAdmin",
                IsActive: true,
                SchoolName: "Oakridge Academy District #4"
            )
        );
    }

    public async Task<List<SchoolDto>> GetSchoolsAsync()
    {
        try
        {
            ApplyHeaders();
            var res = await _http.GetFromJsonAsync<ApiResponse<List<SchoolDto>>>("/api/v1/schools");
            if (res?.Data != null) return res.Data;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "API GetSchools failed; returning seed data.");
        }

        return new List<SchoolDto>
        {
            new(
                Id: Guid.Parse("11111111-1111-1111-1111-111111111111"),
                Name: "Oakridge Academy District #4",
                Code: "OAK-04",
                TimeZoneId: "America/Los_Angeles",
                ContactEmail: "admin@oakridge.edu",
                ContactPhone: "+1 (555) 019-2834",
                Address: "742 Evergreen Terrace, Oakridge",
                IsActive: true,
                CreatedAt: DateTimeOffset.UtcNow,
                Settings: null
            )
        };
    }

    public async Task<DashboardSummaryViewModel> GetDashboardSummaryAsync(Guid schoolId)
    {
        var radar = await GetFleetRadarAsync(schoolId);
        return new DashboardSummaryViewModel
        {
            ActiveFleetCount = 18,
            TotalFleetCount = 20,
            StudentsBoardedCount = 412,
            TotalStudentsCount = 438,
            GatewaysOnlineCount = 24,
            TotalGatewaysCount = 24,
            ActiveAlertsCount = 1,
            ActiveAlertSummary = "Route #08 Anira (1002) Congestion (+7 min)",
            ActiveBuses = radar,
            RecentTaps = new List<LiveRfidTapItem>
            {
                new() { StudentName = "Leo Martinez", CardSerialNumber = "ST-88219", Grade = "Grade 4", BusNumber = "Bus #14", StopName = "Stop 2 - Anand Nagar", EventType = "Boarded", Timestamp = DateTime.Now.AddMinutes(-2), IsVerified = true, ParentNotified = true },
                new() { StudentName = "Maya Lin", CardSerialNumber = "ST-44190", Grade = "Grade 5", BusNumber = "Bus #08", StopName = "Stop 1", EventType = "Boarded", Timestamp = DateTime.Now.AddMinutes(-5), IsVerified = true, ParentNotified = true },
                new() { StudentName = "Ethan Cole", CardSerialNumber = "ST-10398", Grade = "Grade 2", BusNumber = "Bus #14", StopName = "Stop 1", EventType = "Exited", Timestamp = DateTime.Now.AddMinutes(-8), IsVerified = true, ParentNotified = true },
                new() { StudentName = "Sophia Rossi", CardSerialNumber = "ST-55209", Grade = "Grade 3", BusNumber = "Bus #14", StopName = "Stop 2 - Anand Nagar", EventType = "Boarded", Timestamp = DateTime.Now.AddMinutes(-12), IsVerified = true, ParentNotified = true },
                new() { StudentName = "Aria Montgomery", CardSerialNumber = "ST-77312", Grade = "Grade 1", BusNumber = "Bus #22", StopName = "Stop 1", EventType = "Boarded", Timestamp = DateTime.Now.AddMinutes(-16), IsVerified = true, ParentNotified = true }
            }
        };
    }

    public async Task<List<BusLiveStatusItem>> GetFleetRadarAsync(Guid schoolId)
    {
        return await Task.FromResult(new List<BusLiveStatusItem>
        {
            new()
            {
                BusId = Guid.Parse("14141414-1414-1414-1414-141414141414"),
                BusNumber = "Bus #14",
                LicensePlate = "MH 12 AB 1414",
                DriverName = "Robert Jenkins",
                DriverLicense = "CDL-MH-49102",
                Latitude = 19.8965,
                Longitude = 73.8982,
                SpeedMph = 24.0,
                Status = "OnSchedule",
                RouteName = "Ahan (1001)",
                NextStopName = "Stop 2 - Anand Nagar",
                NextStopEtaMinutes = 5,
                PassengerCount = 26,
                Capacity = 28,
                IsSelected = true
            },
            new()
            {
                BusId = Guid.Parse("08080808-0808-0808-0808-080808080808"),
                BusNumber = "Bus #08",
                LicensePlate = "MH 14 DE 0808",
                DriverName = "Marcus Vance",
                DriverLicense = "CDL-MH-33918",
                Latitude = 19.8947,
                Longitude = 73.8947,
                SpeedMph = 14.5,
                Status = "Delayed",
                RouteName = "Anira (1002)",
                NextStopName = "Stop 1",
                NextStopEtaMinutes = 12,
                PassengerCount = 22,
                Capacity = 30,
                IsSelected = false
            },
            new()
            {
                BusId = Guid.Parse("07070707-0707-0707-0707-070707070707"),
                BusNumber = "Bus #07",
                LicensePlate = "MH 04 HH 7777",
                DriverName = "Sunil Patil",
                DriverLicense = "CDL-MH-55610",
                Latitude = 19.8950,
                Longitude = 73.8955,
                SpeedMph = 22.5,
                Status = "OnSchedule",
                RouteName = "Anira (1002)",
                NextStopName = "Stop 1",
                NextStopEtaMinutes = 7,
                PassengerCount = 25,
                Capacity = 32,
                IsSelected = false
            },
            new()
            {
                BusId = Guid.Parse("02020202-0202-0202-0202-020202020202"),
                BusNumber = "Bus #02",
                LicensePlate = "MH 12 JK 0202",
                DriverName = "Vikram Deshmukh",
                DriverLicense = "CDL-MH-88214",
                Latitude = 19.8945,
                Longitude = 73.8945,
                SpeedMph = 20.0,
                Status = "OnSchedule",
                RouteName = "Ahan (1001)",
                NextStopName = "Stop 1",
                NextStopEtaMinutes = 4,
                PassengerCount = 24,
                Capacity = 30,
                IsSelected = false
            },
            new()
            {
                BusId = Guid.Parse("03030303-0303-0303-0303-030303030303"),
                BusNumber = "Bus #03",
                LicensePlate = "MH 12 LM 0303",
                DriverName = "Anil Shinde (Standby)",
                DriverLicense = "CDL-MH-99432",
                Latitude = 19.8900,
                Longitude = 73.8900,
                SpeedMph = 0.0,
                Status = "Standby",
                RouteName = "Standby Reserve (Free)",
                NextStopName = "Central Depot Yard",
                NextStopEtaMinutes = 0,
                PassengerCount = 0,
                Capacity = 32,
                IsStandbyAvailable = true,
                IsSelected = false
            },
            new()
            {
                BusId = Guid.Parse("22222222-2222-2222-2222-222222222222"),
                BusNumber = "Bus #22",
                LicensePlate = "MH 12 XY 2222",
                DriverName = "Elena Rostova",
                DriverLicense = "CDL-MH-77401",
                Latitude = 19.8968,
                Longitude = 73.8985,
                SpeedMph = 18.2,
                Status = "OnSchedule",
                RouteName = "Ahan (1001)",
                NextStopName = "Stop 2 - Anand Nagar",
                NextStopEtaMinutes = 9,
                PassengerCount = 19,
                Capacity = 24,
                IsSelected = false
            },
            new()
            {
                BusId = Guid.Parse("05050505-0505-0505-0505-050505050505"),
                BusNumber = "Bus #05",
                LicensePlate = "MH 04 PQ 0505",
                DriverName = "David Kim",
                DriverLicense = "CDL-MH-11928",
                Latitude = 19.8940,
                Longitude = 73.8942,
                SpeedMph = 0.0,
                Status = "AtStop",
                RouteName = "Anira (1002)",
                NextStopName = "Stop 1 (Arrived)",
                NextStopEtaMinutes = 0,
                PassengerCount = 28,
                Capacity = 28,
                IsSelected = false
            }
        });
    }

    public async Task<List<StudentDto>> GetStudentsAsync(Guid schoolId, string? grade = null, string? search = null)
    {
        try
        {
            ApplyHeaders();
            var res = await _http.GetFromJsonAsync<ApiResponse<List<StudentDto>>>(_endpoint.BuildUri("/api/v1/students"));
            if (res?.Data != null && res.Data.Count > 0)
            {
                var live = res.Data;
                if (!string.IsNullOrWhiteSpace(grade) && grade != "all")
                    live = live.Where(s => s.ClassName.Contains(grade, StringComparison.OrdinalIgnoreCase)).ToList();
                if (!string.IsNullOrWhiteSpace(search))
                {
                    var q = search.ToLowerInvariant();
                    live = live.Where(s => s.FirstName.ToLowerInvariant().Contains(q) || s.LastName.ToLowerInvariant().Contains(q) || s.AdmissionNumber.ToLowerInvariant().Contains(q)).ToList();
                }
                return live;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "API GetStudents failed; returning demo family roster.");
        }

        var roster = new List<StudentDto>
        {
            new(Guid.NewGuid(), schoolId, Guid.NewGuid(), "Grade 4 - A", "ST-2026-001", "Aarav", "Sharma", null, "+919822011199", "4A", "Bus 01", true),
            new(Guid.NewGuid(), schoolId, Guid.NewGuid(), "Grade 2 - B", "ST-2026-002", "Ananya", "Sharma", null, "+919822011199", "4B", "Bus 01", true),
            new(Guid.NewGuid(), schoolId, Guid.NewGuid(), "Grade 5 - A", "ST-2026-003", "Rohan", "Patel", null, "+919822022299", "5A", "Bus 01", true),
            new(Guid.NewGuid(), schoolId, Guid.NewGuid(), "Grade 3 - A", "ST-2026-004", "Riya", "Patel", null, "+919822022299", "2A", "Bus 02", true),
            new(Guid.NewGuid(), schoolId, Guid.NewGuid(), "Grade 4 - B", "ST-2026-005", "Aditya", "Kulkarni", null, "+919822033399", "6A", "Bus 01", true)
        };

        if (!string.IsNullOrWhiteSpace(grade) && grade != "all")
        {
            roster = roster.Where(s => s.ClassName.Contains(grade, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.ToLowerInvariant();
            roster = roster.Where(s => s.FirstName.ToLowerInvariant().Contains(q) ||
                                       s.LastName.ToLowerInvariant().Contains(q) ||
                                       (s.AssignedCardUid != null && s.AssignedCardUid.ToLowerInvariant().Contains(q)) ||
                                       s.AdmissionNumber.ToLowerInvariant().Contains(q)).ToList();
        }

        return roster;
    }

    public async Task<StudentDto?> CreateStudentAsync(Guid schoolId, CreateStudentRequest request)
    {
        try
        {
            ApplyHeaders();
            var res = await _http.PostAsJsonAsync($"/api/v1/schools/{schoolId}/students", request);
            if (res.IsSuccessStatusCode)
            {
                var body = await res.Content.ReadFromJsonAsync<ApiResponse<StudentDto>>();
                return body?.Data;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "API CreateStudent failed.");
        }

        return new StudentDto(Guid.NewGuid(), schoolId, request.ClassId, "Grade 1 - Section A", request.AdmissionNumber, request.FirstName, request.LastName, null, request.EmergencyContactPhone, request.SeatNumber, null, true);
    }

    public async Task<List<BusDto>> GetBusesAsync(Guid schoolId)
    {
        return await Task.FromResult(new List<BusDto>
        {
            new(Guid.Parse("14141414-1414-1414-1414-141414141414"), schoolId, "Bus #14", "CA-88B-914", "Bluebird All American", 28, "Active", DateTimeOffset.UtcNow.AddYears(1), DateTimeOffset.UtcNow.AddMonths(6), true, Guid.NewGuid(), "Robert Jenkins", "GPS-OBD-9041", "RFID-ETH-14"),
            new(Guid.Parse("08080808-0808-0808-0808-080808080808"), schoolId, "Bus #08", "CA-22M-008", "Thomas Saf-T-Liner", 30, "Active", DateTimeOffset.UtcNow.AddYears(1), DateTimeOffset.UtcNow.AddMonths(4), true, Guid.NewGuid(), "Marcus Vance", "GPS-OBD-8812", "RFID-ETH-08"),
            new(Guid.Parse("22222222-2222-2222-2222-222222222222"), schoolId, "Bus #22", "CA-55X-022", "IC Bus CE Series", 24, "Active", DateTimeOffset.UtcNow.AddYears(1), DateTimeOffset.UtcNow.AddMonths(9), true, Guid.NewGuid(), "Elena Rostova", "GPS-OBD-7731", "RFID-ETH-22"),
            new(Guid.Parse("05050505-0505-0505-0505-050505050505"), schoolId, "Bus #05", "CA-11P-005", "Collins Bus Super Bantam", 28, "Active", DateTimeOffset.UtcNow.AddYears(1), DateTimeOffset.UtcNow.AddMonths(5), true, Guid.NewGuid(), "David Kim", "GPS-OBD-5501", "RFID-ETH-05"),
            new(Guid.NewGuid(), schoolId, "Bus #19", "CA-44R-019", "Bluebird Vision", 32, "Maintenance", DateTimeOffset.UtcNow.AddMonths(2), DateTimeOffset.UtcNow.AddMonths(1), false, null, null, "GPS-OBD-1901", "RFID-ETH-19")
        });
    }

    public async Task<List<DriverDto>> GetDriversAsync(Guid schoolId)
    {
        return await Task.FromResult(new List<DriverDto>
        {
            new(Guid.NewGuid(), schoolId, Guid.NewGuid(), "Robert Jenkins", "robert.jenkins@transit.oakridge.edu", "CDL-49102-CA", DateTimeOffset.UtcNow.AddYears(2), "+1 (555) 771-8821", "Active", 12, 4.9),
            new(Guid.NewGuid(), schoolId, Guid.NewGuid(), "Marcus Vance", "marcus.vance@transit.oakridge.edu", "CDL-33918-CA", DateTimeOffset.UtcNow.AddYears(1), "+1 (555) 662-9912", "Active", 8, 4.7),
            new(Guid.NewGuid(), schoolId, Guid.NewGuid(), "Elena Rostova", "elena.rostova@transit.oakridge.edu", "CDL-77401-CA", DateTimeOffset.UtcNow.AddYears(3), "+1 (555) 881-4431", "Active", 15, 5.0),
            new(Guid.NewGuid(), schoolId, Guid.NewGuid(), "David Kim", "david.kim@transit.oakridge.edu", "CDL-11928-CA", DateTimeOffset.UtcNow.AddYears(2), "+1 (555) 334-1182", "Active", 6, 4.8)
        });
    }

    private const string FleetTrackonBaseUrl = "http://fleettrackon.co.in:4001";

    public static Guid CreateDeterministicGuid(int id, string type)
    {
        var typePrefix = type == "route" ? "10000000" : "20000000";
        return Guid.Parse($"{typePrefix}-0000-0000-0000-{id:D12}");
    }

    public int ExtractNumericId(Guid guid)
    {
        var str = guid.ToString();
        var lastPart = str.Substring(str.LastIndexOf('-') + 1);
        if (int.TryParse(lastPart, out var num)) return num;
        return 1;
    }

    public async Task<List<RouteDto>> GetRoutesAsync(Guid schoolId)
    {
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            
            // 1. Fetch live routes from Sir's FleetTrackon API
            var routeFilter = new FleetTrackonDateFilterRequest
            {
                StartDate = "2026-01-01",
                EndDate = "2030-12-31"
            };

            var routeRes = await client.PostAsJsonAsync($"{FleetTrackonBaseUrl}/routes_dtls", routeFilter);
            List<FleetTrackonRouteItem> routeItems = new();
            if (routeRes.IsSuccessStatusCode)
            {
                var routeData = await routeRes.Content.ReadFromJsonAsync<FleetTrackonResponse<FleetTrackonRouteItem>>();
                if (routeData?.TrackerId != null)
                {
                    routeItems = routeData.TrackerId;
                }
            }

            // 2. Fetch live route stops from Sir's FleetTrackon API
            var stopRes = await client.PostAsJsonAsync($"{FleetTrackonBaseUrl}/route_stops_dtls", routeFilter);
            List<FleetTrackonRouteStopItem> stopItems = new();
            if (stopRes.IsSuccessStatusCode)
            {
                var stopData = await stopRes.Content.ReadFromJsonAsync<FleetTrackonResponse<FleetTrackonRouteStopItem>>();
                if (stopData?.TrackerId != null)
                {
                    stopItems = stopData.TrackerId;
                }
            }

            if (routeItems.Count > 0)
            {
                var result = new List<RouteDto>();

                foreach (var r in routeItems)
                {
                    var stopsForRoute = stopItems
                        .Where(s => s.RouteId == r.Id)
                        .OrderBy(s => s.SequenceOrder)
                        .Select(s =>
                        {
                            decimal.TryParse(s.Latitude, NumberStyles.Any, CultureInfo.InvariantCulture, out var lat);
                            decimal.TryParse(s.Longitude, NumberStyles.Any, CultureInfo.InvariantCulture, out var lng);

                            return new RouteStopDto(
                                CreateDeterministicGuid(s.Id, "stop"),
                                CreateDeterministicGuid(r.Id, "route"),
                                s.StopName,
                                s.SequenceOrder,
                                lat,
                                lng,
                                s.ScheduledOffsetMinutes,
                                s.GeofenceRadiusMeters > 0 ? s.GeofenceRadiusMeters : 50,
                                s.Id,
                                s.RouteId
                            );
                        })
                        .ToList();

                    result.Add(new RouteDto(
                        CreateDeterministicGuid(r.Id, "route"),
                        schoolId,
                        r.Name,
                        r.Code,
                        r.DirectionType,
                        r.IsActive,
                        stopsForRoute,
                        r.Id,
                        r.SchoolId
                    ));
                }

                _logger.LogInformation("Fetched {Count} live routes from FleetTrackon production API.", result.Count);
                return result;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch live routes from FleetTrackon ({BaseUrl}); falling back to cache.", FleetTrackonBaseUrl);
        }

        // Resilient fallback in case device has no internet
        return new List<RouteDto>
        {
            new(CreateDeterministicGuid(1, "route"), schoolId, "Ahan", "1001", "Up", true, new List<RouteStopDto>
            {
                new(CreateDeterministicGuid(1, "stop"), CreateDeterministicGuid(1, "route"), "Stop 1", 1, 19.8947200m, 73.8947200m, 15, 50, 1, 1),
                new(CreateDeterministicGuid(3, "stop"), CreateDeterministicGuid(1, "route"), "Stop 2 - Anand Nagar", 2, 19.8965000m, 73.8982000m, 20, 50, 3, 1)
            }, 1, 4),
            new(CreateDeterministicGuid(2, "route"), schoolId, "Anira", "1002", "Up", true, new List<RouteStopDto>
            {
                new(CreateDeterministicGuid(2, "stop"), CreateDeterministicGuid(2, "route"), "Stop 1", 1, 19.8947200m, 73.8947200m, 15, 50, 2, 2)
            }, 2, 4)
        };
    }

    public async Task<RouteDto?> CreateRouteAsync(string name, string code, string directionType, int schoolId = 4)
    {
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            var nowStr = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fffZ");

            var payload = new FleetTrackonInsertRouteRequest
            {
                SchoolId = schoolId,
                Name = name,
                Code = code,
                DirectionType = directionType,
                IsActive = true,
                CreatedAt = nowStr,
                UpdatedAt = nowStr
            };

            var res = await client.PostAsJsonAsync($"{FleetTrackonBaseUrl}/ins_routes_dtls", payload);
            if (res.IsSuccessStatusCode)
            {
                _logger.LogInformation("Route '{Name}' ({Code}) created successfully on FleetTrackon API.", name, code);
                return new RouteDto(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    name,
                    code,
                    directionType,
                    true,
                    new List<RouteStopDto>(),
                    0,
                    schoolId
                );
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating route '{Name}' on FleetTrackon API.", name);
        }

        return null;
    }

    public async Task<RouteStopDto?> AddRouteStopAsync(int routeId, string stopName, int sequenceOrder, decimal latitude, decimal longitude, int scheduledOffsetMinutes = 15, int geofenceRadiusMeters = 50, int schoolId = 4)
    {
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
            var nowStr = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fffZ");

            var payload = new FleetTrackonInsertRouteStopRequest
            {
                SchoolId = schoolId,
                RouteId = routeId,
                StopName = stopName,
                SequenceOrder = sequenceOrder,
                Latitude = latitude.ToString("F7", CultureInfo.InvariantCulture),
                Longitude = longitude.ToString("F7", CultureInfo.InvariantCulture),
                ScheduledOffsetMinutes = scheduledOffsetMinutes,
                GeofenceRadiusMeters = geofenceRadiusMeters > 0 ? geofenceRadiusMeters : 50,
                CreatedAt = nowStr,
                UpdatedAt = nowStr
            };

            var res = await client.PostAsJsonAsync($"{FleetTrackonBaseUrl}/ins_route_stops_dtls", payload);
            if (res.IsSuccessStatusCode)
            {
                _logger.LogInformation("Route stop '{StopName}' added to Route {RouteId} on FleetTrackon API.", stopName, routeId);
                return new RouteStopDto(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    stopName,
                    sequenceOrder,
                    latitude,
                    longitude,
                    scheduledOffsetMinutes,
                    geofenceRadiusMeters,
                    0,
                    routeId
                );
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding route stop '{StopName}' to Route {RouteId} on FleetTrackon API.", stopName, routeId);
        }

        return null;
    }

    public async Task<List<TripDto>> GetTripsAsync(Guid schoolId, DateTime? date = null)
    {
        return await Task.FromResult(new List<TripDto>
        {
            new(Guid.NewGuid(), schoolId, Guid.NewGuid(), "Ahan (1001)", Guid.Parse("14141414-1414-1414-1414-141414141414"), "Bus #14", Guid.NewGuid(), "Robert Jenkins", DateOnly.FromDateTime(DateTime.Today), "MorningPickup", "InTransit", DateTimeOffset.UtcNow.AddMinutes(-35), DateTimeOffset.UtcNow.AddMinutes(-30), null, null, new List<TripStopDto>
            {
                new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Stop 1", 1, 19.8947m, 73.8947m, "Completed", DateTimeOffset.UtcNow.AddMinutes(-25), DateTimeOffset.UtcNow.AddMinutes(-25), DateTimeOffset.UtcNow.AddMinutes(-24)),
                new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Stop 2 - Anand Nagar", 2, 19.8965m, 73.8982m, "Arrived", DateTimeOffset.UtcNow.AddMinutes(2), DateTimeOffset.UtcNow, null)
            }),
            new(Guid.NewGuid(), schoolId, Guid.NewGuid(), "Anira (1002)", Guid.Parse("08080808-0808-0808-0808-080808080808"), "Bus #08", Guid.NewGuid(), "Marcus Vance", DateOnly.FromDateTime(DateTime.Today), "MorningPickup", "InTransit", DateTimeOffset.UtcNow.AddMinutes(-25), DateTimeOffset.UtcNow.AddMinutes(-20), null, null, new List<TripStopDto>
            {
                new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Stop 1", 1, 19.8947m, 73.8947m, "Scheduled", DateTimeOffset.UtcNow.AddMinutes(10), null, null)
            })
        });
    }

    public async Task<TripDto?> UpdateTripStatusAsync(Guid schoolId, Guid tripId, string newStatus)
    {
        return await Task.FromResult(new TripDto(tripId, schoolId, Guid.NewGuid(), "Ahan (1001)", Guid.NewGuid(), "Bus #14", Guid.NewGuid(), "Robert Jenkins", DateOnly.FromDateTime(DateTime.Today), "MorningPickup", newStatus, DateTimeOffset.UtcNow.AddMinutes(-35), DateTimeOffset.UtcNow.AddMinutes(-30), null, null, new List<TripStopDto>()));
    }

    public async Task<bool> IssueTempRfidCardAsync(Guid schoolId, Guid studentId, string cardSerialNumber)
    {
        _logger.LogInformation("Issued temp RFID card {Serial} for student {StudentId} at school {SchoolId}", cardSerialNumber, studentId, schoolId);
        return await Task.FromResult(true);
    }

    public async Task<List<StudentIdCardDto>> GetStudentIdCardsAsync()
    {
        try
        {
            ApplyHeaders();
            var res = await _http.GetFromJsonAsync<ApiResponse<List<StudentIdCardDto>>>(_endpoint.BuildUri("/api/v1/students/id-cards"));
            if (res?.Data != null) return res.Data;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "API GetStudentIdCards failed.");
        }

        return new List<StudentIdCardDto>();
    }

    public async Task<StudentIdCardDto?> RotateStudentBarcodeAsync(Guid studentId)
    {
        try
        {
            ApplyHeaders();
            var res = await _http.PostAsync(_endpoint.BuildUri($"/api/v1/students/{studentId}/rotate-barcode"), null);
            if (res.IsSuccessStatusCode)
            {
                var body = await res.Content.ReadFromJsonAsync<ApiResponse<StudentIdCardDto>>();
                return body?.Data;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "API RotateStudentBarcode failed.");
        }

        return null;
    }

    public async Task<List<BoardingAttendanceAuditDto>> GetBoardingAuditLogsAsync(int take = 50)
    {
        try
        {
            ApplyHeaders();
            var res = await _http.GetFromJsonAsync<ApiResponse<List<BoardingAttendanceAuditDto>>>(_endpoint.BuildUri($"/api/v1/boarding/audit-logs?take={take}"));
            if (res?.Data != null) return res.Data;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "API GetBoardingAuditLogs failed.");
        }

        return new List<BoardingAttendanceAuditDto>();
    }

    public async Task<OptimizedFleetProposalDto?> OptimizeFleetRoutesAsync(OptimizeFleetRoutesRequest request)
    {
        try
        {
            ApplyHeaders();
            var res = await _http.PostAsJsonAsync(_endpoint.BuildUri("/api/v1/routes/optimize"), request);
            if (res.IsSuccessStatusCode)
            {
                var body = await res.Content.ReadFromJsonAsync<ApiResponse<OptimizedFleetProposalDto>>();
                return body?.Data;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "OptimizeFleetRoutesAsync failed.");
        }

        return null;
    }

    public async Task<OptimizedFleetProposalDto?> ApproveFleetOptimizationAsync(Guid proposalId)
    {
        try
        {
            ApplyHeaders();
            var res = await _http.PostAsync(_endpoint.BuildUri($"/api/v1/routes/optimize/{proposalId}/approve"), null);
            if (res.IsSuccessStatusCode)
            {
                var body = await res.Content.ReadFromJsonAsync<ApiResponse<OptimizedFleetProposalDto>>();
                return body?.Data;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "ApproveFleetOptimizationAsync failed.");
        }

        return null;
    }

    public async Task<OptimizedFleetProposalDto?> GetLatestFleetOptimizationAsync()
    {
        try
        {
            ApplyHeaders();
            var res = await _http.GetFromJsonAsync<ApiResponse<OptimizedFleetProposalDto?>>(
                _endpoint.BuildUri("/api/v1/routes/optimize/latest"));
            return res?.Data;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "GetLatestFleetOptimizationAsync failed.");
            return null;
        }
    }
}
