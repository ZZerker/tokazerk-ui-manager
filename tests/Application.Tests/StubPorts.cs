using TokaZerkUIConfig.Domain;
using TokaZerkUIConfig.Domain.Ports;

namespace TokaZerkUIConfig.Application.Tests;

internal sealed class StubFontDefinitionStore : IFontDefinitionStore
{
    public FontSettings Stored { get; set; } = FontSettings.Default;
    public FontSettings? LastWritten { get; private set; }
    public bool ThrowNotFoundOnRead { get; set; }

    public Task<FontSettings> ReadAsync(string customPath, CancellationToken ct) =>
            this.ThrowNotFoundOnRead
            ? throw new FontDefinitionsNotFoundException(["TokaSmall"])
            : Task.FromResult(this.Stored);

    public Task WriteAsync(string customPath, FontSettings settings, CancellationToken ct)
    {
        this.LastWritten = settings;
        this.Stored = settings;
        return Task.CompletedTask;
    }
}

internal sealed class StubVariantStore : IVariantStore
{
    public List<(Variant Variant, VariantChoice Choice)> Applied { get; } = [];

    public Task ApplyAsync(string customPath, Variant variant, VariantChoice choice, CancellationToken ct)
    {
        this.Applied.Add((variant, choice));
        return Task.CompletedTask;
    }
}

internal sealed class StubSettingsRepository : ISettingsRepository
{
    public UiSettings? Stored { get; set; }
    public Exception? LoadException { get; set; }

    public Task<UiSettings?> LoadAsync(string customPath, CancellationToken ct)
    {
        if (this.LoadException is not null)
        {
            throw this.LoadException;
        }

        return Task.FromResult(this.Stored);
    }

    public Task SaveAsync(string customPath, UiSettings settings, CancellationToken ct)
    {
        this.Stored = settings;
        return Task.CompletedTask;
    }
}

internal sealed class StubToolConfigStore : IToolConfigStore
{
    public ToolConfig Stored { get; set; } = ToolConfig.Default;

    public Task<ToolConfig?> LoadAsync(CancellationToken ct) => Task.FromResult<ToolConfig?>(this.Stored);

    public Task SaveAsync(ToolConfig config, CancellationToken ct)
    {
        this.Stored = config;
        return Task.CompletedTask;
    }
}

internal sealed class StubInstalledUiReader : IInstalledUiReader
{
    public InstalledUi InstalledUi { get; set; } = new(InstalledUiKind.TokaZerk, new SemVer(1, 0, 12));

    public Task<InstalledUi> ReadAsync(string customPath, CancellationToken ct) => Task.FromResult(this.InstalledUi);
}

internal sealed class StubReleaseSource : IReleaseSource
{
    public Dictionary<string, ReleaseInfo?> ReleaseByRepo { get; } = [];
    public Dictionary<string, ReleaseInfo?> BetaByRepo { get; } = [];
    public List<(string Url, string DestinationFile)> Downloads { get; } = [];
    public List<string> Calls { get; } = [];
    public List<bool> IncludePreReleaseRequests { get; } = [];
    public List<Func<string, bool>> Filters { get; } = [];
    public Exception? DownloadException { get; set; }

    public Task<ReleaseInfo?> GetLatestAsync(string owner, string repo, bool includePreReleases, Func<string, bool> assetFilter, CancellationToken ct)
    {
        this.IncludePreReleaseRequests.Add(includePreReleases);
        this.Filters.Add(assetFilter);
        return Task.FromResult(this.ReleaseByRepo.GetValueOrDefault(repo) ?? (includePreReleases ? this.BetaByRepo.GetValueOrDefault(repo) : null));
    }

    public Task<ReleaseInfo?> GetNewestWithAssetAsync(string owner, string repo, Func<string, bool> assetFilter, CancellationToken ct)
    {
        this.Filters.Add(assetFilter);
        return Task.FromResult(this.ReleaseByRepo.GetValueOrDefault(repo));
    }

