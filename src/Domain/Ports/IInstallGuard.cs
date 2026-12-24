namespace TokaZerkUIConfig.Domain.Ports;

public interface IInstallGuard
{
    Task EnsureReadyAsync(UiInstall install, CancellationToken ct);
}
