namespace SchoolTrack.DriverApp.Services;

public sealed record BarcodeCaptureResult(
    bool Success,
    bool Cancelled,
    bool PermissionDenied,
    string? BarcodeToken,
    decimal? Latitude,
    decimal? Longitude,
    string DeviceId,
    string? ErrorMessage);

public interface IBarcodeScannerService
{
    Task<BarcodeCaptureResult> ScanStudentBarcodeAsync();
    Task<(decimal? Latitude, decimal? Longitude, string DeviceId)> CaptureLocationAndDeviceAsync();
}

public sealed class BarcodeScannerService : IBarcodeScannerService
{
    public async Task<BarcodeCaptureResult> ScanStudentBarcodeAsync()
    {
#if ANDROID || WINDOWS || IOS || MACCATALYST
        var cameraStatus = await Permissions.CheckStatusAsync<Permissions.Camera>();
        if (cameraStatus != PermissionStatus.Granted)
        {
            cameraStatus = await Permissions.RequestAsync<Permissions.Camera>();
        }

        if (cameraStatus != PermissionStatus.Granted)
        {
            var (_, _, devId) = await CaptureLocationAndDeviceAsync();
            return new BarcodeCaptureResult(
                Success: false,
                Cancelled: false,
                PermissionDenied: true,
                BarcodeToken: null,
                Latitude: null,
                Longitude: null,
                DeviceId: devId,
                ErrorMessage: "Camera permission was denied. Please grant Camera access in Android Settings to scan student ID barcodes.");
        }

        var tcs = new TaskCompletionSource<string?>();

        await MainThread.InvokeOnMainThreadAsync(async () =>
        {
            var windowPage = Application.Current?.Windows.FirstOrDefault()?.Page;
            if (windowPage == null)
            {
                tcs.TrySetResult(null);
                return;
            }

            var reader = new ZXing.Net.Maui.Controls.CameraBarcodeReaderView
            {
                Options = new ZXing.Net.Maui.BarcodeReaderOptions
                {
                    Formats = ZXing.Net.Maui.BarcodeFormat.Code128 |
                              ZXing.Net.Maui.BarcodeFormat.Code39 |
                              ZXing.Net.Maui.BarcodeFormat.Code93,
                    AutoRotate = true,
                    Multiple = false
                },
                HorizontalOptions = LayoutOptions.Fill,
                VerticalOptions = LayoutOptions.Fill
            };

            bool handled = false;
            var modalPage = new ContentPage
            {
                Title = "Scan Student ID",
                BackgroundColor = Colors.Black
            };

            reader.BarcodesDetected += (s, e) =>
            {
                if (handled) return;
                var value = e.Results?.FirstOrDefault()?.Value?.Trim();
                if (!string.IsNullOrWhiteSpace(value))
                {
                    handled = true;
                    MainThread.BeginInvokeOnMainThread(async () =>
                    {
                        reader.IsDetecting = false;
                        await windowPage.Navigation.PopModalAsync(animated: true);
                        tcs.TrySetResult(value);
                    });
                }
            };

            var torchBtn = new Button
            {
                Text = "Flashlight",
                BackgroundColor = Color.FromArgb("#33FFFFFF"),
                TextColor = Colors.White,
                CornerRadius = 20,
                Padding = new Thickness(16, 8)
            };
            torchBtn.Clicked += (_, _) => reader.IsTorchOn = !reader.IsTorchOn;

            var cancelBtn = new Button
            {
                Text = "Cancel",
                BackgroundColor = Color.FromArgb("#BA1A1A"),
                TextColor = Colors.White,
                CornerRadius = 20,
                Padding = new Thickness(18, 8)
            };
            cancelBtn.Clicked += async (_, _) =>
            {
                if (!handled)
                {
                    handled = true;
                    reader.IsDetecting = false;
                    await windowPage.Navigation.PopModalAsync(animated: true);
                    tcs.TrySetResult(null);
                }
            };

            var guideFrame = new Border
            {
                Stroke = Color.FromArgb("#A1F3D7"),
                StrokeThickness = 3,
                BackgroundColor = Colors.Transparent,
                HeightRequest = 140,
                WidthRequest = 300,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center,
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 16 }
            };

            var topBanner = new VerticalStackLayout
            {
                Padding = new Thickness(20, 44, 20, 12),
                BackgroundColor = Color.FromArgb("#AA181930"),
                VerticalOptions = LayoutOptions.Start,
                Children =
                {
                    new Label
                    {
                        Text = "Scan Student ID Barcode",
                        FontSize = 18,
                        FontAttributes = FontAttributes.Bold,
                        TextColor = Colors.White,
                        HorizontalTextAlignment = TextAlignment.Center
                    },
                    new Label
                    {
                        Text = "Align the horizontal Code 128 barcode lines inside the frame",
                        FontSize = 12,
                        TextColor = Color.FromArgb("#E1E0FF"),
                        HorizontalTextAlignment = TextAlignment.Center
                    }
                }
            };

            var bottomBar = new HorizontalStackLayout
            {
                Spacing = 14,
                Padding = new Thickness(20, 16, 20, 32),
                BackgroundColor = Color.FromArgb("#AA181930"),
                HorizontalOptions = LayoutOptions.Fill,
                VerticalOptions = LayoutOptions.End,
                Children = { torchBtn, cancelBtn }
            };

            var rootGrid = new Grid();
            rootGrid.Children.Add(reader);
            rootGrid.Children.Add(guideFrame);
            rootGrid.Children.Add(topBanner);
            rootGrid.Children.Add(bottomBar);

            modalPage.Content = rootGrid;
            await windowPage.Navigation.PushModalAsync(modalPage, animated: true);
        });

