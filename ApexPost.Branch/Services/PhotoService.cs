using System.Globalization;

namespace ApexPost.Branch.Services;

/// <summary>A photo saved for an intake: where it is and how big the file is (decision D2).</summary>
public sealed record SavedPhoto(string Path, long Bytes, string SettingText);

/// <summary>
/// Takes the intake photo with MediaPicker and copies it under FileSystem.AppDataDirectory/intake-photos (private to
/// the app). Size and quality come from Settings (D2). Windows fallback: where the camera can't be opened by
/// MediaPicker (or the PC has no webcam), the user picks an existing photo file instead.
/// </summary>
public sealed class PhotoService(AppSettings settings, MeasurementLog measurements)
{
    public static string PhotoFolder => Path.Combine(FileSystem.Current.AppDataDirectory, "intake-photos");

    public bool IsCaptureSupported => MediaPicker.Default.IsCaptureSupported;

    /// <summary>
    /// Takes a photo with the camera, or lets the user pick an existing photo file when <paramref name="fromFile"/>
    /// is true or the device has no camera support; null when the user cancelled.
    /// </summary>
    public async Task<SavedPhoto?> TakeAsync(string trackingNumber, bool fromFile = false)
    {
        var maxWidth = settings.PhotoMaxWidth;
        var quality = settings.PhotoQuality;
        var options = new MediaPickerOptions
        {
            Title = $"Parcel {trackingNumber}",
            CompressionQuality = quality
        };
        if (maxWidth > 0)
        {
            options.MaximumWidth = maxWidth;
            options.MaximumHeight = maxWidth;
        }

        FileResult? file;
        if (IsCaptureSupported && !fromFile)
        {
            file = await MediaPicker.Default.CapturePhotoAsync(options);
        }
        else
        {
            options.SelectionLimit = 1;
            var picked = await MediaPicker.Default.PickPhotosAsync(options);
            file = picked?.FirstOrDefault();
        }

        if (file is null)
        {
            return null;
        }

        Directory.CreateDirectory(PhotoFolder);
        var extension = Path.GetExtension(file.FileName);
        if (string.IsNullOrEmpty(extension))
        {
            extension = ".jpg";
        }

        var path = Path.Combine(PhotoFolder, $"{trackingNumber}-{DateTime.Now:yyyyMMdd-HHmmss}{extension}");
        await using (var source = await file.OpenReadAsync())
        await using (var target = File.Create(path))
        {
            await source.CopyToAsync(target);
        }

        var bytes = new FileInfo(path).Length;
        var setting = maxWidth > 0 ? $"max {maxWidth} px, quality {quality}" : $"full size, quality {quality}";
        measurements.Add("Photo", string.Create(CultureInfo.InvariantCulture, $"{bytes / 1024.0:0} KB ({setting}, {extension})"));
        return new SavedPhoto(path, bytes, setting);
    }

    /// <summary>Deletes a photo file that was taken but not kept (retake, remove, cancel).</summary>
    public static void Delete(string? path)
    {
        try
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
            // Leave it; the start-up clean-up removes old files.
        }
    }
}
