using BCnEncoder.Decoder;
using BCnEncoder.Shared;
using System.Buffers.Binary;

namespace PoeRedux.Data;

/// <summary>
/// The minimap icon sheet, art/2dart/minimap/player.dds in both games: cells of 64 by 64 pixels, 14 to a row.
/// Row N of MinimapIcons.datc64 is cell N. The sheet is a DDS file with a DX10 header in BC7 (checked on 4 Dec 2026).
/// </summary>
public sealed class MinimapIconSheet
{
    public const string GamePath = "art/2dart/minimap/player.dds";
    public const int CellSize = 64;
    public const int CellsPerRow = 14;

    private const uint DdsMagic = 0x20534444; // "DDS "
    private const uint Dx10 = 0x30315844; // "DX10"
    private const uint Bc7Unorm = 98;
    private const uint Bc7UnormSrgb = 99;
    private const int DataOffset = 4 + 124 + 20;

    private readonly byte[] _rgba;

    private MinimapIconSheet(int width, int height, byte[] rgba)
    {
        Width = width;
        Height = height;
        _rgba = rgba;
    }

    public int Width { get; }
    public int Height { get; }

    /// <summary>Number of whole cells on the sheet.</summary>
    public int CellCount => Width / CellSize * (Height / CellSize);

    /// <summary>Decodes the first mip level of the sheet.</summary>
    /// <exception cref="InvalidDataException">The file is not a BC7 DDS with a DX10 header.</exception>
    public static MinimapIconSheet Decode(byte[] dds)
    {
        if (dds.Length < DataOffset || BinaryPrimitives.ReadUInt32LittleEndian(dds) != DdsMagic)
            throw new InvalidDataException("Not a DDS file.");
        var height = BinaryPrimitives.ReadInt32LittleEndian(dds.AsSpan(12));
        var width = BinaryPrimitives.ReadInt32LittleEndian(dds.AsSpan(16));
        var fourCc = BinaryPrimitives.ReadUInt32LittleEndian(dds.AsSpan(84));
        var format = BinaryPrimitives.ReadUInt32LittleEndian(dds.AsSpan(128));
        if (fourCc != Dx10 || format is not (Bc7Unorm or Bc7UnormSrgb))
            throw new InvalidDataException($"Expected a DX10 BC7 sheet, found format {format}.");
        if (width <= 0 || height <= 0 || width % 4 != 0 || height % 4 != 0)
            throw new InvalidDataException($"Unexpected sheet size {width} x {height}.");

        var size = width / 4 * (height / 4) * 16;
        if (dds.Length < DataOffset + size)
            throw new InvalidDataException("The sheet is shorter than its header says.");

        var pixels = new BcDecoder().DecodeRaw(dds[DataOffset..(DataOffset + size)], width, height, CompressionFormat.Bc7);
        var rgba = new byte[width * height * 4];
        for (var i = 0; i < pixels.Length; i++)
        {
            rgba[i * 4] = pixels[i].r;
            rgba[i * 4 + 1] = pixels[i].g;
            rgba[i * 4 + 2] = pixels[i].b;
            rgba[i * 4 + 3] = pixels[i].a;
        }
        return new MinimapIconSheet(width, height, rgba);
    }

    /// <summary>The pixels of cell <paramref name="index"/>, RGBA, 64 rows of 64, or null when the sheet has no such cell.</summary>
    public byte[]? Cell(int index)
    {
        if (index < 0 || index >= CellCount)
            return null;
        var x = index % CellsPerRow * CellSize;
        var y = index / CellsPerRow * CellSize;
        var cell = new byte[CellSize * CellSize * 4];
        for (var row = 0; row < CellSize; row++)
            _rgba.AsSpan(((y + row) * Width + x) * 4, CellSize * 4).CopyTo(cell.AsSpan(row * CellSize * 4));
        return cell;
    }
}
