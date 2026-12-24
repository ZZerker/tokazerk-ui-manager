using TokaZerkUIConfig.Domain;

namespace TokaZerkUIConfig.Application;

public enum InstallStep
{
    Checking,
    DownloadingUi,
    Preparing,
    InstallingMaps,
    BackingUp,
    Replacing,
}

public sealed record InstallProgress(InstallStep Step, double? Fraction = null);

public sealed record InstallResult(InstallProblem? Problem, string? BackupPath, IReadOnlyList<string> Warnings, bool Cancelled = false)
{
    public bool Success => this.Problem is null && !this.Cancelled;

    public static InstallResult Ok(string? backupPath, IReadOnlyList<string> warnings) => new(null, backupPath, warnings);

    public static InstallResult Fail(InstallProblem problem) => new(problem, null, []);

    public static InstallResult Cancel() => new(null, null, [], true);
}
