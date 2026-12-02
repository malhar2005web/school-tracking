using System.Text.Json;
using SchoolTrack.Shared.DTOs.Boarding;

namespace SchoolTrack.DriverApp.Services;

/// <summary>
/// Safe local persistence queue for offline barcode scans.
/// Pending scans are NEVER marked confirmed locally — they remain Pending Verification until validated by the server.
/// </summary>
public sealed class OfflineBarcodeQueueService
{
    private readonly string _storagePath;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public OfflineBarcodeQueueService()
    {
#if ANDROID || WINDOWS || IOS || MACCATALYST
        _storagePath = Path.Combine(FileSystem.AppDataDirectory, "pending_barcode_scans.json");
#else
        _storagePath = Path.Combine(Path.GetTempPath(), "schooltrack_pending_barcode_scans.json");
#endif
    }

    public async Task<List<OfflineBarcodeScanItem>> GetPendingAsync()
    {
        await _gate.WaitAsync();
        try
        {
            if (!File.Exists(_storagePath)) return new List<OfflineBarcodeScanItem>();
            var json = await File.ReadAllTextAsync(_storagePath);
            return JsonSerializer.Deserialize<List<OfflineBarcodeScanItem>>(json) ?? new List<OfflineBarcodeScanItem>();
        }
        catch
        {
            return new List<OfflineBarcodeScanItem>();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task EnqueueAsync(OfflineBarcodeScanItem item)
    {
        await _gate.WaitAsync();
        try
        {
            var items = new List<OfflineBarcodeScanItem>();
            if (File.Exists(_storagePath))
            {
                var existingJson = await File.ReadAllTextAsync(_storagePath);
                items = JsonSerializer.Deserialize<List<OfflineBarcodeScanItem>>(existingJson) ?? new List<OfflineBarcodeScanItem>();
            }
            items.Add(item);
            await File.WriteAllTextAsync(_storagePath, JsonSerializer.Serialize(items));
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task RemoveByIdsAsync(IEnumerable<string> processedLocalIds)
    {
        var removeSet = processedLocalIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
        await _gate.WaitAsync();
        try
        {
            if (!File.Exists(_storagePath)) return;
            var json = await File.ReadAllTextAsync(_storagePath);
            var items = JsonSerializer.Deserialize<List<OfflineBarcodeScanItem>>(json) ?? new List<OfflineBarcodeScanItem>();
            items.RemoveAll(x => removeSet.Contains(x.LocalScanId));
            await File.WriteAllTextAsync(_storagePath, JsonSerializer.Serialize(items));
        }
        finally
        {
            _gate.Release();
        }
    }
}
