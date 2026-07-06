using DontBlink.Core.Models;
using DontBlink.Infrastructure.Configuration;
using DontBlink.Infrastructure.Diagnostics;
using Xunit;

namespace DontBlink.Infrastructure.Tests;

public sealed class ProfileStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"DontBlinkTests-{Guid.NewGuid():N}");

    [Fact]
    public void SaveAndLoad_WhenProfileIsValid_PreservesLayers()
    {
        var store = CreateStore();
        var profile = OverlayProfile.CreateDefault();
        profile.Layers.Add(OverlayLayer.Create(OverlayLayerKind.Image));

        store.SaveProfile(profile);
        var loaded = store.LoadProfiles().Single(item => item.Id == profile.Id);

        Assert.Equal(5, loaded.Layers.Count);
        Assert.Equal(OverlayLayerKind.Image, loaded.Layers[^1].Kind);
    }

    [Fact]
    public void LoadProfiles_WhenJsonIsCorrupt_BacksUpAndCreatesDefault()
    {
        var store = CreateStore();
        File.WriteAllText(Path.Combine(store.ProfilesDirectory, "broken.json"), "{ definitely broken");

        var profiles = store.LoadProfiles();

        Assert.Single(profiles);
        Assert.NotEmpty(Directory.EnumerateFiles(store.ProfilesDirectory, "*.corrupt-*"));
    }

    [Fact]
    public void PngImport_WhenSignatureIsInvalid_RejectsInput()
    {
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, "fake.png");
        File.WriteAllText(path, "not a png");

        Assert.Throws<InvalidDataException>(
            () => new PngAssetService().Import(path, Path.Combine(_directory, "assets")));
    }

    [Fact]
    public void PngImport_WhenFileIsTruncated_RejectsInput()
    {
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, "truncated.png");
        File.WriteAllBytes(
            path,
            [137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82,
             0, 0, 0, 1, 0, 0, 0, 1, 8, 6, 0, 0, 0, 31, 21, 196, 137]);

        Assert.Throws<InvalidDataException>(
            () => new PngAssetService().Import(path, Path.Combine(_directory, "assets")));
    }

    [Fact]
    public void ProfileExchange_WhenProfileContainsImage_RemovesImageFromFileAndShareCode()
    {
        Directory.CreateDirectory(_directory);
        var profile = OverlayProfile.CreateDefault();
        var image = OverlayLayer.Create(OverlayLayerKind.Image);
        image.ImagePath = @"C:\private\image.png";
        profile.Layers.Add(image);
        var service = new ProfileExchangeService();
        var path = Path.Combine(_directory, "profile.dontblink.json");

        service.ExportFile(profile, path);
        var fromFile = service.ImportFile(path);
        var fromCode = service.ParseShareCode(service.CreateShareCode(profile));

        Assert.DoesNotContain(fromFile.Layers, layer => layer.Kind == OverlayLayerKind.Image);
        Assert.DoesNotContain(fromCode.Layers, layer => layer.Kind == OverlayLayerKind.Image);
        Assert.NotEqual(profile.Id, fromFile.Id);
        Assert.All(fromFile.Layers, layer => Assert.Null(layer.ImagePath));
    }

    [Theory]
    [InlineData("")]
    [InlineData("DBP1.not-base64")]
    [InlineData("OTHER.value")]
    public void ParseShareCode_WhenInputIsMalformed_RejectsInput(string input)
    {
        Assert.ThrowsAny<InvalidDataException>(() => new ProfileExchangeService().ParseShareCode(input));
    }

    [Fact]
    public void ProfileExchange_WhenUsingNewGeometry_RoundTripsEveryEndpoint()
    {
        Directory.CreateDirectory(_directory);
        var profile = OverlayProfile.CreateDefault();
        var line = profile.Layers.Single(layer => layer.Kind == OverlayLayerKind.ReferenceLine);
        line.ReferenceCenterGap = 54;
        line.EndpointSize = 16;
        line.StartEndpoint = ReferenceEndpointStyle.Arrow;
        line.EndEndpoint = ReferenceEndpointStyle.Diamond;
        line.InnerStartEndpoint = ReferenceEndpointStyle.Ring;
        line.InnerEndEndpoint = ReferenceEndpointStyle.Bar;
        var service = new ProfileExchangeService();

        var imported = service.ParseShareCode(service.CreateShareCode(profile));
        var importedLine = imported.Layers.Single(layer => layer.Kind == OverlayLayerKind.ReferenceLine);

        Assert.Equal(OverlayProfile.CurrentFormatVersion, imported.FormatVersion);
        Assert.Equal(54, importedLine.ReferenceCenterGap);
        Assert.Equal(16, importedLine.EndpointSize);
        Assert.Equal(ReferenceEndpointStyle.Arrow, importedLine.StartEndpoint);
        Assert.Equal(ReferenceEndpointStyle.Diamond, importedLine.EndEndpoint);
        Assert.Equal(ReferenceEndpointStyle.Ring, importedLine.InnerStartEndpoint);
        Assert.Equal(ReferenceEndpointStyle.Bar, importedLine.InnerEndEndpoint);
    }

    [Fact]
    public void ProfileExchange_WhenImportingVersionOneFile_UsesSafeNewDefaults()
    {
        Directory.CreateDirectory(_directory);
        var service = new ProfileExchangeService();
        var path = Path.Combine(_directory, "legacy.json");
        service.ExportFile(OverlayProfile.CreateDefault(), path);
        var json = File.ReadAllText(path)
            .Replace("\"Version\": 2", "\"Version\": 1")
            .Replace("\"FormatVersion\": 2", "\"FormatVersion\": 1");
        File.WriteAllText(path, json);

        var imported = service.ImportFile(path);
        var line = imported.Layers.Single(layer => layer.Kind == OverlayLayerKind.ReferenceLine);

        Assert.Equal(OverlayProfile.CurrentFormatVersion, imported.FormatVersion);
        Assert.Equal(0, line.ReferenceCenterGap);
        Assert.Equal(ReferenceEndpointStyle.None, line.StartEndpoint);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    private ProfileStore CreateStore()
    {
        var logger = new FileLogger(_directory);
        return new ProfileStore(_directory, logger);
    }
}
