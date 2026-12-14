using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SchoolTrack.Domain.Constants;
using SchoolTrack.Domain.Entities;
using SchoolTrack.Domain.Interfaces;
using SchoolTrack.Infrastructure.Persistence.Context;
using SchoolTrack.Shared.Constants;

namespace SchoolTrack.Infrastructure.Persistence.Seeding;

/// <summary>
/// Idempotent database seeder creating the realistic demo family dataset:
/// 3 parents, 5 students, 2 buses, 2 drivers, 2 routes, and active trips.
/// </summary>
public sealed class DemoFamilySeeder
{
    public static readonly Guid DefaultSchoolId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    public static class DemoCredentials
    {
        public const string DefaultPassword = "Password#2026!";

        public const string Driver1Email = "driver1@schooltrack.in";
        public const string Driver2Email = "driver2@schooltrack.in";

        public const string Parent1Email = "rajesh.sharma@family.schooltrack.in";
        public const string Parent2Email = "amit.patel@family.schooltrack.in";
        public const string Parent3Email = "suresh.kulkarni@family.schooltrack.in";
    }

    private readonly SchoolTrackDbContext _context;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IBarcodeTokenService _barcodeTokenService;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly ILogger<DemoFamilySeeder> _logger;

    public DemoFamilySeeder(
        SchoolTrackDbContext context,
        IPasswordHasher passwordHasher,
        IBarcodeTokenService barcodeTokenService,
        IDateTimeProvider dateTimeProvider,
        ILogger<DemoFamilySeeder> logger)
    {
        _context = context;
        _passwordHasher = passwordHasher;
        _barcodeTokenService = barcodeTokenService;
        _dateTimeProvider = dateTimeProvider;
        _logger = logger;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var utcNow = _dateTimeProvider.UtcNow;

        // 1. Ensure School exists (reuse existing school if present)
        var school = await _context.Schools
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.Id == DefaultSchoolId, cancellationToken)
            ?? await _context.Schools.IgnoreQueryFilters().FirstOrDefaultAsync(cancellationToken);

        if (school == null)
        {
            school = new School
            {
                Id = DefaultSchoolId,
                Name = "Springfield Public School",
                Code = "SPRINGFIELD",
                TimeZoneId = "Asia/Kolkata",
                ContactEmail = "admin@springfield.edu",
                ContactPhone = "+91 20 2555 0100",
                Address = "101 Vidya Nagar, Pune, Maharashtra 411038",
                Latitude = 18.5204000m,
                Longitude = 73.8567000m,
                IsActive = true
            };
            _context.Schools.Add(school);
            await _context.SaveChangesAsync(cancellationToken);
        }
        else if (!school.Latitude.HasValue || !school.Longitude.HasValue)
        {
            school.Latitude ??= 18.5204000m;
            school.Longitude ??= 73.8567000m;
            await _context.SaveChangesAsync(cancellationToken);
        }

        var schoolId = school.Id;

        var settingsExists = await _context.SchoolSettings
            .IgnoreQueryFilters()
            .AnyAsync(ss => ss.SchoolId == schoolId, cancellationToken);
        if (!settingsExists)
        {
            _context.SchoolSettings.Add(new SchoolSettings
            {
                Id = Guid.CreateVersion7(),
                SchoolId = schoolId,
                DuplicateScanWindowSeconds = 60,
                DeviceOfflineThresholdSeconds = 180,
                GpsRetentionDays = 90,
                EnableSmsFallback = false
            });
            await _context.SaveChangesAsync(cancellationToken);
        }

