using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SchoolTrack.Application.Common.Interfaces;
using SchoolTrack.Application.Features.Boarding;
using SchoolTrack.Application.Features.Parents;
using SchoolTrack.Application.Features.Students;
using SchoolTrack.Domain.Constants;
using SchoolTrack.Domain.Interfaces;
using SchoolTrack.Infrastructure.Authentication;
using SchoolTrack.Infrastructure.Persistence.Context;
using SchoolTrack.Infrastructure.Persistence.Seeding;
using SchoolTrack.Infrastructure.Services;
using SchoolTrack.Shared.Barcodes;
using SchoolTrack.Shared.DTOs.Boarding;
using SchoolTrack.Shared.DTOs.Devices;
using SchoolTrack.Shared.DTOs.RealTime;

namespace SchoolTrack.Api.Tests;

/// <summary>
/// Comprehensive verification covering Demo Family Seeding (3 Parents, 5 Students, 2 Buses),
/// 1D Code 128 Barcode ID Cards, Driver Boarding Attendance, Wrong-Bus/Duplicate/Invalid Rejection,
/// Parent Notification Persistence, Audit Trail, and Zero-UUID Exposure.
/// </summary>
public sealed class BarcodeBoardingEndToEndTests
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
        await seeder.SeedAsync(); // Verify idempotency directly
        return db;
    }

    [Fact]
    public async Task DemoSeeder_IsIdempotent_AndCreatesExact3Parents5Students2Buses()
    {
        await using var db = await CreateSeededDbAsync(nameof(DemoSeeder_IsIdempotent_AndCreatesExact3Parents5Students2Buses));

        Assert.Equal(3, await db.Parents.IgnoreQueryFilters().CountAsync());
        Assert.Equal(5, await db.Students.IgnoreQueryFilters().CountAsync());
        Assert.Equal(2, await db.Buses.IgnoreQueryFilters().CountAsync());
        Assert.Equal(2, await db.Drivers.IgnoreQueryFilters().CountAsync());
        Assert.Equal(5, await db.ParentStudents.IgnoreQueryFilters().CountAsync());

        var cardsHandler = new GetAllStudentIdCardsQueryHandler(db, _barcodeService, _dateTime);
        var cards = await cardsHandler.HandleAsync(new GetAllStudentIdCardsQuery(DemoFamilySeeder.DefaultSchoolId));

        Assert.Equal(5, cards.Count);
        Assert.Equal(5, cards.Select(c => c.PublicBarcodeToken).Distinct().Count());
        Assert.Equal("Bus 01", cards.Single(c => c.StudentName == "Aarav Sharma").BusNumber);
        Assert.Equal("Bus 01", cards.Single(c => c.StudentName == "Ananya Sharma").BusNumber);
        Assert.Equal("Bus 01", cards.Single(c => c.StudentName == "Rohan Patel").BusNumber);
        Assert.Equal("Bus 02", cards.Single(c => c.StudentName == "Riya Patel").BusNumber);
        Assert.Equal("Bus 01", cards.Single(c => c.StudentName == "Aditya Kulkarni").BusNumber);
    }

    [Fact]
    public async Task Test1_ParentWithTwoSiblingsSameBus_BoardsIndependentlyAndNotifiesParentTwice()
    {
        await using var db = await CreateSeededDbAsync(nameof(Test1_ParentWithTwoSiblingsSameBus_BoardsIndependentlyAndNotifiesParentTwice));
        var broadcaster = new TestTrackingBroadcaster();
        var cards = await new GetAllStudentIdCardsQueryHandler(db, _barcodeService, _dateTime)
            .HandleAsync(new GetAllStudentIdCardsQuery(DemoFamilySeeder.DefaultSchoolId));

        var driver1User = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Email == DemoFamilySeeder.DemoCredentials.Driver1Email);
        var rajeshUser = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Email == DemoFamilySeeder.DemoCredentials.Parent1Email);

        var aaravCard = cards.Single(c => c.StudentName == "Aarav Sharma");
        var ananyaCard = cards.Single(c => c.StudentName == "Ananya Sharma");

        var scanHandler = new ProcessBarcodeScanCommandHandler(
            db, _barcodeService, _dateTime, broadcaster, NullLogger<ProcessBarcodeScanCommandHandler>.Instance);

        var r1 = await scanHandler.HandleAsync(new ProcessBarcodeScanCommand(
            driver1User.Id, DemoFamilySeeder.DefaultSchoolId, aaravCard.PublicBarcodeToken,
            18.5204m, 73.8567m, "ANDROID-BUS01", "BOARDING", DateTimeOffset.UtcNow, "127.0.0.1"));

        var r2 = await scanHandler.HandleAsync(new ProcessBarcodeScanCommand(
            driver1User.Id, DemoFamilySeeder.DefaultSchoolId, ananyaCard.PublicBarcodeToken,
            18.5205m, 73.8568m, "ANDROID-BUS01", "BOARDING", DateTimeOffset.UtcNow, "127.0.0.1"));

        Assert.True(r1.Success);
        Assert.Equal("BOARDED", r1.BoardingStatus);
        Assert.Equal("Bus 01", r1.BusNumber);
        Assert.True(r1.ParentNotified);

        Assert.True(r2.Success);
        Assert.Equal("BOARDED", r2.BoardingStatus);
        Assert.Equal("Bus 01", r2.BusNumber);
        Assert.True(r2.ParentNotified);

        var notifications = await new GetParentNotificationsQueryHandler(db)
            .HandleAsync(new GetParentNotificationsQuery(rajeshUser.Id));
        Assert.Equal(2, notifications.Count);
        Assert.Contains(notifications, n => n.StudentName == "Aarav Sharma" && n.BusNumber == "Bus 01");
        Assert.Contains(notifications, n => n.StudentName == "Ananya Sharma" && n.BusNumber == "Bus 01");
    }

    [Fact]
    public async Task Test2And3_SiblingsDifferentBuses_CorrectDriverSucceeds_WrongBusDriverRejected()
    {
        await using var db = await CreateSeededDbAsync(nameof(Test2And3_SiblingsDifferentBuses_CorrectDriverSucceeds_WrongBusDriverRejected));
        var broadcaster = new TestTrackingBroadcaster();
        var cards = await new GetAllStudentIdCardsQueryHandler(db, _barcodeService, _dateTime)
            .HandleAsync(new GetAllStudentIdCardsQuery(DemoFamilySeeder.DefaultSchoolId));

        var driver1User = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Email == DemoFamilySeeder.DemoCredentials.Driver1Email);
        var driver2User = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Email == DemoFamilySeeder.DemoCredentials.Driver2Email);
        var amitUser = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Email == DemoFamilySeeder.DemoCredentials.Parent2Email);

        var rohanCard = cards.Single(c => c.StudentName == "Rohan Patel");
        var riyaCard = cards.Single(c => c.StudentName == "Riya Patel");

        var scanHandler = new ProcessBarcodeScanCommandHandler(
            db, _barcodeService, _dateTime, broadcaster, NullLogger<ProcessBarcodeScanCommandHandler>.Instance);

        // TEST 3: Wrong Bus -> Driver 1 (Bus 01) attempts to scan Riya Patel (Bus 02)
        var wrongBusResult = await scanHandler.HandleAsync(new ProcessBarcodeScanCommand(
            driver1User.Id, DemoFamilySeeder.DefaultSchoolId, riyaCard.PublicBarcodeToken,
            18.52m, 73.85m, "ANDROID-BUS01", "BOARDING", DateTimeOffset.UtcNow, "127.0.0.1"));

        Assert.False(wrongBusResult.Success);
        Assert.Equal("WRONG_BUS", wrongBusResult.StatusCode);

        // TEST 2: Rohan on Bus 01 & Riya on Bus 02 -> Both succeed with assigned drivers
        var rohanResult = await scanHandler.HandleAsync(new ProcessBarcodeScanCommand(
            driver1User.Id, DemoFamilySeeder.DefaultSchoolId, rohanCard.PublicBarcodeToken,
            18.52m, 73.85m, "ANDROID-BUS01", "BOARDING", DateTimeOffset.UtcNow, "127.0.0.1"));

        var riyaResult = await scanHandler.HandleAsync(new ProcessBarcodeScanCommand(
            driver2User.Id, DemoFamilySeeder.DefaultSchoolId, riyaCard.PublicBarcodeToken,
            18.54m, 73.87m, "ANDROID-BUS02", "BOARDING", DateTimeOffset.UtcNow, "127.0.0.1"));

        Assert.True(rohanResult.Success);
        Assert.Equal("Bus 01", rohanResult.BusNumber);

        Assert.True(riyaResult.Success);
        Assert.Equal("Bus 02", riyaResult.BusNumber);

        var amitNotifications = await new GetParentNotificationsQueryHandler(db)
            .HandleAsync(new GetParentNotificationsQuery(amitUser.Id));
        Assert.Equal(2, amitNotifications.Count);
        Assert.Contains(amitNotifications, n => n.StudentName == "Rohan Patel" && n.BusNumber == "Bus 01");
        Assert.Contains(amitNotifications, n => n.StudentName == "Riya Patel" && n.BusNumber == "Bus 02");
    }

    [Fact]
    public async Task Test4_OnlyChildParent_SureshKulkarni_BoardsBus01AndNotifiesParent()
    {
        await using var db = await CreateSeededDbAsync(nameof(Test4_OnlyChildParent_SureshKulkarni_BoardsBus01AndNotifiesParent));
        var broadcaster = new TestTrackingBroadcaster();
        var cards = await new GetAllStudentIdCardsQueryHandler(db, _barcodeService, _dateTime)
            .HandleAsync(new GetAllStudentIdCardsQuery(DemoFamilySeeder.DefaultSchoolId));

        var driver1User = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Email == DemoFamilySeeder.DemoCredentials.Driver1Email);
        var sureshUser = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Email == DemoFamilySeeder.DemoCredentials.Parent3Email);
        var adityaCard = cards.Single(c => c.StudentName == "Aditya Kulkarni");

        var scanHandler = new ProcessBarcodeScanCommandHandler(
            db, _barcodeService, _dateTime, broadcaster, NullLogger<ProcessBarcodeScanCommandHandler>.Instance);

        var res = await scanHandler.HandleAsync(new ProcessBarcodeScanCommand(
            driver1User.Id, DemoFamilySeeder.DefaultSchoolId, adityaCard.PublicBarcodeToken,
            18.51m, 73.84m, "ANDROID-BUS01", "BOARDING", DateTimeOffset.UtcNow, "127.0.0.1"));

        Assert.True(res.Success);
        Assert.Equal("Aditya Kulkarni", res.StudentName);
        Assert.Equal("Bus 01", res.BusNumber);

        var roster = await new GetDriverBusRosterQueryHandler(db, _dateTime)
            .HandleAsync(new GetDriverBusRosterQuery(driver1User.Id, DemoFamilySeeder.DefaultSchoolId));
        Assert.Equal(4, roster.TotalStudents);
        Assert.Equal(1, roster.BoardedCount);
        Assert.Equal(3, roster.NotBoardedCount);

        var sureshNotifs = await new GetParentNotificationsQueryHandler(db)
            .HandleAsync(new GetParentNotificationsQuery(sureshUser.Id));
        Assert.Single(sureshNotifs);
        Assert.Contains("Aditya Kulkarni", sureshNotifs[0].Message);
    }

    [Fact]
    public async Task Test5And6_DuplicateBoarding_InvalidUuid_UnknownToken_ExpiredOrRevoked_AllRejectedCleanlyAndAudited()
    {
        await using var db = await CreateSeededDbAsync(nameof(Test5And6_DuplicateBoarding_InvalidUuid_UnknownToken_ExpiredOrRevoked_AllRejectedCleanlyAndAudited));
        var broadcaster = new TestTrackingBroadcaster();
        var cards = await new GetAllStudentIdCardsQueryHandler(db, _barcodeService, _dateTime)
            .HandleAsync(new GetAllStudentIdCardsQuery(DemoFamilySeeder.DefaultSchoolId));

        var driver1User = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Email == DemoFamilySeeder.DemoCredentials.Driver1Email);
        var aaravCard = cards.Single(c => c.StudentName == "Aarav Sharma");
        var adityaStudent = await db.Students.IgnoreQueryFilters().SingleAsync(s => s.AdmissionNumber == "ST-2026-005");

        var scanHandler = new ProcessBarcodeScanCommandHandler(
            db, _barcodeService, _dateTime, broadcaster, NullLogger<ProcessBarcodeScanCommandHandler>.Instance);

        // First scan succeeds
        var first = await scanHandler.HandleAsync(new ProcessBarcodeScanCommand(
            driver1User.Id, DemoFamilySeeder.DefaultSchoolId, aaravCard.PublicBarcodeToken,
            18.52m, 73.85m, "ANDROID-BUS01", "BOARDING", DateTimeOffset.UtcNow, "127.0.0.1"));
        Assert.True(first.Success);

        // TEST 5: Duplicate scan on same trip rejected cleanly
        var dup = await scanHandler.HandleAsync(new ProcessBarcodeScanCommand(
            driver1User.Id, DemoFamilySeeder.DefaultSchoolId, aaravCard.PublicBarcodeToken,
            18.52m, 73.85m, "ANDROID-BUS01", "BOARDING", DateTimeOffset.UtcNow, "127.0.0.1"));
        Assert.False(dup.Success);
        Assert.Equal("DUPLICATE_BOARDING", dup.StatusCode);

        // TEST 6a: UUID-shaped string rejected as INVALID_BARCODE (never exposes permanent UUID lookup)
        var uuidAttempt = await scanHandler.HandleAsync(new ProcessBarcodeScanCommand(
            driver1User.Id, DemoFamilySeeder.DefaultSchoolId, adityaStudent.Id.ToString(),
            18.52m, 73.85m, "ANDROID-BUS01", "BOARDING", DateTimeOffset.UtcNow, "127.0.0.1"));
        Assert.False(uuidAttempt.Success);
        Assert.Equal("INVALID_BARCODE", uuidAttempt.StatusCode);

        // TEST 6b: Garbage/corrupted barcode string rejected as INVALID_BARCODE
        var invalidAttempt = await scanHandler.HandleAsync(new ProcessBarcodeScanCommand(
            driver1User.Id, DemoFamilySeeder.DefaultSchoolId, "INVALID!",
            18.52m, 73.85m, "ANDROID-BUS01", "BOARDING", DateTimeOffset.UtcNow, "127.0.0.1"));
        Assert.False(invalidAttempt.Success);
        Assert.Equal("INVALID_BARCODE", invalidAttempt.StatusCode);

        // TEST 6c: Valid syntax unknown token rejected cleanly
        var unknownToken = _barcodeService.GenerateOpaqueToken();
        var unknownAttempt = await scanHandler.HandleAsync(new ProcessBarcodeScanCommand(
            driver1User.Id, DemoFamilySeeder.DefaultSchoolId, unknownToken,
            18.52m, 73.85m, "ANDROID-BUS01", "BOARDING", DateTimeOffset.UtcNow, "127.0.0.1"));
        Assert.False(unknownAttempt.Success);
        Assert.Equal("UNKNOWN_TOKEN", unknownAttempt.StatusCode);

        // TEST 6d: Revoked token rejected cleanly
        var adityaCard = cards.Single(c => c.StudentName == "Aditya Kulkarni");
        adityaStudent.IsBarcodeTokenRevoked = true;
        await db.SaveChangesAsync();
        var revokedAttempt = await scanHandler.HandleAsync(new ProcessBarcodeScanCommand(
            driver1User.Id, DemoFamilySeeder.DefaultSchoolId, adityaCard.PublicBarcodeToken,
            18.52m, 73.85m, "ANDROID-BUS01", "BOARDING", DateTimeOffset.UtcNow, "127.0.0.1"));
        Assert.False(revokedAttempt.Success);
        Assert.Equal("EXPIRED_OR_REVOKED", revokedAttempt.StatusCode);

        // Confirm immutable ScanAuditLogs recorded all 6 attempts (1 CONFIRMED + 5 rejections)
        var scanAudits = await db.ScanAuditLogs.IgnoreQueryFilters().ToListAsync();
        Assert.Equal(6, scanAudits.Count);

        var confirmedEvents = await new GetBoardingAuditLogsQueryHandler(db)
            .HandleAsync(new GetBoardingAuditLogsQuery(DemoFamilySeeder.DefaultSchoolId));
        Assert.Single(confirmedEvents);
        Assert.Single(await db.BoardingEvents.IgnoreQueryFilters().ToListAsync());
    }

    [Fact]
    public async Task Test7And8And9_AuditMetadata_Code128LinearBarcode_AndZeroUuidExposure()
    {
        await using var db = await CreateSeededDbAsync(nameof(Test7And8And9_AuditMetadata_Code128LinearBarcode_AndZeroUuidExposure));
        var broadcaster = new TestTrackingBroadcaster();
        var cards = await new GetAllStudentIdCardsQueryHandler(db, _barcodeService, _dateTime)
            .HandleAsync(new GetAllStudentIdCardsQuery(DemoFamilySeeder.DefaultSchoolId));

        var driver1User = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Email == DemoFamilySeeder.DemoCredentials.Driver1Email);
        var rohan = await db.Students.IgnoreQueryFilters().SingleAsync(s => s.AdmissionNumber == "ST-2026-003");
        var rohanCard = cards.Single(c => c.StudentName == "Rohan Patel");

        // TEST 8 & 9: Every student ID card has opaque Code 128 linear SVG barcode without QR code or permanent UUID
        foreach (var card in cards)
        {
            Assert.Equal("CODE_128", card.BarcodeFormat);
            Assert.True(_barcodeService.IsValidTokenFormat(card.PublicBarcodeToken));
            Assert.False(Guid.TryParse(card.PublicBarcodeToken, out _));

            // Compact Code 128 Set C guarantees thicker bars (~90 modules vs ~209 for alphanumeric)
            var modules = Code128BarcodeGenerator.EncodeModules(card.PublicBarcodeToken);
            Assert.True(modules.Sum() <= 105, $"Expected compact Code 128C module count <= 105, got {modules.Sum()}");

            var svg = Code128BarcodeGenerator.GenerateSvg(card.PublicBarcodeToken);
            Assert.Contains("<svg", svg);
            Assert.Contains("<rect", svg);
            Assert.DoesNotContain(rohan.Id.ToString(), svg, StringComparison.OrdinalIgnoreCase);
        }

        // TEST 7: Scan records UTC timestamp, driver_id, bus_id, gps latitude/longitude, device_id
        var scanHandler = new ProcessBarcodeScanCommandHandler(
            db, _barcodeService, _dateTime, broadcaster, NullLogger<ProcessBarcodeScanCommandHandler>.Instance);

        var response = await scanHandler.HandleAsync(new ProcessBarcodeScanCommand(
            driver1User.Id, DemoFamilySeeder.DefaultSchoolId, rohanCard.PublicBarcodeToken,
            18.531234m, 73.861234m, "PIXEL-7-BUS01", "BOARDING", DateTimeOffset.UtcNow, "10.0.2.2"));

        Assert.True(response.Success);

        // Verify scanner response JSON exposes ZERO permanent internal UUIDs
        var serialized = JsonSerializer.Serialize(response);
        Assert.DoesNotContain(rohan.Id.ToString(), serialized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(rohan.ParentId!.Value.ToString(), serialized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(rohan.BusId!.Value.ToString(), serialized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(driver1User.Id.ToString(), serialized, StringComparison.OrdinalIgnoreCase);

        var boardingRecord = await db.BoardingEvents.IgnoreQueryFilters().SingleAsync(e => e.StudentId == rohan.Id);
        Assert.Equal("BOARDING", boardingRecord.EventType);
        Assert.Equal("CONFIRMED", boardingRecord.ScanStatus);
        Assert.Equal(18.531234m, boardingRecord.Latitude);
        Assert.Equal(73.861234m, boardingRecord.Longitude);
        Assert.Equal("PIXEL-7-BUS01", boardingRecord.DeviceId);
        Assert.NotNull(boardingRecord.DriverId);
        Assert.NotEqual(Guid.Empty, boardingRecord.BusId);
    }

    [Fact]
    public async Task OfflineSync_ValidatesEachQueuedScanIndependently_RejectsWrongBusAndDuplicates()
    {
        await using var db = await CreateSeededDbAsync(nameof(OfflineSync_ValidatesEachQueuedScanIndependently_RejectsWrongBusAndDuplicates));
        var broadcaster = new TestTrackingBroadcaster();
        var cards = await new GetAllStudentIdCardsQueryHandler(db, _barcodeService, _dateTime)
            .HandleAsync(new GetAllStudentIdCardsQuery(DemoFamilySeeder.DefaultSchoolId));

        var driver1User = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Email == DemoFamilySeeder.DemoCredentials.Driver1Email);
        var aaravCard = cards.Single(c => c.StudentName == "Aarav Sharma");
        var riyaCard = cards.Single(c => c.StudentName == "Riya Patel"); // Bus 02!

        var scanHandler = new ProcessBarcodeScanCommandHandler(
            db, _barcodeService, _dateTime, broadcaster, NullLogger<ProcessBarcodeScanCommandHandler>.Instance);
        var syncHandler = new SyncOfflineBarcodeScansCommandHandler(scanHandler);

        var batch = new OfflineBarcodeSyncRequest(new[]
        {
            new OfflineBarcodeScanItem("local-1", aaravCard.PublicBarcodeToken, 18.52m, 73.85m, "OFFLINE-DEV", "BOARDING", DateTimeOffset.UtcNow.AddMinutes(-3)),
            new OfflineBarcodeScanItem("local-2", aaravCard.PublicBarcodeToken, 18.52m, 73.85m, "OFFLINE-DEV", "BOARDING", DateTimeOffset.UtcNow.AddMinutes(-2)),
            new OfflineBarcodeScanItem("local-3", riyaCard.PublicBarcodeToken, 18.52m, 73.85m, "OFFLINE-DEV", "BOARDING", DateTimeOffset.UtcNow.AddMinutes(-1))
        });

        var results = await syncHandler.HandleAsync(new SyncOfflineBarcodeScansCommand(
            driver1User.Id, DemoFamilySeeder.DefaultSchoolId, batch.Scans, "127.0.0.1"));

        Assert.Equal(3, results.Count);
        Assert.True(results[0].Success);
        Assert.Equal("local-1", results[0].LocalScanId);

        Assert.False(results[1].Success);
        Assert.Equal("DUPLICATE_BOARDING", results[1].StatusCode);
        Assert.Equal("local-2", results[1].LocalScanId);

        Assert.False(results[2].Success);
        Assert.Equal("WRONG_BUS", results[2].StatusCode);
        Assert.Equal("local-3", results[2].LocalScanId);
    }

    [Fact]
    public async Task ReachedSchool_CompletesMorningTripAndResetsEveningRosterToZero_AllowingEveningRescan()
    {
        await using var db = await CreateSeededDbAsync(nameof(ReachedSchool_CompletesMorningTripAndResetsEveningRosterToZero_AllowingEveningRescan));
        var broadcaster = new TestTrackingBroadcaster();
        var cards = await new GetAllStudentIdCardsQueryHandler(db, _barcodeService, _dateTime)
            .HandleAsync(new GetAllStudentIdCardsQuery(DemoFamilySeeder.DefaultSchoolId));

        var driver1User = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Email == DemoFamilySeeder.DemoCredentials.Driver1Email);
        var aaravCard = cards.Single(c => c.StudentName == "Aarav Sharma");
        var ananyaCard = cards.Single(c => c.StudentName == "Ananya Sharma");

        var scanHandler = new ProcessBarcodeScanCommandHandler(
            db, _barcodeService, _dateTime, broadcaster, NullLogger<ProcessBarcodeScanCommandHandler>.Instance);
        var rosterHandler = new GetDriverBusRosterQueryHandler(db, _dateTime);
        var reachedSchoolHandler = new CompleteShiftAndStartNextTripCommandHandler(
            db, _dateTime, broadcaster, rosterHandler);

        // 1. Morning boarding scans
        var m1 = await scanHandler.HandleAsync(new ProcessBarcodeScanCommand(
            driver1User.Id, DemoFamilySeeder.DefaultSchoolId, aaravCard.PublicBarcodeToken,
            18.52m, 73.85m, "DEV-MORNING", "BOARDING", DateTimeOffset.UtcNow, "127.0.0.1"));
        Assert.True(m1.Success);

        // 2. Driver clicks Reached School -> completes Morning trip & opens Evening trip with 0/4
        var shiftResult = await reachedSchoolHandler.HandleAsync(
            new CompleteShiftAndStartNextTripCommand(driver1User.Id, DemoFamilySeeder.DefaultSchoolId, "Morning", 18.53m, 73.86m));

        Assert.True(shiftResult.Success);
        Assert.Equal("Morning", shiftResult.CompletedShift);
        Assert.Equal("Evening", shiftResult.ActiveShift);
        Assert.Equal(0, shiftResult.FreshRoster.BoardedCount);
        Assert.Equal(4, shiftResult.FreshRoster.NotBoardedCount);

        // 3. Evening boarding scan for same child (Aarav) + Ananya both succeed cleanly on new Evening trip!
        var e1 = await scanHandler.HandleAsync(new ProcessBarcodeScanCommand(
            driver1User.Id, DemoFamilySeeder.DefaultSchoolId, aaravCard.PublicBarcodeToken,
            18.53m, 73.86m, "DEV-EVENING", "BOARDING", DateTimeOffset.UtcNow, "127.0.0.1"));
        var e2 = await scanHandler.HandleAsync(new ProcessBarcodeScanCommand(
            driver1User.Id, DemoFamilySeeder.DefaultSchoolId, ananyaCard.PublicBarcodeToken,
            18.53m, 73.86m, "DEV-EVENING", "BOARDING", DateTimeOffset.UtcNow, "127.0.0.1"));

        Assert.True(e1.Success);
        Assert.True(e2.Success);

        var eveningRoster = await rosterHandler.HandleAsync(new GetDriverBusRosterQuery(driver1User.Id, DemoFamilySeeder.DefaultSchoolId));
        Assert.Equal(2, eveningRoster.BoardedCount);
        Assert.Equal(3, await db.BoardingEvents.IgnoreQueryFilters().CountAsync()); // 1 morning + 2 evening preserved
    }

    [Fact]
    public async Task WrongBusScan_MixUpShowsFullStudentInfo_UsualBus_AndUsualDriverPhone()
    {
        await using var db = await CreateSeededDbAsync(nameof(WrongBusScan_MixUpShowsFullStudentInfo_UsualBus_AndUsualDriverPhone));
        var broadcaster = new TestTrackingBroadcaster();
        var cards = await new GetAllStudentIdCardsQueryHandler(db, _barcodeService, _dateTime)
            .HandleAsync(new GetAllStudentIdCardsQuery(DemoFamilySeeder.DefaultSchoolId));

        var driver1User = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Email == DemoFamilySeeder.DemoCredentials.Driver1Email);
        var riyaCard = cards.Single(c => c.StudentName == "Riya Patel"); // Riya is on Bus 02 (Vikram Deshmukh, +919822090002)

        var scanHandler = new ProcessBarcodeScanCommandHandler(
            db, _barcodeService, _dateTime, broadcaster, NullLogger<ProcessBarcodeScanCommandHandler>.Instance);

        // Bus 01 driver scans Bus 02 student without stop override -> blocked as WRONG_BUS with full info & driver contact
        var res = await scanHandler.HandleAsync(new ProcessBarcodeScanCommand(
            driver1User.Id, DemoFamilySeeder.DefaultSchoolId, riyaCard.PublicBarcodeToken,
            18.52m, 73.85m, "DEV-MIXUP", "BOARDING", DateTimeOffset.UtcNow, "127.0.0.1"));

        Assert.False(res.Success);
        Assert.Equal("WRONG_BUS", res.StatusCode);
        Assert.Equal("Riya Patel", res.StudentName);
        Assert.Equal("ST-2026-004", res.AdmissionNumber);
        Assert.Equal("Amit Patel", res.ParentName);
        Assert.Equal("Bus 02", res.UsualBusNumber);
        Assert.Equal("Vikram Deshmukh", res.UsualDriverName);
        Assert.Equal("+919822090002", res.UsualDriverPhone);
        Assert.False(res.IsStopOverrideActive);
    }

    [Fact]
    public async Task ParentStopChange_AcrossDifferentBus_AllowsTargetBusScanWithStopCoords_AndUpdatesBothRosters()
    {
        await using var db = await CreateSeededDbAsync(nameof(ParentStopChange_AcrossDifferentBus_AllowsTargetBusScanWithStopCoords_AndUpdatesBothRosters));
        var broadcaster = new TestTrackingBroadcaster();

        var parent1User = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Email == DemoFamilySeeder.DemoCredentials.Parent1Email);
        var driver1User = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Email == DemoFamilySeeder.DemoCredentials.Driver1Email);
        var driver2User = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Email == DemoFamilySeeder.DemoCredentials.Driver2Email);
        var aarav = await db.Students.IgnoreQueryFilters().SingleAsync(s => s.AdmissionNumber == "ST-2026-001"); // Usual: Bus 01

        var cards = await new GetAllStudentIdCardsQueryHandler(db, _barcodeService, _dateTime)
            .HandleAsync(new GetAllStudentIdCardsQuery(DemoFamilySeeder.DefaultSchoolId));
        var aaravCard = cards.Single(c => c.StudentName == "Aarav Sharma");

        // 1. Parent fetches school-wide bus stop options and picks Baner Road Stop (#1 on Bus 02)
        var stopOptions = await new GetParentStopOptionsQueryHandler(db)
            .HandleAsync(new GetParentStopOptionsQuery(DemoFamilySeeder.DefaultSchoolId));

        Assert.Contains(stopOptions, o => o.BusNumber == "Bus 01");
        var bus02Stop = stopOptions.Single(o => o.BusNumber == "Bus 02" && o.StopName == "Baner Road Stop");

        var changeResult = await new ChangeStudentStopCommandHandler(db, _dateTime).HandleAsync(
            new ChangeStudentStopCommand(
                parent1User.Id,
                DemoFamilySeeder.DefaultSchoolId,
                aarav.Id,
                bus02Stop.StopId,
                "Morning",
                "Mother picking up from Baner"));

        Assert.True(changeResult.Success);
        Assert.True(changeResult.IsCrossBusTransfer);
        Assert.Equal("Bus 01", changeResult.UsualBusNumber);
        Assert.Equal("Bus 02", changeResult.TargetBusNumber);
        Assert.Equal(1, changeResult.StopNumber);
        Assert.Equal(18.5590000m, changeResult.Latitude);
        Assert.Equal(73.7868000m, changeResult.Longitude);

        // 2. Driver 2 (Bus 02) scans Aarav -> ALLOWED with full usual info + Stop #, Name & Coordinates note
        var scanHandler = new ProcessBarcodeScanCommandHandler(
            db, _barcodeService, _dateTime, broadcaster, NullLogger<ProcessBarcodeScanCommandHandler>.Instance);

        var scanBus2 = await scanHandler.HandleAsync(new ProcessBarcodeScanCommand(
            driver2User.Id, DemoFamilySeeder.DefaultSchoolId, aaravCard.PublicBarcodeToken,
            18.559m, 73.786m, "DEV-BUS2", "BOARDING", DateTimeOffset.UtcNow, "127.0.0.1"));

        Assert.True(scanBus2.Success);
        Assert.Equal("BOARDED", scanBus2.StatusCode);
        Assert.Equal("Bus 02", scanBus2.BusNumber);
        Assert.Equal("Bus 01", scanBus2.UsualBusNumber);
        Assert.Equal("Ramesh Pawar", scanBus2.UsualDriverName);
        Assert.Equal("+919822090001", scanBus2.UsualDriverPhone);
        Assert.True(scanBus2.IsStopOverrideActive);
        Assert.Equal("Bus 02", scanBus2.OverrideTargetBusNumber);
        Assert.Equal("Baner Road Stop", scanBus2.OverrideStopName);
        Assert.Equal(1, scanBus2.OverrideStopNumber);
        Assert.Equal(18.5590000m, scanBus2.OverrideStopLatitude);
        Assert.Equal(73.7868000m, scanBus2.OverrideStopLongitude);

        // 3. Scanning Aarav on original Bus 01 now alerts Driver 1 with the active Bus 02 stop override
        var scanBus1 = await scanHandler.HandleAsync(new ProcessBarcodeScanCommand(
            driver1User.Id, DemoFamilySeeder.DefaultSchoolId, aaravCard.PublicBarcodeToken,
            18.515m, 73.816m, "DEV-BUS1", "BOARDING", DateTimeOffset.UtcNow, "127.0.0.1"));

        Assert.False(scanBus1.Success);
        Assert.Equal("WRONG_BUS", scanBus1.StatusCode);
        Assert.True(scanBus1.IsStopOverrideActive);
        Assert.Equal("Bus 02", scanBus1.OverrideTargetBusNumber);

        // 4. Verify both Driver rosters reflect transfer-in on Bus 02 (total=2, boarded=1) and transfer-out on Bus 01 (total=3)
        var rosterHandler = new GetDriverBusRosterQueryHandler(db, _dateTime);
        var bus2Roster = await rosterHandler.HandleAsync(new GetDriverBusRosterQuery(driver2User.Id, DemoFamilySeeder.DefaultSchoolId));
        var bus1Roster = await rosterHandler.HandleAsync(new GetDriverBusRosterQuery(driver1User.Id, DemoFamilySeeder.DefaultSchoolId));

        Assert.Equal(2, bus2Roster.TotalStudents);
        var aaravOnBus2 = bus2Roster.Students.Single(s => s.AdmissionNumber == "ST-2026-001");
        Assert.True(aaravOnBus2.IsTemporaryTransferIn);
        Assert.Equal("BOARDED", aaravOnBus2.BoardingStatus);
        Assert.Equal(1, aaravOnBus2.StopSequence);
        Assert.Equal(18.5590000m, aaravOnBus2.StopLatitude);
        Assert.Equal("+919822090001", aaravOnBus2.UsualDriverPhone);

        Assert.Equal(3, bus1Roster.TotalStudents);
        var aaravOnBus1 = bus1Roster.Students.Single(s => s.AdmissionNumber == "ST-2026-001");
        Assert.True(aaravOnBus1.IsTransferredOutToday);
        Assert.Equal("TRANSFERRED", aaravOnBus1.BoardingStatus);
        Assert.Equal("Bus 02", aaravOnBus1.TargetBusNumber);
        Assert.Equal("+919822090002", aaravOnBus1.TargetDriverPhone);
    }
}
