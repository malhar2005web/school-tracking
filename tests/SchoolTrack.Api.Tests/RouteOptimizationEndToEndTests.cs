using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SchoolTrack.Application.Common.Interfaces;
using SchoolTrack.Application.Features.Boarding;
using SchoolTrack.Application.Features.Parents;
using SchoolTrack.Application.Features.Routes;
using SchoolTrack.Application.Features.Students;
using SchoolTrack.Domain.Interfaces;
using SchoolTrack.Infrastructure.Authentication;
using SchoolTrack.Infrastructure.Persistence.Context;
using SchoolTrack.Infrastructure.Persistence.Seeding;
using SchoolTrack.Infrastructure.Services;
using SchoolTrack.Shared.DTOs.Routes;

namespace SchoolTrack.Api.Tests;

/// <summary>
/// End-to-end verification of Live Phone GPS (Parent & Driver), Multi-Bus OR-Tools CVRP optimization
/// with Admin approval lock, and Driver particular-bus live remaining-stop re-optimization.
/// </summary>
public sealed class RouteOptimizationEndToEndTests
{
    private readonly IDateTimeProvider _dateTime = new SystemDateTimeProvider();
    private readonly IPasswordHasher _passwordHasher = new PasswordHasher();
    private readonly IBarcodeTokenService _barcodeService = new BarcodeTokenService(
        Options.Create(new JwtSettings
        {
            SecretKey = "SchoolTrack_UnitTestSecretKey_ForAesGcmAndTokenHashing_2026!"
        }));

