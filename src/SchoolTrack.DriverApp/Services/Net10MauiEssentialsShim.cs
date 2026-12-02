#if !(ANDROID || WINDOWS || IOS || MACCATALYST)
using System.Collections.Concurrent;

namespace Microsoft.Maui.Storage
{
    public interface IPreferences
    {
        T Get<T>(string key, T defaultValue);
        void Set<T>(string key, T value);
        void Remove(string key);
    }

    public static class Preferences
    {
        private sealed class InMemoryPreferences : IPreferences
        {
            private readonly ConcurrentDictionary<string, object?> _store = new();
            public T Get<T>(string key, T defaultValue) =>
                _store.TryGetValue(key, out var val) && val is T typed ? typed : defaultValue;
            public void Set<T>(string key, T value) => _store[key] = value;
            public void Remove(string key) => _store.TryRemove(key, out _);
        }

        public static IPreferences Default { get; } = new InMemoryPreferences();
    }
}

namespace Microsoft.Maui.ApplicationModel
{
    public enum PermissionStatus { Unknown, Denied, Disabled, Granted, Restricted, Limited }

    public static class Permissions
    {
        public class BasePermission { }
        public sealed class LocationWhenInUse : BasePermission { }
        public sealed class Camera : BasePermission { }

        public static Task<PermissionStatus> CheckStatusAsync<TPermission>() where TPermission : BasePermission, new()
            => Task.FromResult(PermissionStatus.Granted);

        public static Task<PermissionStatus> RequestAsync<TPermission>() where TPermission : BasePermission, new()
            => Task.FromResult(PermissionStatus.Granted);
    }
}

namespace Microsoft.Maui.Devices.Sensors
{
    public enum GeolocationAccuracy { Default, Lowest, Low, Medium, High, Best }

    public sealed class GeolocationRequest
    {
        public GeolocationAccuracy DesiredAccuracy { get; set; }
        public TimeSpan Timeout { get; set; }
        public GeolocationRequest() { }
        public GeolocationRequest(GeolocationAccuracy accuracy, TimeSpan timeout)
        {
            DesiredAccuracy = accuracy;
            Timeout = timeout;
        }
    }

    public sealed class Location
    {
        public double Latitude { get; set; }
        public double Longitude { get; set; }
        public double? Accuracy { get; set; }
        public double? Speed { get; set; }
        public double? Course { get; set; }
    }

    public interface IGeolocation
    {
        Task<Location?> GetLastKnownLocationAsync();
        Task<Location?> GetLocationAsync(GeolocationRequest request, CancellationToken cancelToken = default);
    }

    public static class Geolocation
    {
        private sealed class StubGeolocation : IGeolocation
        {
            public Task<Location?> GetLastKnownLocationAsync() => Task.FromResult<Location?>(null);
            public Task<Location?> GetLocationAsync(GeolocationRequest request, CancellationToken cancelToken = default)
                => Task.FromResult<Location?>(null);
        }

        public static IGeolocation Default { get; } = new StubGeolocation();
    }
}
#endif
