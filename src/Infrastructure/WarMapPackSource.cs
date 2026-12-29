using System.IO.Compression;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Infrastructure;

/// <summary>The published war maps for the preview. They are kept in memory only, nothing is installed.</summary>
public sealed class WarMapPackSource(IReleaseSource releaseSource)
{
    private readonly SemaphoreSlim loadLock = new(1, 1);
    private readonly Dictionary<string, IReadOnlyDictionary<string, byte[]>> cached = [];

    public async Task<IReadOnlyDictionary<string, byte[]>?> LoadAsync(WarMapSet warMaps, ServerKind server, CancellationToken ct)
    {
        var assetName = warMaps.AssetName(server);
        await this.loadLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (this.cached.TryGetValue(assetName, out var hit))
            {
                return hit;
            }

            var release = await releaseSource
                .GetNewestWithAssetAsync(
                    ReleaseRepositories.MAPS_OWNER,
                    ReleaseRepositories.MAPS_REPO,
                    name => name.Equals(assetName, StringComparison.OrdinalIgnoreCase),
                    ct)
                .ConfigureAwait(false);
            if (release is null)
            {
                return null;
            }

            var tempPath = Path.GetTempFileName();
            try
            {
                await releaseSource.DownloadAsync(release.AssetUrl, tempPath, null, ct).ConfigureAwait(false);
                return this.cached[assetName] = ReadFiles(tempPath);
            }
            finally
            {
                File.Delete(tempPath);
            }
        }
        finally
        {
            this.loadLock.Release();
        }
    }

    private static Dictionary<string, byte[]> ReadFiles(string zipPath)
    {
        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var entry in archive.Entries.Where(entry => entry.Name.Length > 0))
        {
            using var stream = entry.Open();
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            files[entry.FullName] = buffer.ToArray();
        }

        return files;
    }
}
