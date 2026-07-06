using System.Buffers.Binary;

namespace DontBlink.Infrastructure.Configuration;

public sealed class PngAssetService
{
    private const long MaximumBytes = 20 * 1024 * 1024;
    private const int MaximumDimension = 8192;
    private static readonly byte[] Signature = [137, 80, 78, 71, 13, 10, 26, 10];

    public string Import(string sourcePath, string destinationDirectory)
    {
        var file = new FileInfo(sourcePath);
        if (!file.Exists || file.Length <= 0 || file.Length > MaximumBytes)
        {
            throw new InvalidDataException("PNG 文件不存在、为空或超过 20 MB。");
        }

        var content = File.ReadAllBytes(sourcePath);
        if (content.Length < 33 || !content.AsSpan(0, 8).SequenceEqual(Signature))
        {
            throw new InvalidDataException("文件不是有效的 PNG。");
        }

        var width = BinaryPrimitives.ReadInt32BigEndian(content.AsSpan(16, 4));
        var height = BinaryPrimitives.ReadInt32BigEndian(content.AsSpan(20, 4));
        if (width is <= 0 or > MaximumDimension || height is <= 0 or > MaximumDimension)
        {
            throw new InvalidDataException("PNG 像素尺寸无效或超过 8192 × 8192。");
        }

        ValidateChunks(content);
        Directory.CreateDirectory(destinationDirectory);
        var destinationPath = Path.Combine(
            destinationDirectory,
            $"{Path.GetFileNameWithoutExtension(sourcePath)}-{Guid.NewGuid():N}.png");
        File.Copy(sourcePath, destinationPath);
        return destinationPath;
    }

    private static void ValidateChunks(ReadOnlySpan<byte> content)
    {
        var offset = 8;
        var isFirstChunk = true;
        var hasImageData = false;
        var hasEnd = false;

        while (offset + 12 <= content.Length)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(content.Slice(offset, 4));
            if (length < 0 || length > content.Length - offset - 12)
            {
                throw new InvalidDataException("PNG 数据块长度损坏。");
            }

            var type = content.Slice(offset + 4, 4);
            if (isFirstChunk && (!type.SequenceEqual("IHDR"u8) || length != 13))
            {
                throw new InvalidDataException("PNG 缺少有效的 IHDR 数据块。");
            }

            var crcInput = content.Slice(offset + 4, length + 4);
            var storedCrc = BinaryPrimitives.ReadUInt32BigEndian(content.Slice(offset + 8 + length, 4));
            if (ComputeCrc32(crcInput) != storedCrc)
            {
                throw new InvalidDataException("PNG 数据块校验失败。");
            }

            hasImageData |= type.SequenceEqual("IDAT"u8);
            if (type.SequenceEqual("IEND"u8))
            {
                if (length != 0 || offset + 12 != content.Length)
                {
                    throw new InvalidDataException("PNG 结束数据块无效。");
                }

                hasEnd = true;
                break;
            }

            offset += length + 12;
            isFirstChunk = false;
        }

        if (!hasImageData || !hasEnd)
        {
            throw new InvalidDataException("PNG 图像数据不完整。");
        }
    }

    private static uint ComputeCrc32(ReadOnlySpan<byte> data)
    {
        var crc = uint.MaxValue;
        foreach (var value in data)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }

        return ~crc;
    }
}
