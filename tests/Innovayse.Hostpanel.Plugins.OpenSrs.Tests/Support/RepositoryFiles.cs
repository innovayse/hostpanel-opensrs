using System.Text;
using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.OpenSrs.Tests.Support;

/// <summary>
/// The files of the repository the shipped-file tests read: where the repository is, the manifest as it is written,
/// and the pixel size of a WebP image. It is the one place that knows these three things.
/// </summary>
internal static class RepositoryFiles
{
    /// <summary>The folder of the plugin project, below <c>src</c>.</summary>
    private const string ProjectFolder = "Innovayse.Hostpanel.Plugins.OpenSrs";

    /// <summary>The name of the manifest file.</summary>
    private const string ManifestFile = "plugin.json";

    /// <summary>The offset of the chunk name in a WebP file.</summary>
    private const int ChunkOffset = 12;

    /// <summary>The smallest size of a file that can hold the header of a WebP image.</summary>
    private const int MinWebpBytes = 30;

    /// <summary>
    /// Finds the repository root: the nearest folder above the test output that holds a solution file.
    /// </summary>
    /// <returns>The repository root folder.</returns>
    public static string Root()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && folder.GetFiles("*.sln").Length == 0)
        {
            folder = folder.Parent;
        }

        return folder?.FullName
            ?? throw new InvalidOperationException("The repository root was not found above the test output.");
    }

    /// <summary>Builds the path of a file of the plugin project.</summary>
    /// <param name="parts">The folders and the file name below the project folder.</param>
    /// <returns>The absolute path.</returns>
    public static string ProjectFile(params string[] parts)
    {
        return Path.Combine([Root(), "src", ProjectFolder, .. parts]);
    }

    /// <summary>Reads the manifest as it is written in the repository.</summary>
    /// <returns>The text of <c>plugin.json</c>.</returns>
    public static string ManifestText()
    {
        return File.ReadAllText(ProjectFile(ManifestFile));
    }

    /// <summary>Parses the manifest as it is written in the repository.</summary>
    /// <returns>The parsed manifest; the caller disposes it.</returns>
    public static JsonDocument ManifestJson()
    {
        return JsonDocument.Parse(ManifestText());
    }

    /// <summary>Reads the pixel size of a WebP image from its header.</summary>
    /// <param name="bytes">The file content.</param>
    /// <returns>
    /// The width and height, or <see langword="null"/> when the content is not a lossy, lossless or extended WebP
    /// image.
    /// </returns>
    public static (int Width, int Height)? WebpSize(byte[] bytes)
    {
        if (bytes.Length < MinWebpBytes
            || Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF"
            || Encoding.ASCII.GetString(bytes, 8, 4) != "WEBP")
        {
            return null;
        }

        return Encoding.ASCII.GetString(bytes, ChunkOffset, 4) switch
        {
            "VP8 " => (BitConverter.ToUInt16(bytes, 26) & 0x3FFF, BitConverter.ToUInt16(bytes, 28) & 0x3FFF),
            "VP8L" => ((int)(BitConverter.ToUInt32(bytes, 21) & 0x3FFF) + 1,
                (int)((BitConverter.ToUInt32(bytes, 21) >> 14) & 0x3FFF) + 1),
            "VP8X" => ((bytes[24] | (bytes[25] << 8) | (bytes[26] << 16)) + 1,
                (bytes[27] | (bytes[28] << 8) | (bytes[29] << 16)) + 1),
            _ => null,
        };
    }
}
