using System.IO.Compression;
using Microsoft.Extensions.Options;
using UserApi.Configurations.Options;

namespace UserApi.Services.Icsco;

public interface IModuleStager
{
    Task<string> StageZipAsync(Stream archive, string stagingRoot, CancellationToken cancellationToken);
}

// The stager only materializes verified package bytes below an explicit staging root. It never activates or executes them.
public sealed class SecureModuleStager(IOptions<IcscoModuleOptions> options) : IModuleStager
{
    public async Task<string> StageZipAsync(Stream archive, string stagingRoot, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stagingRoot);
        string root = Path.GetFullPath(stagingRoot);
        Directory.CreateDirectory(root);
        string destination = Path.Combine(root, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(destination);
        try
        {
            using ZipArchive zip = new(archive, ZipArchiveMode.Read, leaveOpen: true);
            if (zip.Entries.Count > options.Value.MaximumArchiveFiles)
                throw new InvalidDataException("Package exceeds the configured file-count limit.");
            long totalBytes = 0; HashSet<string> paths = new(StringComparer.Ordinal);
            foreach (ZipArchiveEntry entry in zip.Entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (string.IsNullOrWhiteSpace(entry.FullName) || Path.IsPathFullyQualified(entry.FullName) ||
                    entry.FullName.Contains('\0') || entry.FullName.Split('/', '\\').Any(x => x is "." or ".."))
                    throw new InvalidDataException("Package contains an unsafe path.");
                if (((entry.ExternalAttributes >> 16) & 0xF000) == 0xA000)
                    throw new InvalidDataException("Package symlinks are not allowed.");
                string target = Path.GetFullPath(Path.Combine(destination, entry.FullName));
                if (!target.StartsWith(destination + Path.DirectorySeparatorChar, StringComparison.Ordinal) && target != destination)
                    throw new InvalidDataException("Package path escapes the staging directory.");
                if (!paths.Add(target)) throw new InvalidDataException("Package contains duplicate paths.");
                if (entry.FullName.EndsWith('/')) { Directory.CreateDirectory(target); continue; }
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                await using Stream source = entry.Open();
                await using FileStream output = new(target, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
                byte[] buffer = new byte[81920]; int read;
                while ((read = await source.ReadAsync(buffer.AsMemory(), cancellationToken)) != 0)
                {
                    totalBytes = checked(totalBytes + read);
                    if (totalBytes > options.Value.MaximumArchiveBytes)
                        throw new InvalidDataException("Package exceeds the configured unpacked-size limit.");
                    await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }
            }
            return destination;
        }
        catch
        {
            if (Directory.Exists(destination)) Directory.Delete(destination, recursive: true);
            throw;
        }
    }
}
