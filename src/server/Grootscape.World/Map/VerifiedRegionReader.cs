using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;

namespace Grootscape.World.Map;

internal static class VerifiedRegionReader
{
    internal const int RegionLength = 362536;
    private const int HeaderLength = 24;
    private const int PlaneLength = 90628;
    private const int CatalogHeaderLength = 16;
    private const int MaxMaterials = 65536;
    private const int MaxCatalogLength = CatalogHeaderLength + 8 * MaxMaterials;

    public static HashSet<uint> ReadCatalog(IRegionSource source, string expectedDigest)
    {
        const string name = "materials.grm";
        byte[] bytes = ReadVerified(source, name, expectedDigest, MaxCatalogLength, CatalogHeaderLength);
        ReadOnlySpan<byte> data = bytes;
        if (!data[..4].SequenceEqual("GMAT"u8) || U16(data, 4) != 1 ||
            U16(data, 6) != CatalogHeaderLength || U32(data, 12) != 0)
        {
            throw Invalid(name, "Invalid material catalog header.");
        }

        uint count = U32(data, 8);
        if (count > MaxMaterials || data.Length != CatalogHeaderLength + 8 * count)
        {
            throw Invalid(name, "Invalid material catalog length or count.");
        }

        var ids = new HashSet<uint>((int)count);
        uint previous = 0;
        for (int i = 0; i < count; i++)
        {
            uint id = U32(data, CatalogHeaderLength + i * 8);
            if (id <= previous)
            {
                throw Invalid(name, "Material IDs must be nonzero and strictly increasing.");
            }

            ids.Add(id);
            previous = id;
        }

        return ids;
    }

    public static CollisionRegion ReadRegion(IRegionSource source, RegionExpectation expected, HashSet<uint> materials)
    {
        RegionCoordinate coordinate = expected.Coordinate;
        string name = string.Create(CultureInfo.InvariantCulture, $"region_{coordinate.X}_{coordinate.Y}.grg");
        byte[] bytes = ReadVerified(source, name, expected.Sha256, RegionLength, RegionLength);
        return DecodeRegion(bytes, coordinate, materials, name);
    }

    internal static CollisionRegion DecodeRegion(ReadOnlySpan<byte> data, RegionCoordinate coordinate, HashSet<uint> materials, string name)
    {
        if (data.Length != RegionLength || !data[..4].SequenceEqual("GREG"u8) ||
            U16(data, 4) != 1 || U16(data, 6) != HeaderLength ||
            BinaryPrimitives.ReadInt32LittleEndian(data[8..]) != coordinate.X ||
            BinaryPrimitives.ReadInt32LittleEndian(data[12..]) != coordinate.Y ||
            !coordinate.IsValid || data[16] != WorldTile.PlaneCount ||
            data[17] != RegionCoordinate.Size || U16(data, 18) != 0 || U32(data, 20) != RegionLength - HeaderLength)
        {
            throw Invalid(name, "Invalid region header, identity or length.");
        }

        var flags = new CollisionFlags[CollisionRegion.TileCount];
        for (int plane = 0; plane < WorldTile.PlaneCount; plane++)
        {
            ReadOnlySpan<byte> block = data.Slice(HeaderLength + plane * PlaneLength, PlaneLength);
            for (int tile = 0; tile < CollisionRegion.TilesPerPlane; tile++)
            {
                uint underlay = U32(block, 16900 + 4 * tile);
                uint overlay = U32(block, 33284 + 4 * tile);
                byte shape = block[49668 + tile];
                byte rotation = block[53764 + tile];
                uint settings = U32(block, 57860 + 4 * tile);
                var collision = (CollisionFlags)U32(block, 74244 + 4 * tile);

                bool validShape = shape switch
                {
                    0 => overlay == 0 && rotation == 0,
                    1 => overlay != 0 && rotation == 0,
                    2 => underlay != 0 && overlay != 0 && rotation <= 3,
                    _ => false
                };
                bool validSurface = (settings & 1) != 0
                    ? underlay != 0 || overlay != 0
                    : underlay == 0 && overlay == 0 && (collision & CollisionFlags.Floor) != 0;
                if (!validShape || !validSurface || (settings & ~3u) != 0 ||
                    (collision & ~CollisionFlags.Supported) != 0 ||
                    (underlay != 0 && !materials.Contains(underlay)) ||
                    (overlay != 0 && !materials.Contains(overlay)))
                {
                    throw Invalid(name, $"Invalid tile at plane {plane}, ({tile / RegionCoordinate.Size}, {tile % RegionCoordinate.Size}).");
                }

                flags[plane * CollisionRegion.TilesPerPlane + tile] = collision;
            }
        }

        return new CollisionRegion(coordinate, flags);
    }

    private static byte[] ReadVerified(IRegionSource source, string name, string digest, int maximum, int minimum)
    {
        if (digest is null || digest.Length != 64)
        {
            throw Invalid(name, "Expected SHA-256 digest must contain 64 hexadecimal characters.");
        }

        byte[] expected;
        try
        {
            expected = Convert.FromHexString(digest);
        }
        catch (FormatException)
        {
            throw Invalid(name, "Expected SHA-256 digest is not hexadecimal.");
        }

        // One owned buffer; no source access after this read.
        var buffer = new byte[maximum];
        int count;
        try
        {
            using Stream stream = source.OpenRead(name);
            count = stream.ReadAtLeast(buffer, minimum, throwIfEndOfStream: false);
            while (count < maximum)
            {
                int read = stream.Read(buffer.AsSpan(count));
                if (read == 0)
                {
                    break;
                }

                count += read;
            }

            if (count < minimum || stream.ReadByte() != -1)
            {
                throw Invalid(name, "Invalid file length.");
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new InvalidDataException($"{name}: Cannot read input.", exception);
        }

        if (!CryptographicOperations.FixedTimeEquals(SHA256.HashData(buffer.AsSpan(0, count)), expected))
        {
            throw Invalid(name, "SHA-256 digest mismatch.");
        }

        if (count != buffer.Length)
        {
            Array.Resize(ref buffer, count);
        }

        return buffer;
    }

    private static ushort U16(ReadOnlySpan<byte> data, int offset) => BinaryPrimitives.ReadUInt16LittleEndian(data[offset..]);

    private static uint U32(ReadOnlySpan<byte> data, int offset) => BinaryPrimitives.ReadUInt32LittleEndian(data[offset..]);

    private static InvalidDataException Invalid(string name, string message) => new($"{name}: {message}");
}