        var decodedToken = await tcs.Task;
        var (lat, lng, deviceId) = await CaptureLocationAndDeviceAsync();

        if (string.IsNullOrWhiteSpace(decodedToken))
        {
            return new BarcodeCaptureResult(
                Success: false,
                Cancelled: true,
                PermissionDenied: false,
                BarcodeToken: null,
                Latitude: lat,
                Longitude: lng,
                DeviceId: deviceId,
                ErrorMessage: "Barcode scan cancelled.");
        }

        return new BarcodeCaptureResult(
            Success: true,
            Cancelled: false,
            PermissionDenied: false,
            BarcodeToken: decodedToken,
            Latitude: lat,
            Longitude: lng,
            DeviceId: deviceId,
            ErrorMessage: null);
#else
        await Task.CompletedTask;
        return new BarcodeCaptureResult(false, false, false, null, null, null, Environment.MachineName, "Camera scanner requires MAUI mobile device.");
#endif
    }

    public async Task<(decimal? Latitude, decimal? Longitude, string DeviceId)> CaptureLocationAndDeviceAsync()
    {
#if ANDROID || WINDOWS || IOS || MACCATALYST
        var installId = Preferences.Default.Get("ST_DeviceInstallId", string.Empty);
        if (string.IsNullOrWhiteSpace(installId))
        {
            installId = $"{DeviceInfo.Current.Platform}-{DeviceInfo.Current.Model}-{Guid.NewGuid().ToString("N")[..8]}";
            Preferences.Default.Set("ST_DeviceInstallId", installId);
        }

        decimal? lat = null;
        decimal? lng = null;

        try
        {
            var locStatus = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
            if (locStatus != PermissionStatus.Granted)
            {
                locStatus = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
            }

            if (locStatus == PermissionStatus.Granted)
            {
                var loc = await Geolocation.Default.GetLocationAsync(
                    new GeolocationRequest(GeolocationAccuracy.High, TimeSpan.FromSeconds(4)));
                loc ??= await Geolocation.Default.GetLastKnownLocationAsync();

                if (loc != null)
                {
                    lat = Math.Round((decimal)loc.Latitude, 7);
                    lng = Math.Round((decimal)loc.Longitude, 7);
                }
            }
        }
        catch
        {
            // Device GPS unavailable; never invent hardcoded coordinates
        }

        return (lat, lng, installId);
#else
        await Task.CompletedTask;
        return (null, null, Environment.MachineName);
#endif
    }
}
