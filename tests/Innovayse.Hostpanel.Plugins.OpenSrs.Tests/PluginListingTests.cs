using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests;

/// <summary>
/// What the marketplace shows for the plugin: the tags in <c>plugin.json</c> and the images in the <c>screenshots</c> folder
/// that ships in the package. The marketplace refuses a package whose tags or images break its rules, and the listing of
/// this plugin is built at one size, so these tests fail first, in this repository, instead of at publish time.
/// </summary>
public sealed partial class PluginListingTests
{
    /// <summary>The most tags a manifest may list.</summary>
    private const int MaxTags = 10;

    /// <summary>The largest screenshot the marketplace accepts, in bytes (2 MiB).</summary>
    private const int MaxImageBytes = 2 * 1024 * 1024;

    /// <summary>The width every image of the listing has, in pixels.</summary>
    private const int ListingWidth = 1600;

    /// <summary>The height every image of the listing has, in pixels.</summary>
    private const int ListingHeight = 1000;

    /// <summary>The fewest images the listing holds: the cover and one screenshot.</summary>
    private const int MinImages = 2;

    /// <summary>The most images the marketplace accepts.</summary>
    private const int MaxImages = 10;

    /// <summary>The cover file name.</summary>
    private const string CoverFile = "opensrs-cover.webp";

    /// <summary>A tag: 2 to 30 lowercase letters, digits or hyphens.</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex("^[a-z0-9-]{2,30}$", RegexOptions.CultureInvariant)]
    private static partial Regex TagPattern();

    /// <summary>Finds the repository root: the nearest folder above the test output that holds a solution file.</summary>
    /// <returns>The repository root folder.</returns>
    private static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && folder.GetFiles("*.sln").Length == 0)
        {
            folder = folder.Parent;
        }

        return folder?.FullName ?? throw new InvalidOperationException("The repository root was not found above the test output.");
    }

    /// <summary>Reads the tags of the manifest as written in the repository.</summary>
    /// <returns>The tags, or an empty list when the manifest lists none.</returns>
    private static List<string> ReadTags()
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Innovayse.Hostpanel.Plugins.OpenSrs", "plugin.json")));
        if (!manifest.RootElement.TryGetProperty("tags", out var tags))
        {
            return [];
        }

        return tags.EnumerateArray().Select(tag => tag.GetString() ?? string.Empty).ToList();
    }

    /// <summary>Reads the pixel size of a WebP image from its header.</summary>
    /// <param name="bytes">The file content.</param>
    /// <returns>The width and height, or <see langword="null"/> when the content is not a lossy, lossless or extended WebP image.</returns>
    private static (int Width, int Height)? ReadWebpSize(byte[] bytes)
    {
        if (bytes.Length < 30 || Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF" || Encoding.ASCII.GetString(bytes, 8, 4) != "WEBP")
        {
            return null;
        }

        var chunk = Encoding.ASCII.GetString(bytes, 12, 4);
        if (chunk == "VP8 ")
        {
            return (BitConverter.ToUInt16(bytes, 26) & 0x3FFF, BitConverter.ToUInt16(bytes, 28) & 0x3FFF);
        }

        if (chunk == "VP8L")
        {
            var bits = BitConverter.ToUInt32(bytes, 21);
            return ((int)(bits & 0x3FFF) + 1, (int)((bits >> 14) & 0x3FFF) + 1);
        }

        if (chunk == "VP8X")
        {
            return ((bytes[24] | (bytes[25] << 8) | (bytes[26] << 16)) + 1, (bytes[27] | (bytes[28] << 8) | (bytes[29] << 16)) + 1);
        }

        return null;
    }

    /// <summary>The manifest lists one to ten tags, each well formed, none twice.</summary>
    [Fact]
    public void Manifest_ListsWellFormedTags()
    {
        var tags = ReadTags();

        Assert.NotEmpty(tags);
        Assert.True(tags.Count <= MaxTags, "A manifest lists at most 10 tags.");
        Assert.Equal(tags.Count, tags.Distinct().Count());
        Assert.All(tags, tag => Assert.Matches(TagPattern(), tag));
    }

    /// <summary>The cover is a real WebP image of exactly 1600 by 1000 pixels inside the size limit, in the folder that ships in the package.</summary>
    [Fact]
    public void Cover_IsA1600By1000WebpWithinTheSizeLimit()
    {
        var bytes = File.ReadAllBytes(Path.Combine(RepositoryRoot(), "screenshots", CoverFile));
        var size = ReadWebpSize(bytes);

        Assert.InRange(bytes.Length, 1, MaxImageBytes);
        Assert.Equal((ListingWidth, ListingHeight), size);
    }

    /// <summary>Every image of the listing is a real WebP of exactly 1600 by 1000 pixels inside the size limit, and each has its editable SVG source in the design folder.</summary>
    [Fact]
    public void Screenshots_Are1600By1000AndHaveSources()
    {
        var files = Directory.GetFiles(Path.Combine(RepositoryRoot(), "screenshots"), "*.webp");

        Assert.InRange(files.Length, MinImages, MaxImages);
        foreach (var file in files)
        {
            var bytes = File.ReadAllBytes(file);

            Assert.InRange(bytes.Length, 1, MaxImageBytes);
            Assert.Equal((ListingWidth, ListingHeight), ReadWebpSize(bytes));
            Assert.True(File.Exists(Path.Combine(RepositoryRoot(), "design", Path.GetFileNameWithoutExtension(file) + ".svg")), file + " needs its SVG source");
        }
    }

    /// <summary>Every source in the design folder is an SVG that draws the image it is named for at the listing size.</summary>
    [Fact]
    public void DesignSources_AreSvgsAtTheListingSize()
    {
        var sources = Directory.GetFiles(Path.Combine(RepositoryRoot(), "design"), "*.svg");

        Assert.NotEmpty(sources);
        foreach (var source in sources)
        {
            var text = File.ReadAllText(source);

            Assert.Contains("<svg", text, StringComparison.Ordinal);
            Assert.Contains($"viewBox=\"0 0 {ListingWidth} {ListingHeight}\"", text, StringComparison.Ordinal);
        }
    }
}
