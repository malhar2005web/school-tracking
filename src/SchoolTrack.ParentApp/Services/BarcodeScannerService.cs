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
                    Formats = ZXing.Net.Maui.BarcodeFormat.Code128,
                    AutoRotate = true,
                    Multiple = false,
                    TryHarder = true,
                    TryInverted = true,
                    CameraResolutionSelector = available =>
                        available?.OrderBy(r => Math.Abs((r.Width * r.Height) - (1280 * 720))).FirstOrDefault()
                        ?? available?.FirstOrDefault() ?? default
                },
                ZoomFactor = 1.0f,
                HorizontalOptions = LayoutOptions.Fill,
                VerticalOptions = LayoutOptions.Fill
            };

#if ANDROID
            void ApplyAndroidCameraTuning(float zoomRatio)
            {
                try
                {
                    var handler = reader.Handler;
                    if (handler == null) return;

                    var cmField = handler.GetType().GetField("cameraManager",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)
                        ?? handler.GetType().BaseType?.GetField("cameraManager",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);

                    var cameraManager = cmField?.GetValue(handler);
                    if (cameraManager == null) return;

                    // Keep full uncropped camera field of view (FitCenter) when zoomed out at 1.0x
                    var previewField = cameraManager.GetType().GetField("_cameraPreview",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                    if (previewField?.GetValue(cameraManager) is AndroidX.Camera.View.PreviewView previewView)
                    {
                        previewView.SetScaleType(AndroidX.Camera.View.PreviewView.ScaleType.FitCenter);
                    }

                    // Apply true optical/digital CameraX zoom ratio (1.0x, 1.5x, 2.0x, 2.5x)
                    var cameraField = cameraManager.GetType().GetField("_camera",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                    if (cameraField?.GetValue(cameraManager) is AndroidX.Camera.Core.ICamera camera)
                    {
                        var zoomState = camera.CameraInfo?.ZoomState?.Value as AndroidX.Camera.Core.IZoomState;
                        var minZ = zoomState?.MinZoomRatio ?? 1.0f;
                        var maxZ = zoomState?.MaxZoomRatio ?? 4.0f;
                        var clamped = Math.Clamp(zoomRatio, minZ, maxZ);
                        camera.CameraControl?.SetZoomRatio(clamped);
                    }
                }
                catch
                {
                    // Fallback gracefully to MAUI ZoomFactor
                }
            }
#endif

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

            var zoomButtons = new HorizontalStackLayout
            {
                Spacing = 8,
                HorizontalOptions = LayoutOptions.Center
            };

            var zoomBtnsList = new List<(Button Btn, float Factor)>();
            void UpdateZoomStyles(float activeFactor)
            {
                foreach (var (btn, factor) in zoomBtnsList)
                {
                    var isActive = Math.Abs(factor - activeFactor) < 0.05f;
                    btn.BackgroundColor = isActive ? Color.FromArgb("#0C6B55") : Color.FromArgb("#33FFFFFF");
                    btn.FontAttributes = isActive ? FontAttributes.Bold : FontAttributes.None;
                }
            }

            foreach (var z in new[] { 1.0f, 1.5f, 2.0f, 2.5f })
            {
                var factor = z;
                var zBtn = new Button
                {
                    Text = $"{factor:0.0}x",
                    TextColor = Colors.White,
                    FontSize = 12,
                    CornerRadius = 16,
                    Padding = new Thickness(12, 6),
                    MinimumHeightRequest = 34
                };
                zBtn.Clicked += (_, _) =>
                {
                    try
                    {
                        reader.ZoomFactor = factor;
#if ANDROID
                        ApplyAndroidCameraTuning(factor);
#endif
                        UpdateZoomStyles(factor);
                    }
                    catch { }
                };
                zoomBtnsList.Add((zBtn, factor));
                zoomButtons.Children.Add(zBtn);
            }
            UpdateZoomStyles(1.0f);

            var tapToFocus = new TapGestureRecognizer();
            tapToFocus.Tapped += (_, _) =>
            {
                try { reader.AutoFocus(); } catch { }
            };
            reader.GestureRecognizers.Add(tapToFocus);

            modalPage.Appearing += async (_, _) =>
            {
                // Apply uncropped normal 1.0x camera preview once CameraX initializes
                await Task.Delay(350);
#if ANDROID
                ApplyAndroidCameraTuning(1.0f);
#endif
            };

            var guideFrame = new Border
            {
                InputTransparent = true,
                Stroke = Color.FromArgb("#A1F3D7"),
                StrokeThickness = 3,
                BackgroundColor = Colors.Transparent,
                HeightRequest = 180,
                WidthRequest = 320,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center,
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 18 },
                Content = new BoxView
                {
                    Color = Color.FromArgb("#8010B981"),
                    HeightRequest = 2,
                    HorizontalOptions = LayoutOptions.Fill,
                    VerticalOptions = LayoutOptions.Center,
                    Margin = new Thickness(12, 0)
                }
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
                        Text = "Hold ID card comfortably in frame • Tap screen to focus • Pinch or use zoom pills",
                        FontSize = 12,
                        TextColor = Color.FromArgb("#E1E0FF"),
                        HorizontalTextAlignment = TextAlignment.Center
                    }
                }
            };

            var bottomBar = new VerticalStackLayout
            {
                Spacing = 12,
                Padding = new Thickness(20, 14, 20, 30),
                BackgroundColor = Color.FromArgb("#AA181930"),
                HorizontalOptions = LayoutOptions.Fill,
                VerticalOptions = LayoutOptions.End,
                Children =
                {
                    zoomButtons,
                    new HorizontalStackLayout
                    {
                        Spacing = 14,
                        HorizontalOptions = LayoutOptions.Center,
                        Children = { torchBtn, cancelBtn }
                    }
                }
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
