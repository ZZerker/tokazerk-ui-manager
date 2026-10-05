using System.IO.Compression;
using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Infrastructure;

public sealed class GitHubMapPreviewSource(IReleaseSource releaseSource) : IMapPreviewSource
{
    private readonly SemaphoreSlim loadLock = new(1, 1);
    private IReadOnlyDictionary<string, byte[]>? cached;

    public async Task<IReadOnlyDictionary<string, byte[]>> LoadAsync(CancellationToken ct)
    {
        await this.loadLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (this.cached is not null)
            {
                return this.cached;
            }

            var release = await releaseSource
                .GetLatestAsync(ReleaseRepositories.MAPS_OWNER, ReleaseRepositories.MAPS_REPO, false, ReleaseRepositories.IsMapPreviewsAsset, ct)
                .ConfigureAwait(false);
            if (release is null)
            {
                return new Dictionary<string, byte[]>();
            }

            var tempPath = Path.GetTempFileName();
            try
            {
                await releaseSource.DownloadAsync(release.AssetUrl, tempPath, null, ct).ConfigureAwait(false);
                var previews = await Task.Run(() => ReadPreviews(tempPath, ct), ct).ConfigureAwait(false);
                this.cached = previews;
                return previews;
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

    private static Dictionary<string, byte[]> ReadPreviews(string zipPath, CancellationToken ct)
    {
        var result = new Dictionary<string, byte[]>(StringComparer.Ordinal);

        using var archive = ZipFile.OpenRead(zipPath);
        foreach (var entry in archive.Entries)
        {
            ct.ThrowIfCancellationRequested();
            if (!entry.Name.EndsWith(".dds", StringComparison.OrdinalIgnoreCase) || entry.FullName != entry.Name)
            {
                continue;
            }

            var id = Path.GetFileNameWithoutExtension(entry.Name);
            using var stream = entry.Open();
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            result[id] = DdsThumbnailSource.DecodePng(buffer.ToArray(), entry.FullName);
        }

        return result;
    }
}