    public Task DownloadAsync(string url, string destinationFile, IProgress<double>? progress, CancellationToken ct)
    {
        this.Downloads.Add((url, destinationFile));
        this.Calls.Add("Download");
        return this.DownloadException is null ? Task.CompletedTask : throw this.DownloadException;
    }
}

internal sealed class StubToolLog : IToolLog
{
    public string? FilePath => null;

    public void Write(string message)
    {
    }
}

internal sealed class StubUiArchiveStore : IUiArchiveStore
{
    public List<string> Calls { get; } = [];

    public string CreateDownloadPath(string customPath) => "download.zip";

    public void DiscardDownload(string downloadPath)
    {
        this.Calls.Add("DiscardDownload");
    }

    public Task<string> ArchiveAsync(string customPath, CancellationToken ct) => throw new NotSupportedException();

    public string CreateStagingPath(string customPath) => throw new NotSupportedException();

    public void DiscardStaging(string stagingPath) => throw new NotSupportedException();

    public Task ExtractReleaseAsync(string zipPath, string stagingPath, CancellationToken ct) => throw new NotSupportedException();

    public Task ExtractBackupAsync(string zipPath, string stagingPath, CancellationToken ct) => throw new NotSupportedException();

    public Task CopyMapsAsync(string customPath, string stagingPath, CancellationToken ct) => throw new NotSupportedException();

    public Task SwapAsync(string stagingPath, string customPath) => throw new NotSupportedException();

    public IReadOnlyList<UiBackup> ListBackups(string customPath) => throw new NotSupportedException();

    public void PruneOwnBackups(string customPath, string newestBackupPath) => throw new NotSupportedException();
}

internal sealed class StubPreviewRenderer : IUiPreviewRenderer
{
    public int InvalidateCalls { get; private set; }

    public Task<PreviewImage> RenderAsync(string customPath, string windowId, FontSettings settings, VariantSelection variants, CancellationToken ct) =>
        throw new NotSupportedException();

    public Task<ScenePreview> RenderSceneAsync(string customPath, FontSettings fonts, VariantSelection variants, CancellationToken ct) =>
        throw new NotSupportedException();

    public Task<SceneFrame?> PlaySceneAsync(TimeSpan elapsed, CancellationToken ct) => throw new NotSupportedException();

    public void Invalidate()
    {
        this.InvalidateCalls++;
    }
}

internal sealed class StubBackupStore : IBackupStore
{
    public bool Cleared { get; private set; }

    public Task BackupAsync(string customPath, string relativePath, CancellationToken ct) => Task.CompletedTask;

    public Task<bool> RestoreAsync(string customPath, string relativePath, CancellationToken ct) => Task.FromResult(false);

    public Task ClearAsync(string customPath, CancellationToken ct)
    {
        this.Cleared = true;
        return Task.CompletedTask;
    }
}

internal sealed class StubWarMapStore : IWarMapStore
{
    public int ApplyCalls { get; private set; }
    public InstalledWarMaps? Installed { get; set; }

    public Task<InstalledWarMaps?> ReadInstalledAsync(string customPath, CancellationToken ct) => Task.FromResult(this.Installed);

    public Task ApplyAsync(string customPath, string zipPath, InstalledWarMaps warMaps, CancellationToken ct)
    {
        this.ApplyCalls++;
        this.Installed = warMaps;
        return Task.CompletedTask;
    }
}

internal sealed class StubMapPackStore : IMapPackStore
{
    public List<string> Applied { get; } = [];
    public InstalledMapPack? Installed { get; set; }

    public Task<InstalledMapPack?> ReadInstalledAsync(string customPath, CancellationToken ct) => Task.FromResult(this.Installed);

    public Task ApplyAsync(string customPath, string zipPath, InstalledMapPack pack, CancellationToken ct)
    {
        this.Applied.Add(zipPath);
        this.Installed = pack;
        return Task.CompletedTask;
    }

    public string? FindMapsFolder(string customPath) => null;
}
