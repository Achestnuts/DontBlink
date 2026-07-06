using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using DontBlink.Core.Models;

namespace DontBlink.Infrastructure.Configuration;

/// <summary>
/// 生成不含本地图片和可执行内容的版本化配置交换格式。
/// </summary>
public sealed class ProfileExchangeService
{
    private const string FormatName = "DontBlink.ProfileExchange";
    private const string ShareCodePrefix = "DBP2.";
    private const string LegacyShareCodePrefix = "DBP1.";
    private const int MaximumJsonBytes = 1024 * 1024;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter() }
    };

    public void ExportFile(OverlayProfile profile, string destinationPath)
    {
        var envelope = CreateEnvelope(profile);
        AtomicJsonFile.Write(destinationPath, envelope);
    }

    public OverlayProfile ImportFile(string sourcePath)
    {
        var file = new FileInfo(sourcePath);
        if (!file.Exists || file.Length is <= 0 or > MaximumJsonBytes)
        {
            throw new InvalidDataException("交换文件不存在、为空或超过 1 MB。");
        }

        var json = File.ReadAllText(sourcePath, Encoding.UTF8);
        return DeserializeEnvelope(json);
    }

    public string CreateShareCode(OverlayProfile profile)
    {
        var json = JsonSerializer.Serialize(CreateEnvelope(profile), JsonOptions);
        var source = Encoding.UTF8.GetBytes(json);
        using var output = new MemoryStream();
        using (var compressor = new BrotliStream(output, CompressionLevel.Optimal, leaveOpen: true))
        {
            compressor.Write(source);
        }

        return ShareCodePrefix + Convert.ToBase64String(output.ToArray())
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public OverlayProfile ParseShareCode(string shareCode)
    {
        var text = shareCode.Trim();
        var prefix = text.StartsWith(ShareCodePrefix, StringComparison.Ordinal)
            ? ShareCodePrefix
            : text.StartsWith(LegacyShareCodePrefix, StringComparison.Ordinal)
                ? LegacyShareCodePrefix
                : null;
        if (prefix is null || text.Length > 2 * 1024 * 1024)
        {
            throw new InvalidDataException("分享码前缀无效或内容过大。");
        }

        var encoded = text[prefix.Length..].Replace('-', '+').Replace('_', '/');
        encoded = encoded.PadRight(encoded.Length + (4 - encoded.Length % 4) % 4, '=');
        byte[] compressed;
        try
        {
            compressed = Convert.FromBase64String(encoded);
        }
        catch (FormatException exception)
        {
            throw new InvalidDataException("分享码的 Base64URL 内容无效。", exception);
        }

        try
        {
            using var input = new MemoryStream(compressed);
            using var decompressor = new BrotliStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            var buffer = new byte[8192];
            int read;
            while ((read = decompressor.Read(buffer)) > 0)
            {
                if (output.Length + read > MaximumJsonBytes)
                {
                    throw new InvalidDataException("分享码解压后的内容超过 1 MB。");
                }

                output.Write(buffer, 0, read);
            }

            return DeserializeEnvelope(Encoding.UTF8.GetString(output.ToArray()));
        }
        catch (InvalidDataException)
        {
            throw;
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException)
        {
            throw new InvalidDataException("分享码压缩内容无效。", exception);
        }
    }

    private static ExchangeEnvelope CreateEnvelope(OverlayProfile source)
    {
        var profile = source.DeepClone(source.Name);
        profile.Layers = new System.Collections.ObjectModel.ObservableCollection<OverlayLayer>(
            profile.Layers.Where(layer => layer.Kind != OverlayLayerKind.Image));
        profile.Id = Guid.Empty;
        return new ExchangeEnvelope
        {
            Format = FormatName,
            Version = 2,
            Profile = profile
        };
    }

    private static OverlayProfile DeserializeEnvelope(string json)
    {
        ExchangeEnvelope envelope;
        try
        {
            envelope = JsonSerializer.Deserialize<ExchangeEnvelope>(json, JsonOptions)
                ?? throw new InvalidDataException("交换内容为空。");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("交换 JSON 结构无效。", exception);
        }

        if (envelope.Format != FormatName || envelope.Version is < 1 or > 2 || envelope.Profile is null)
        {
            throw new InvalidDataException("交换格式名称或版本不受支持。");
        }

        if (envelope.Profile.Layers.Count > 256
            || envelope.Profile.Layers.Any(layer => layer.Kind == OverlayLayerKind.Image)
            || envelope.Profile.Layers.Any(ContainsUnknownEnum))
        {
            throw new InvalidDataException("交换内容包含过多图层或禁止的图片图层。");
        }

        envelope.Profile.Id = Guid.NewGuid();
        envelope.Profile.FormatVersion = OverlayProfile.CurrentFormatVersion;
        envelope.Profile.Name = string.IsNullOrWhiteSpace(envelope.Profile.Name)
            ? "导入配置"
            : $"{envelope.Profile.Name.Trim()} - 导入";
        foreach (var layer in envelope.Profile.Layers)
        {
            layer.Id = Guid.NewGuid();
            layer.ImagePath = null;
        }

        return envelope.Profile;
    }

    private static bool ContainsUnknownEnum(OverlayLayer layer) =>
        !Enum.IsDefined(layer.Kind)
        || !Enum.IsDefined(layer.AnchorStyle)
        || !Enum.IsDefined(layer.Orientation)
        || !Enum.IsDefined(layer.ReferenceStyle)
        || !Enum.IsDefined(layer.StartEndpoint)
        || !Enum.IsDefined(layer.EndEndpoint)
        || !Enum.IsDefined(layer.InnerStartEndpoint)
        || !Enum.IsDefined(layer.InnerEndEndpoint);

    private sealed class ExchangeEnvelope
    {
        public string Format { get; set; } = "";
        public int Version { get; set; }
        public OverlayProfile? Profile { get; set; }
    }
}
