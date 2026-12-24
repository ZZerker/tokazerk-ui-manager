namespace TokaZerkUIConfig.Domain.Ports;

public interface ISelfUpdater
{
    const string RESTART_ARGUMENT = "--updated";

    string DownloadPath { get; }

    Task<bool> ApplyAsync(string downloadedFile, CancellationToken ct);

    void CleanupOnStart();
}