    private SchoolTrackDbContext CreateDbContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<SchoolTrackDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        return new SchoolTrackDbContext(options, new TestTenant(DemoFamilySeeder.DefaultSchoolId), _dateTime);
    }

    private async Task<SchoolTrackDbContext> CreateSeededDbAsync(string dbName)
    {
        var db = CreateDbContext(dbName);
        var seeder = new DemoFamilySeeder(
            db,
            _passwordHasher,
            _barcodeService,
            _dateTime,
            NullLogger<DemoFamilySeeder>.Instance);

        await seeder.SeedAsync();
        return db;
    }

    [Fact]
    public async Task ParentPickupLocation_SaveAndRead_PersistsCoordinatesToDatabase()
    {
        await using var db = await CreateSeededDbAsync(nameof(ParentPickupLocation_SaveAndRead_PersistsCoordinatesToDatabase));
        var parent1User = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Email == DemoFamilySeeder.DemoCredentials.Parent1Email);

        var updateHandler = new UpdateParentPickupLocationCommandHandler(db, _dateTime);
        var updated = await updateHandler.HandleAsync(new UpdateParentPickupLocationCommand(
            parent1User.Id,
            DemoFamilySeeder.DefaultSchoolId,
            18.5105123m,
            73.8112345m,
            "Front Gate Home GPS"));

        Assert.Equal(18.5105123m, updated.Latitude);
        Assert.Equal(73.8112345m, updated.Longitude);
        Assert.Equal("Front Gate Home GPS", updated.Label);

        var readHandler = new GetParentPickupLocationQueryHandler(db);
        var fetched = await readHandler.HandleAsync(new GetParentPickupLocationQuery(parent1User.Id, DemoFamilySeeder.DefaultSchoolId));
        Assert.Equal(18.5105123m, fetched.Latitude);
        Assert.Equal(73.8112345m, fetched.Longitude);

        // Live trip for child must immediately display Parent's saved GPS location instead of generic stop fallback
        var aarav = await db.Students.IgnoreQueryFilters().SingleAsync(s => s.AdmissionNumber == "ST-2026-001");
        var liveTrip = await new GetParentChildLiveTripQueryHandler(db, _dateTime)
            .HandleAsync(new GetParentChildLiveTripQuery(parent1User.Id, DemoFamilySeeder.DefaultSchoolId, aarav.Id, "Morning"));

        Assert.Contains("Front Gate Home GPS", liveTrip.ChildStopName);
        Assert.Equal(18.5105123m, liveTrip.ChildStopLatitude);
        Assert.Equal(73.8112345m, liveTrip.ChildStopLongitude);
    }

    [Fact]
    public async Task DriverLiveGps_StreamAndParentLiveTrip_ReflectsRealBusPositionAndEta()
    {
        await using var db = await CreateSeededDbAsync(nameof(DriverLiveGps_StreamAndParentLiveTrip_ReflectsRealBusPositionAndEta));
        var broadcaster = new TestTrackingBroadcaster();

        var driver1User = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Email == DemoFamilySeeder.DemoCredentials.Driver1Email);
        var parent1User = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Email == DemoFamilySeeder.DemoCredentials.Parent1Email);
        var aarav = await db.Students.IgnoreQueryFilters().SingleAsync(s => s.AdmissionNumber == "ST-2026-001");

        var gpsHandler = new RecordDriverLiveGpsCommandHandler(db, _dateTime, broadcaster);
        var gpsResult = await gpsHandler.HandleAsync(new RecordDriverLiveGpsCommand(
            driver1User.Id,
            DemoFamilySeeder.DefaultSchoolId,
            18.5145m,
            73.8155m,
            32.5m,
            90m,
            5m));

        Assert.True(gpsResult.Success);
        Assert.Equal("Bus 01", gpsResult.BusNumber);
        Assert.Single(broadcaster.BroadcastedLocations);
        Assert.Equal(1, await db.LatestBusLocations.IgnoreQueryFilters().CountAsync());
        Assert.Equal(1, await db.LocationLogs.IgnoreQueryFilters().CountAsync());

        var liveTripHandler = new GetParentChildLiveTripQueryHandler(db, _dateTime);
        var trip = await liveTripHandler.HandleAsync(new GetParentChildLiveTripQuery(
            parent1User.Id,
            DemoFamilySeeder.DefaultSchoolId,
            aarav.Id,
            "Morning"));

        Assert.Equal("Aarav Sharma", trip.StudentName);
        Assert.Equal("Bus 01", trip.BusNumber);
        Assert.Equal(18.5145m, trip.BusLatitude);
        Assert.Equal(73.8155m, trip.BusLongitude);
        Assert.NotNull(trip.DistanceToChildStopKm);
        Assert.NotNull(trip.EstimatedMinutesAway);
        Assert.NotEmpty(trip.Stops);
    }

    [Fact]
    public async Task MultiBusCvrp_PreviewDoesNotMutateDb_AndAdminApproveLocksRoutesAndTransfers()
    {
        await using var db = await CreateSeededDbAsync(nameof(MultiBusCvrp_PreviewDoesNotMutateDb_AndAdminApproveLocksRoutesAndTransfers));
        var adminUserId = Guid.CreateVersion7();

        // Configure Parent 1 closer to Bus 02 corridor and Parent 2 kids so OR-Tools considers multi-bus clustering
        var parent1 = await db.Parents.IgnoreQueryFilters().SingleAsync(p => p.FullName == "Rajesh Sharma");
        parent1.PickupLatitude = 18.5585m;
        parent1.PickupLongitude = 73.7870m;
        parent1.PickupLocationLabel = "Baner Home GPS";
        await db.SaveChangesAsync();

        var snapshotBeforeBus1Students = await db.Students.IgnoreQueryFilters()
            .Where(s => s.BusId != null)
            .ToDictionaryAsync(s => s.AdmissionNumber, s => s.BusId);

        var roadMatrix = new DeterministicHaversineMatrixService();
        var optimizeHandler = new GenerateMultiBusOptimizationCommandHandler(db, roadMatrix, _dateTime);

        var preview = await optimizeHandler.HandleAsync(new GenerateMultiBusOptimizationCommand(
            DemoFamilySeeder.DefaultSchoolId,
            adminUserId,
            Shift: "Morning",
            AllowCrossBusTransfer: true,
            EnforceStrictCapacity: true,
            ObjectiveMode: "MinTimeBalanced",
            MaxRouteDurationMinutes: 90,
            UseLiveParentPickupLocations: true));

        Assert.Equal("PendingApproval", preview.Status);
        Assert.Equal(5, preview.BusPlans.Sum(b => b.AssignedStudentCount));
        Assert.All(preview.BusPlans, b => Assert.True(b.AssignedStudentCount <= b.Capacity));
        Assert.True(preview.OptimizedFleetDistanceKm <= preview.BaselineFleetDistanceKm);

        // Critical Safety Rule: DB remains completely unchanged before Admin Approval
        var studentsDuringPreview = await db.Students.IgnoreQueryFilters()
            .ToDictionaryAsync(s => s.AdmissionNumber, s => s.BusId);
        foreach (var kv in snapshotBeforeBus1Students)
        {
            Assert.Equal(kv.Value, studentsDuringPreview[kv.Key]);
        }

        // Admin approves & locks the optimization
        var approveHandler = new ApproveRouteOptimizationCommandHandler(db, _dateTime);
        var approved = await approveHandler.HandleAsync(new ApproveRouteOptimizationCommand(
            DemoFamilySeeder.DefaultSchoolId,
            preview.ProposalId,
            adminUserId));

        Assert.Equal("ApprovedAndLocked", approved.Status);
        Assert.NotNull(approved.ApprovedAtUtc);

        var latest = await new GetLatestRouteOptimizationQueryHandler(db)
            .HandleAsync(new GetLatestRouteOptimizationQuery(DemoFamilySeeder.DefaultSchoolId));
        Assert.NotNull(latest);
        Assert.Equal("ApprovedAndLocked", latest!.Status);

        // Verify students now match approved target bus numbers
        var studentsAfter = await db.Students.IgnoreQueryFilters()
            .Include(s => s.AssignedBus)
            .ToListAsync();
        foreach (var diff in approved.StudentTransfers)
        {
            var st = studentsAfter.Single(s => s.Id == diff.StudentId);
            Assert.Equal(diff.ToBusNumber, st.AssignedBus?.BusNumber);
        }
    }

    [Fact]
    public async Task DriverParticularBusReoptimize_OrdersOnlyRemainingUnboardedStopsFromCurrentGps()
    {
        await using var db = await CreateSeededDbAsync(nameof(DriverParticularBusReoptimize_OrdersOnlyRemainingUnboardedStopsFromCurrentGps));
        var broadcaster = new TestTrackingBroadcaster();
        var driver1User = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Email == DemoFamilySeeder.DemoCredentials.Driver1Email);

        // Mark both students at Anand Nagar Stop (Aarav & Ananya) as BOARDED on Bus 01
        var cards = await new GetAllStudentIdCardsQueryHandler(db, _barcodeService, _dateTime)
            .HandleAsync(new GetAllStudentIdCardsQuery(DemoFamilySeeder.DefaultSchoolId));
        var scanHandler = new ProcessBarcodeScanCommandHandler(
            db, _barcodeService, _dateTime, broadcaster, NullLogger<ProcessBarcodeScanCommandHandler>.Instance);

        foreach (var name in new[] { "Aarav Sharma", "Ananya Sharma" })
        {
            var card = cards.Single(c => c.StudentName == name);
            var res = await scanHandler.HandleAsync(new ProcessBarcodeScanCommand(
                driver1User.Id, DemoFamilySeeder.DefaultSchoolId, card.PublicBarcodeToken,
                18.5158m, 73.8165m, "DEV-REOPT", "BOARDING", DateTimeOffset.UtcNow, "127.0.0.1"));
            Assert.True(res.Success);
        }

        // Now Driver 1 taps Re-optimize Remaining Stops from current phone GPS (near Kothrud Depot)
        var roadMatrix = new DeterministicHaversineMatrixService();
        var reoptHandler = new OptimizeDriverRemainingRouteCommandHandler(db, roadMatrix, _dateTime);
        var plan = await reoptHandler.HandleAsync(new OptimizeDriverRemainingRouteCommand(
            driver1User.Id,
            DemoFamilySeeder.DefaultSchoolId,
            CurrentLatitude: 18.5080m,
            CurrentLongitude: 73.8090m,
            Shift: "Morning"));

        Assert.Equal("Bus 01", plan.BusNumber);
        Assert.DoesNotContain(plan.Stops, s => s.StopName.Contains("Anand Nagar", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(plan.Stops, s => s.StopName.Contains("Kothrud", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("https://www.google.com/maps/dir/?api=1", plan.GoogleMapsRoundTripUrl);
        Assert.True(plan.TotalRemainingDistanceKm > 0);
    }

    private sealed class DeterministicHaversineMatrixService : IRoadMatrixService
    {
        public Task<RoadMatrixResult> ComputeMatrixAsync(IReadOnlyList<GeoPointDto> points, CancellationToken cancellationToken = default)
        {
            // Offline deterministic matrix identical to OSRM Haversine fallback so tests run hermetically without external HTTP
            var n = points.Count;
            var durations = new long[n, n];
            var distances = new long[n, n];
            const double speedMps = 28.0 * 1000.0 / 3600.0;

            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    if (i == j) continue;
                    var distM = HaversineMeters((double)points[i].Latitude, (double)points[i].Longitude, (double)points[j].Latitude, (double)points[j].Longitude) * 1.28;
                    distances[i, j] = Math.Max(50, (long)Math.Round(distM));
                    durations[i, j] = Math.Max(10, (long)Math.Round(distM / speedMps));
                }
            }

            return Task.FromResult(new RoadMatrixResult(durations, distances, UsedOsrm: false));
        }

        public Task<RoadPathResult> GetRouteGeometryAsync(IReadOnlyList<GeoPointDto> orderedPoints, CancellationToken cancellationToken = default)
        {
            double totalMeters = 0;
            const double speedMps = 28.0 * 1000.0 / 3600.0;
            for (int i = 0; i + 1 < orderedPoints.Count; i++)
            {
                totalMeters += HaversineMeters((double)orderedPoints[i].Latitude, (double)orderedPoints[i].Longitude,
                    (double)orderedPoints[i + 1].Latitude, (double)orderedPoints[i + 1].Longitude) * 1.28;
            }

            return Task.FromResult(new RoadPathResult(
                Math.Round(totalMeters / 1000.0, 2),
                Math.Round(totalMeters / speedMps / 60.0, 1),
                orderedPoints.ToList(),
                UsedOsrm: false));
        }

        private static double HaversineMeters(double lat1, double lon1, double lat2, double lon2)
        {
            const double R = 6371000.0;
            var dLat = (lat2 - lat1) * Math.PI / 180.0;
            var dLon = (lon2 - lon1) * Math.PI / 180.0;
            var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                    Math.Cos(lat1 * Math.PI / 180.0) * Math.Cos(lat2 * Math.PI / 180.0) *
                    Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
            return R * 2.0 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1.0 - a));
        }
    }
}
