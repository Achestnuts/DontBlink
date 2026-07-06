using DontBlink.Core.Models;
using DontBlink.Infrastructure.Diagnostics;

namespace DontBlink.Infrastructure.Configuration;

public sealed class ProfileStore
{
    private const int MaximumLayersPerProfile = 256;
    private readonly FileLogger _logger;
    private readonly ProfileExchangeService _exchangeService = new();

    public ProfileStore(string dataDirectory, FileLogger logger)
    {
        DataDirectory = dataDirectory;
        ProfilesDirectory = Path.Combine(dataDirectory, "profiles");
        AssetsDirectory = Path.Combine(dataDirectory, "assets");
        _logger = logger;
        EnsureWritable();
    }

    public string DataDirectory { get; }
    public string ProfilesDirectory { get; }
    public string AssetsDirectory { get; }

    public IReadOnlyList<OverlayProfile> LoadProfiles()
    {
        var profiles = new List<OverlayProfile>();
        foreach (var path in Directory.EnumerateFiles(ProfilesDirectory, "*.json"))
        {
            try
            {
                var profile = AtomicJsonFile.Read<OverlayProfile>(path);
                if (profile is not null && profile.FormatVersion <= OverlayProfile.CurrentFormatVersion)
                {
                    Normalize(profile);
                    profiles.Add(profile);
                }
            }
            catch (Exception exception)
            {
                var corruptPath = $"{path}.corrupt-{DateTime.Now:yyyyMMddHHmmss}";
                File.Move(path, corruptPath, true);
                _logger.Error($"配置损坏，已备份到 {corruptPath}", exception);
            }
        }

        if (profiles.Count > 0)
        {
            return profiles;
        }

        var fallback = OverlayProfile.CreateDefault();
        SaveProfile(fallback);
        return [fallback];
    }

    public ApplicationSettings LoadSettings()
    {
        var path = Path.Combine(DataDirectory, "settings.json");
        if (!File.Exists(path))
        {
            return new ApplicationSettings();
        }

        try
        {
            return AtomicJsonFile.Read<ApplicationSettings>(path) ?? new ApplicationSettings();
        }
        catch (Exception exception)
        {
            var corruptPath = $"{path}.corrupt-{DateTime.Now:yyyyMMddHHmmss}";
            File.Move(path, corruptPath, true);
            _logger.Error($"应用设置损坏，已备份到 {corruptPath}", exception);
            return new ApplicationSettings();
        }
    }

    public void SaveProfile(OverlayProfile profile)
    {
        Normalize(profile);
        AtomicJsonFile.Write(GetProfilePath(profile.Id), profile);
    }

    public void SaveSettings(ApplicationSettings settings)
    {
        AtomicJsonFile.Write(Path.Combine(DataDirectory, "settings.json"), settings);
    }

    public OverlayProfile ImportProfile(string sourcePath)
    {
        var profile = _exchangeService.ImportFile(sourcePath);
        Normalize(profile);
        SaveProfile(profile);
        return profile;
    }

    public void ExportProfile(OverlayProfile profile, string destinationPath)
    {
        _exchangeService.ExportFile(profile, destinationPath);
    }

    public string GetAssetDirectory(Guid profileId)
    {
        var path = Path.Combine(AssetsDirectory, profileId.ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private string GetProfilePath(Guid id) => Path.Combine(ProfilesDirectory, $"{id:N}.json");

    private void EnsureWritable()
    {
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(ProfilesDirectory);
        Directory.CreateDirectory(AssetsDirectory);
        var probePath = Path.Combine(DataDirectory, $".write-test-{Guid.NewGuid():N}");
        try
        {
            File.WriteAllText(probePath, "ok");
        }
        catch (Exception exception)
        {
            throw new UnauthorizedAccessException(
                $"数据目录不可写：{DataDirectory}。请将程序放到当前用户可写目录后重试。",
                exception);
        }
        finally
        {
            if (File.Exists(probePath))
            {
                File.Delete(probePath);
            }
        }
    }

    private void Normalize(OverlayProfile profile)
    {
        profile.FormatVersion = OverlayProfile.CurrentFormatVersion;
        profile.Name = string.IsNullOrWhiteSpace(profile.Name) ? "未命名配置" : profile.Name.Trim();
        profile.Layers ??= [];
        while (profile.Layers.Count > MaximumLayersPerProfile)
        {
            profile.Layers.RemoveAt(profile.Layers.Count - 1);
        }

        foreach (var layer in profile.Layers)
        {
            layer.Name = layer.Name;
            layer.Color = layer.Color;
            layer.Opacity = layer.Opacity;
            layer.CenterX = layer.CenterX;
            layer.CenterY = layer.CenterY;
            layer.AnchorCenterGap = layer.AnchorCenterGap;
            layer.RingDiameter = layer.RingDiameter;
            layer.DotDiameter = layer.DotDiameter;
            layer.CornerLength = layer.CornerLength;
            layer.ReferenceCenterGap = layer.ReferenceCenterGap;
            layer.EndpointSize = layer.EndpointSize;
            if (layer.Kind == OverlayLayerKind.Image
                && !string.IsNullOrWhiteSpace(layer.ImagePath)
                && !IsPathWithin(layer.ImagePath, AssetsDirectory))
            {
                layer.ImagePath = null;
            }
        }
    }

    private static bool IsPathWithin(string path, string directory)
    {
        try
        {
            var fullPath = Path.GetFullPath(path);
            var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory))
                + Path.DirectorySeparatorChar;
            return fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }
}