        // 2. Ensure SchoolAdmin user exists if fresh DB
        var adminEmail = "admin@oakridge.edu";
        var existingAdmin = await _context.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Email.ToLower() == adminEmail, cancellationToken);
        if (existingAdmin == null)
        {
            _context.Users.Add(new User
            {
                Id = Guid.CreateVersion7(),
                SchoolId = schoolId,
                Email = adminEmail,
                FullName = "Elena Vasquez",
                PhoneNumber = "+919822000001",
                PasswordHash = _passwordHasher.HashPassword("Admin#2026!"),
                Role = SystemRoles.SchoolAdmin,
                IsActive = true
            });
            await _context.SaveChangesAsync(cancellationToken);
        }

        // 3. Ensure Classes exist
        var classSpecs = new[]
        {
            ("Grade 2", "B"),
            ("Grade 3", "A"),
            ("Grade 4", "A"),
            ("Grade 4", "B"),
            ("Grade 5", "A")
        };

        var classes = new Dictionary<string, Class>();
        foreach (var (grade, div) in classSpecs)
        {
            var cls = await _context.Classes.IgnoreQueryFilters()
                .FirstOrDefaultAsync(c => c.SchoolId == schoolId && c.Grade == grade && c.Division == div && c.AcademicYear == "2026-2027", cancellationToken);
            if (cls == null)
            {
                cls = new Class
                {
                    Id = Guid.CreateVersion7(),
                    SchoolId = schoolId,
                    Grade = grade,
                    Division = div,
                    AcademicYear = "2026-2027"
                };
                _context.Classes.Add(cls);
                await _context.SaveChangesAsync(cancellationToken);
            }
            classes[$"{grade}-{div}"] = cls;
        }

        // 4. Ensure Drivers exist
        var driver1 = await EnsureDriverAsync(schoolId, DemoCredentials.Driver1Email, "Ramesh Pawar", "+919822090001", "DL-MH12-2026-01", 11, cancellationToken);
        var driver2 = await EnsureDriverAsync(schoolId, DemoCredentials.Driver2Email, "Vikram Deshmukh", "+919822090002", "DL-MH12-2026-02", 8, cancellationToken);

        // 5. Ensure Routes and Stops exist
        var route1 = await EnsureRouteAsync(schoolId, "1001", "Ahan", RouteDirectionTypes.MorningPickup, new[]
        {
            ("Anand Nagar Stop", 1, 18.5152000m, 73.8165000m, 10),
            ("Kothrud Depot Stop", 2, 18.5074000m, 73.8077000m, 20),
            ("Springfield School Gate", 3, 18.5204000m, 73.8567000m, 35)
        }, cancellationToken);

        var route2 = await EnsureRouteAsync(schoolId, "1002", "Anira", RouteDirectionTypes.MorningPickup, new[]
        {
            ("Baner Road Stop", 1, 18.5590000m, 73.7868000m, 12),
            ("Aundh Chowk Stop", 2, 18.5580000m, 73.8075000m, 22),
            ("Springfield School Gate", 3, 18.5204000m, 73.8567000m, 38)
        }, cancellationToken);

        // 6. Ensure Buses (Bus 01 and Bus 02)
        var bus01 = await EnsureBusAsync(schoolId, "Bus 01", "MH12ST0101", "Tata Starbus Ultra", 32, driver1.Id, route1.Id, cancellationToken);
        var bus02 = await EnsureBusAsync(schoolId, "Bus 02", "MH12ST0202", "Ashok Leyland Sunshine", 30, driver2.Id, route2.Id, cancellationToken);

        // 7. Ensure Active Today Trips exist for Bus 01 and Bus 02
        await EnsureActiveTripAsync(schoolId, route1, bus01.Id, driver1.Id, utcNow, cancellationToken);
        await EnsureActiveTripAsync(schoolId, route2, bus02.Id, driver2.Id, utcNow, cancellationToken);

        // 8. Ensure 3 Parents exist
        var parent1 = await EnsureParentAsync(
            schoolId,
            DemoCredentials.Parent1Email,
            "Rajesh Sharma",
            "+919822011101",
            "Sunita Sharma",
            "+919822011199",
            "Flat 402, Anand Nagar Society, Kothrud, Pune",
            cancellationToken,
            18.5152000m,
            73.8165000m,
            "Anand Nagar Stop (Home)");

        var parent2 = await EnsureParentAsync(
            schoolId,
            DemoCredentials.Parent2Email,
            "Amit Patel",
            "+919822022202",
            "Neha Patel",
            "+919822022299",
            "B-12, Green Valley Residency, Baner-Kothrud Link, Pune",
            cancellationToken,
            18.5074000m,
            73.8077000m,
            "Kothrud Depot Link (Home)");

        var parent3 = await EnsureParentAsync(
            schoolId,
            DemoCredentials.Parent3Email,
            "Suresh Kulkarni",
            "+919822033303",
            "Meera Kulkarni",
            "+919822033399",
            "Plot 19, Paud Road, Kothrud, Pune",
            cancellationToken,
            18.5092000m,
            73.8105000m,
            "Paud Road Corner (Home)");

        // 9. Ensure 5 Students exist with exact Bus & Parent relationships and unique Barcode Tokens
        var r1Stop1 = route1.Stops.OrderBy(s => s.SequenceOrder).First().Id;
        var r1Stop2 = route1.Stops.OrderBy(s => s.SequenceOrder).Skip(1).First().Id;
        var r2Stop1 = route2.Stops.OrderBy(s => s.SequenceOrder).First().Id;

        // Parent 1 (Rajesh Sharma): Two siblings in SAME bus (Bus 01)
        await EnsureStudentAsync(
            schoolId, parent1, "Father", classes["Grade 4-A"], bus01.Id, route1.Id, r1Stop1,
            "ST-2026-001", "101", "Aarav", "Sharma", "Male", "4A",
            "+919822011199", "#644bba", "AS", utcNow, cancellationToken);

        await EnsureStudentAsync(
            schoolId, parent1, "Father", classes["Grade 2-B"], bus01.Id, route1.Id, r1Stop1,
            "ST-2026-002", "102", "Ananya", "Sharma", "Female", "4B",
            "+919822011199", "#ec4899", "AS", utcNow, cancellationToken);

        // Parent 2 (Amit Patel): Two siblings in DIFFERENT buses (Rohan -> Bus 01, Riya -> Bus 02)
        await EnsureStudentAsync(
            schoolId, parent2, "Father", classes["Grade 5-A"], bus01.Id, route1.Id, r1Stop2,
            "ST-2026-003", "103", "Rohan", "Patel", "Male", "5A",
            "+919822022299", "#0c6b55", "RP", utcNow, cancellationToken);

        await EnsureStudentAsync(
            schoolId, parent2, "Father", classes["Grade 3-A"], bus02.Id, route2.Id, r2Stop1,
            "ST-2026-004", "104", "Riya", "Patel", "Female", "2A",
            "+919822022299", "#d97706", "RP", utcNow, cancellationToken);

        // Parent 3 (Suresh Kulkarni): Only ONE child (Aditya -> Bus 01)
        await EnsureStudentAsync(
            schoolId, parent3, "Father", classes["Grade 4-B"], bus01.Id, route1.Id, r1Stop2,
            "ST-2026-005", "105", "Aditya", "Kulkarni", "Male", "6A",
            "+919822033399", "#2563eb", "AK", utcNow, cancellationToken);

        _logger.LogInformation("DemoFamilySeeder verified idempotently: 3 Parents, 5 Students, 2 Buses, 2 Drivers, 2 Routes.");
    }

    private async Task<Driver> EnsureDriverAsync(
        Guid schoolId,
        string email,
        string fullName,
        string phone,
        string licenseNumber,
        int experienceYears,
        CancellationToken cancellationToken)
    {
        var user = await _context.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Email.ToLower() == email.ToLower(), cancellationToken);

        if (user == null)
        {
            user = new User
            {
                Id = Guid.CreateVersion7(),
                SchoolId = schoolId,
                Email = email,
                FullName = fullName,
                PhoneNumber = phone,
                PasswordHash = _passwordHasher.HashPassword(DemoCredentials.DefaultPassword),
                Role = SystemRoles.Driver,
                IsActive = true
            };
            _context.Users.Add(user);
            await _context.SaveChangesAsync(cancellationToken);
        }

        var driver = await _context.Drivers.IgnoreQueryFilters()
            .FirstOrDefaultAsync(d => d.SchoolId == schoolId && (d.UserId == user.Id || d.LicenseNumber == licenseNumber), cancellationToken);

        if (driver == null)
        {
            driver = new Driver
            {
                Id = Guid.CreateVersion7(),
                SchoolId = schoolId,
                UserId = user.Id,
                LicenseNumber = licenseNumber,
                LicenseExpiry = _dateTimeProvider.UtcNow.AddYears(4),
                Phone = phone,
                AvailabilityStatus = "OnTrip",
                YearsExperience = experienceYears,
                Rating = 4.9
            };
            _context.Drivers.Add(driver);
            await _context.SaveChangesAsync(cancellationToken);
        }

        return driver;
    }

    private async Task<Route> EnsureRouteAsync(
        Guid schoolId,
        string code,
        string name,
        string directionType,
        (string Name, int Seq, decimal Lat, decimal Lng, int OffsetMins)[] stops,
        CancellationToken cancellationToken)
    {
        var route = await _context.Routes.IgnoreQueryFilters()
            .Include(r => r.Stops)
            .FirstOrDefaultAsync(r => r.SchoolId == schoolId && r.Code == code, cancellationToken);

        if (route == null)
        {
            route = new Route
            {
                Id = Guid.CreateVersion7(),
                SchoolId = schoolId,
                Code = code,
                Name = name,
                DirectionType = directionType,
                IsActive = true
            };
            _context.Routes.Add(route);
            await _context.SaveChangesAsync(cancellationToken);

            foreach (var s in stops)
            {
                var stop = new RouteStop
                {
                    Id = Guid.CreateVersion7(),
                    SchoolId = schoolId,
                    RouteId = route.Id,
                    StopName = s.Name,
                    SequenceOrder = s.Seq,
                    Latitude = s.Lat,
                    Longitude = s.Lng,
                    ScheduledOffsetMinutes = s.OffsetMins,
                    GeofenceRadiusMeters = 80
                };
                _context.RouteStops.Add(stop);
            }
            await _context.SaveChangesAsync(cancellationToken);
        }

        return route;
    }

    private async Task<Bus> EnsureBusAsync(
        Guid schoolId,
        string busNumber,
        string regNumber,
        string model,
        int capacity,
        Guid driverId,
        Guid routeId,
        CancellationToken cancellationToken)
    {
        var bus = await _context.Buses.IgnoreQueryFilters()
            .FirstOrDefaultAsync(b => b.SchoolId == schoolId && b.RegistrationNumber == regNumber, cancellationToken);

        if (bus == null)
        {
            bus = new Bus
            {
                Id = Guid.CreateVersion7(),
                SchoolId = schoolId,
                BusNumber = busNumber,
                RegistrationNumber = regNumber,
                Model = model,
                Capacity = capacity,
                DriverId = driverId,
                RouteId = routeId,
                Status = "Active",
                MaintenanceStatus = "Active",
                InsuranceExpiry = _dateTimeProvider.UtcNow.AddYears(1),
                FitnessExpiry = _dateTimeProvider.UtcNow.AddYears(1),
                IsActive = true
            };
            _context.Buses.Add(bus);
            await _context.SaveChangesAsync(cancellationToken);
        }
        else
        {
            bool changed = false;
            if (bus.DriverId == null) { bus.DriverId = driverId; changed = true; }
            if (bus.RouteId == null) { bus.RouteId = routeId; changed = true; }
            if (changed) await _context.SaveChangesAsync(cancellationToken);
        }

        var hasAssignment = await _context.BusAssignments.IgnoreQueryFilters()
            .AnyAsync(ba => ba.SchoolId == schoolId && ba.BusId == bus.Id && ba.DriverId == driverId && ba.IsCurrent, cancellationToken);
        if (!hasAssignment)
        {
            _context.BusAssignments.Add(new BusAssignment
            {
                Id = Guid.CreateVersion7(),
                SchoolId = schoolId,
                BusId = bus.Id,
                DriverId = driverId,
                AssignedFrom = _dateTimeProvider.UtcNow.AddDays(-7),
                IsCurrent = true
            });
            await _context.SaveChangesAsync(cancellationToken);
        }

        var hasRouteAssignment = await _context.RouteAssignments.IgnoreQueryFilters()
            .AnyAsync(ra => ra.SchoolId == schoolId && ra.BusId == bus.Id && ra.RouteId == routeId && ra.IsActive, cancellationToken);
        if (!hasRouteAssignment)
        {
            _context.RouteAssignments.Add(new RouteAssignment
            {
                Id = Guid.CreateVersion7(),
                SchoolId = schoolId,
                RouteId = routeId,
                BusId = bus.Id,
                DriverId = driverId,
                Shift = TripShifts.Morning,
                EffectiveFrom = _dateTimeProvider.UtcNow.AddDays(-7),
                IsActive = true
            });
            await _context.SaveChangesAsync(cancellationToken);
        }

        return bus;
    }

    private async Task EnsureActiveTripAsync(
        Guid schoolId,
        Route route,
        Guid busId,
        Guid driverId,
        DateTimeOffset utcNow,
        CancellationToken cancellationToken)
    {
        var existingTrip = await _context.Trips.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.SchoolId == schoolId && t.BusId == busId &&
                                      (t.Status == TripStatuses.Started || t.Status == TripStatuses.InTransit),
                cancellationToken);

        if (existingTrip != null) return;

        var trip = new Trip
        {
            Id = Guid.CreateVersion7(),
            SchoolId = schoolId,
            RouteId = route.Id,
            BusId = busId,
            DriverId = driverId,
            TripDate = DateOnly.FromDateTime(utcNow.UtcDateTime),
            Shift = TripShifts.Morning,
            Status = TripStatuses.InTransit,
            ScheduledStartAt = utcNow.AddMinutes(-20),
            ActualStartAt = utcNow.AddMinutes(-15)
        };
        _context.Trips.Add(trip);
        await _context.SaveChangesAsync(cancellationToken);

        foreach (var stop in route.Stops.DistinctBy(s => s.SequenceOrder).OrderBy(s => s.SequenceOrder))
        {
            _context.TripStops.Add(new TripStop
            {
                Id = Guid.CreateVersion7(),
                SchoolId = schoolId,
                TripId = trip.Id,
                RouteStopId = stop.Id,
                SequenceOrder = stop.SequenceOrder,
                Status = stop.SequenceOrder == 1 ? TripStopStatuses.Arrived : TripStopStatuses.Pending
            });
        }

        await _context.SaveChangesAsync(cancellationToken);
    }

    private async Task<Parent> EnsureParentAsync(
        Guid schoolId,
        string email,
        string fullName,
        string phone,
        string emergencyContactName,
        string emergencyContactPhone,
        string address,
        CancellationToken cancellationToken,
        decimal? defaultPickupLat = null,
        decimal? defaultPickupLng = null,
        string? defaultPickupLabel = null)
    {
        var user = await _context.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Email.ToLower() == email.ToLower(), cancellationToken);

        if (user == null)
        {
            user = new User
            {
                Id = Guid.CreateVersion7(),
                SchoolId = schoolId,
                Email = email,
                FullName = fullName,
                PhoneNumber = phone,
                PasswordHash = _passwordHasher.HashPassword(DemoCredentials.DefaultPassword),
                Role = SystemRoles.Parent,
                IsActive = true
            };
            _context.Users.Add(user);
            await _context.SaveChangesAsync(cancellationToken);
        }

        var parent = await _context.Parents.IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.SchoolId == schoolId && p.UserId == user.Id, cancellationToken);

        if (parent == null)
        {
            parent = new Parent
            {
                Id = Guid.CreateVersion7(),
                SchoolId = schoolId,
                UserId = user.Id,
                FullName = fullName,
                Email = email.ToLowerInvariant(),
                Phone = phone,
                PrimaryPhone = phone,
                EmergencyContactName = emergencyContactName,
                EmergencyContactPhone = emergencyContactPhone,
                Address = address,
                PickupLatitude = defaultPickupLat,
                PickupLongitude = defaultPickupLng,
                PickupLocationLabel = defaultPickupLabel
            };
            _context.Parents.Add(parent);
            await _context.SaveChangesAsync(cancellationToken);
        }
        else if ((!parent.PickupLatitude.HasValue || !parent.PickupLongitude.HasValue) &&
                 defaultPickupLat.HasValue && defaultPickupLng.HasValue)
        {
            parent.PickupLatitude ??= defaultPickupLat;
            parent.PickupLongitude ??= defaultPickupLng;
            parent.PickupLocationLabel ??= defaultPickupLabel;
            await _context.SaveChangesAsync(cancellationToken);
        }

        return parent;
    }

    private async Task<Student> EnsureStudentAsync(
        Guid schoolId,
        Parent parent,
        string relationship,
        Class classEntity,
        Guid busId,
        Guid routeId,
        Guid stopId,
        string admissionNumber,
        string rollNumber,
        string firstName,
        string lastName,
        string gender,
        string seatNumber,
        string emergencyPhone,
        string avatarBgHex,
        string initials,
        DateTimeOffset utcNow,
        CancellationToken cancellationToken)
    {
        var student = await _context.Students.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.SchoolId == schoolId && s.AdmissionNumber == admissionNumber, cancellationToken);

        if (student == null)
        {
            var rawToken = _barcodeTokenService.GenerateOpaqueToken();
            var tokenHash = _barcodeTokenService.HashToken(rawToken);
            var encryptedToken = _barcodeTokenService.EncryptTokenForCard(rawToken);

            student = new Student
            {
                Id = Guid.CreateVersion7(),
                SchoolId = schoolId,
                ClassId = classEntity.Id,
                ParentId = parent.Id,
                AdmissionNumber = admissionNumber,
                RollNumber = rollNumber,
                FirstName = firstName,
                LastName = lastName,
                Gender = gender,
                PhotoUrl = BuildStudentAvatarDataUri(initials, avatarBgHex),
                EmergencyContactPhone = emergencyPhone,
                SeatNumber = seatNumber,
                BusId = busId,
                AssignedRouteId = routeId,
                AssignedStopId = stopId,
                BarcodeTokenHash = tokenHash,
                BarcodeTokenEncrypted = encryptedToken,
                BarcodeTokenIssuedAt = utcNow,
                BarcodeTokenExpiresAt = utcNow.AddYears(2),
                IsBarcodeTokenRevoked = false,
                Status = "Active",
                IsActive = true
            };
            _context.Students.Add(student);
            await _context.SaveChangesAsync(cancellationToken);
        }
        else if (string.IsNullOrWhiteSpace(student.BarcodeTokenHash) || string.IsNullOrWhiteSpace(student.BarcodeTokenEncrypted))
        {
            var rawToken = _barcodeTokenService.GenerateOpaqueToken();
            student.BarcodeTokenHash = _barcodeTokenService.HashToken(rawToken);
            student.BarcodeTokenEncrypted = _barcodeTokenService.EncryptTokenForCard(rawToken);
            student.BarcodeTokenIssuedAt = utcNow;
            student.BarcodeTokenExpiresAt = utcNow.AddYears(2);
            student.IsBarcodeTokenRevoked = false;
            student.ParentId ??= parent.Id;
            student.BusId ??= busId;
            student.RollNumber ??= rollNumber;
            await _context.SaveChangesAsync(cancellationToken);
        }

        var linkExists = await _context.ParentStudents.IgnoreQueryFilters()
            .AnyAsync(ps => ps.ParentId == parent.Id && ps.StudentId == student.Id, cancellationToken);
        if (!linkExists)
        {
            _context.ParentStudents.Add(new ParentStudent
            {
                Id = Guid.CreateVersion7(),
                SchoolId = schoolId,
                ParentId = parent.Id,
                StudentId = student.Id,
                Relationship = relationship,
                IsPrimaryGuardian = true,
                CanAuthorizePickup = true
            });
            await _context.SaveChangesAsync(cancellationToken);
        }

        return student;
    }

    public static string BuildStudentAvatarDataUri(string initials, string bgHex)
    {
        var svg =
            $"<svg xmlns='http://www.w3.org/2000/svg' width='96' height='96' viewBox='0 0 96 96'>" +
            $"<rect width='96' height='96' rx='48' fill='{bgHex}'/>" +
            $"<text x='48' y='60' text-anchor='middle' font-family='Arial,sans-serif' font-size='34' font-weight='800' fill='#fff'>{initials}</text>" +
            $"</svg>";
        return "data:image/svg+xml;base64," + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(svg));
    }
}
