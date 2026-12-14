using SchoolTrack.DriverApp.Models;
using SchoolTrack.Shared.DTOs.Boarding;
using SchoolTrack.Shared.DTOs.Routes;

namespace SchoolTrack.DriverApp.Services;

public interface IDriverApiClient
{
    Task<DriverSession?> LoginAsync(string licenseNumber, string pin);
    Task<DriverSession?> LoginWithEmailAsync(string email, string password);
    Task<DriverBusRosterDto?> GetLiveBusRosterAsync();
    Task<BarcodeScanResponseDto?> ScanStudentBarcodeAsync(BarcodeScanRequest request);
    Task<List<BarcodeScanResponseDto>> SyncOfflineBarcodeScansAsync(OfflineBarcodeSyncRequest request);
    Task<ReachedSchoolResponseDto?> MarkReachedSchoolAsync(string? currentShift = null, decimal? latitude = null, decimal? longitude = null);
    Task<DriverActiveRouteModel?> GetActiveRouteAsync(Guid busId, string shift = "Morning");
    Task<List<DriverManifestStudentModel>> GetStudentManifestAsync(Guid tripId, string shift = "Morning");
    Task<bool> ManualCheckInStudentAsync(Guid tripId, Guid studentId, string reason);
    Task<bool> ManualDeboardStudentAsync(Guid tripId, Guid studentId, string reason);
    Task<bool> MarkStudentAbsentAsync(Guid tripId, Guid studentId, string reason);
    Task<bool> CompleteStopAsync(Guid tripId, Guid stopId);
    Task<bool> CompleteTripAsync(Guid tripId);
    Task<bool> BroadcastDelayAsync(Guid tripId, BroadcastDelayRequest request);
    Task<bool> SubmitPreTripChecklistAsync(Guid busId, DriverPreTripChecklist checklist);
    Task<bool> TriggerEmergencySosAsync(DriverSosAlertRequest request);
    Task<DriverLiveGpsResponseDto?> SendLiveGpsAsync(DriverLiveGpsRequest request);
    Task<DriverRemainingRouteDto?> ReoptimizeRemainingRouteAsync(DriverRemainingRouteOptimizeRequest request);
}

