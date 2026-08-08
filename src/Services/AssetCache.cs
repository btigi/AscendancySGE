using System.Collections.Concurrent;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ii.AscendancyLib.Model.Sav.Enum;
using ii.AscendancyLib.Reader;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace AscendancySGE.Services;

public sealed class AssetCache
{
    private readonly ConcurrentDictionary<string, IReadOnlyList<BitmapSource>> _shpCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, byte[]> _fileBytes = new(StringComparer.OrdinalIgnoreCase);
    private readonly CobReader _cobReader = new();
    private readonly ShpReader _shpReader = new();
    private bool _cobsIndexed;

    public BitmapSource GetStarSprite(StarType starType)
    {
        return GetShpFrames("suns.shp")[(int)starType];
    }

    public BitmapSource GetPlanetSprite(PlanetType planetType, PlanetSize planetSize)
    {
        var planal = $"planal{(int)planetType:00}.shp";
        return GetShpFrames(planal)[(int)planetSize];
    }

    public BitmapSource GetLaneMouthSprite(StarlaneType laneType = StarlaneType.Blue)
    {
        return GetShpFrames("lanes.shp")[(int)laneType];
    }

    public IReadOnlyList<BitmapSource> GetShpFrames(string fileName)
    {
        if (_shpCache.TryGetValue(fileName, out var cached))
            return cached;

        var bytes = ResolveFileBytes(fileName);
        var shp = _shpReader.Read(bytes);
        var list = new List<BitmapSource>(shp.Images.Count);
        foreach (var image in shp.Images)
        {
            list.Add(ToBitmapSource(image));
        }

        _shpCache[fileName] = list;
        return list;
    }

    private byte[] ResolveFileBytes(string fileName)
    {
        EnsureCobIndex();

        var key = NormalizeName(fileName);
        if (_fileBytes.TryGetValue(key, out var fromCob))
            return fromCob;

        throw new FileNotFoundException($"Asset '{fileName}' was not found in the game resources at '{GamePaths.GameDirectory}'.", fileName);
    }

    private void EnsureCobIndex()
    {
        if (_cobsIndexed)
            return;

        _cobsIndexed = true;

        foreach (var cobPath in GamePaths.CobFiles)
        {
            var cob = _cobReader.Read(cobPath);
            for (var i = 0; i < cob.files.Count; i++)
            {
                var rawName = string.Concat(cob.fileNames[i].filename).Split('\0')[0];
                rawName = rawName.TrimStart('\\', '/');
                var leaf = Path.GetFileName(rawName);
                if (string.IsNullOrWhiteSpace(leaf)) continue;
                var key = NormalizeName(leaf);
                _fileBytes.TryAdd(key, cob.files[i]);
            }
        }
    }

    private static string NormalizeName(string name) => Path.GetFileName(name).ToLowerInvariant();

    private static BitmapSource ToBitmapSource(Image image)
    {
        using var rgba = image.CloneAs<Rgba32>();
        var width = rgba.Width;
        var height = rgba.Height;
        if (width <= 0 || height <= 0)
            throw new InvalidOperationException("Empty SHP frame");

        var bgra = new byte[width * height * 4];
        var minX = width;
        var minY = height;
        var maxX = -1;
        var maxY = -1;

        rgba.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < height; y++)
            {
                var row = accessor.GetRowSpan(y);
                var dest = y * width * 4;
                for (var x = 0; x < width; x++)
                {
                    var p = row[x];
                    // Palette index 0 / pure black is transparent in Ascendancy SHPs
                    var a = (p.R == 0 && p.G == 0 && p.B == 0) ? (byte)0 : (byte)255;

                    bgra[dest++] = p.B;
                    bgra[dest++] = p.G;
                    bgra[dest++] = p.R;
                    bgra[dest++] = a;

                    if (a != 0)
                    {
                        if (x < minX) minX = x;
                        if (y < minY) minY = y;
                        if (x > maxX) maxX = x;
                        if (y > maxY) maxY = y;
                    }
                }
            }
        });

        // Crop to opaque content and pad to a square so the visual center matches the billboard origin
        if (maxX >= minX && maxY >= minY)
        {
            var contentW = maxX - minX + 1;
            var contentH = maxY - minY + 1;
            var side = Math.Max(contentW, contentH);
            // Odd size keeps a true center pixel
            if ((side & 1) == 0) side++;

            var padX = (side - contentW) / 2;
            var padY = (side - contentH) / 2;
            var cropped = new byte[side * side * 4];

            for (var y = 0; y < contentH; y++)
            {
                var srcRow = ((minY + y) * width + minX) * 4;
                var dstRow = ((padY + y) * side + padX) * 4;
                Buffer.BlockCopy(bgra, srcRow, cropped, dstRow, contentW * 4);
            }

            var bmp = BitmapSource.Create(
                side, side, 96, 96, PixelFormats.Bgra32, null, cropped, side * 4);
            bmp.Freeze();
            return bmp;
        }

        var full = BitmapSource.Create(
            width, height, 96, 96, PixelFormats.Bgra32, null, bgra, width * 4);
        full.Freeze();
        return full;
    }

}