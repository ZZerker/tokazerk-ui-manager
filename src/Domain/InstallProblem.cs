namespace TokaZerkUIConfig.Domain;

public enum InstallProblemCode
{
    GameRunning,
    NoWriteAccess,
    FileInUse,
    DiskFull,
    Offline,
    GitHubLimit,
    GitHubError,
    NoRelease,
    OnlyBetaRelease,
    DamagedDownload,
    MapsFailed,
    NotAGameFolder,
    GitCheckout,
    LinkedFolder,
    CannotReadUi,
    MadeForEden,
    LauncherNotFound,
    LauncherRunning,
    LauncherRightsDeclined,
    LauncherOriginalsMissing,
    Unknown,
}

public sealed record InstallProblem(InstallProblemCode Code, string What, string WhatToDo, string? Detail = null)
{
    public static InstallProblem GameRunning() =>
        new(InstallProblemCode.GameRunning, "Dark Age of Camelot is running", "Close the game and try again.");

    public static InstallProblem NoWriteAccess(string folder, string? detail = null) =>
        new(InstallProblemCode.NoWriteAccess, $"The tool is not allowed to write to {folder}", "Start the tool as administrator, or give your user write access to that folder.", detail);

    public static InstallProblem FileInUse(string path, string? detail = null) =>
        new(InstallProblemCode.FileInUse, $"Another program is using a file in {path}", "Close programs that have this folder open, for example the game, an editor or Explorer, and try again.", detail);

    public static InstallProblem DiskFull(string? drive, long neededBytes, long freeBytes, string? detail = null) =>
        new(
            InstallProblemCode.DiskFull,
            drive is null ? "The drive is full" : $"Not enough free space on {drive}",
            neededBytes > 0 ? $"The installation needs {ToMegabytes(neededBytes)} MB, {ToMegabytes(freeBytes)} MB are free. Free some space and try again." : "Free some space and try again.",
            detail);

    public static InstallProblem Offline(string? detail = null) =>
        new(InstallProblemCode.Offline, "GitHub cannot be reached", "Check your internet connection and try again.", detail);

    public static InstallProblem GitHubLimit(DateTimeOffset? reset) =>
        new(
            InstallProblemCode.GitHubLimit,
            "GitHub allows no more requests from your connection for now",
            reset is null ? "Try again in an hour." : $"Try again after {reset.Value.ToLocalTime():HH:mm}.");

    public static InstallProblem GitHubError(string? detail) =>
        new(InstallProblemCode.GitHubError, "GitHub answered with an error", "Try again in a few minutes.", detail);

    public static InstallProblem NoRelease() =>
        new(InstallProblemCode.NoRelease, "No TokaZerk UI release was found on GitHub", "Try again later.");

    public static InstallProblem OnlyBetaRelease(SemVer version) =>
        new(InstallProblemCode.OnlyBetaRelease, "There is no stable release for this tool yet", $"You can install the beta {version}.");

    public static InstallProblem DamagedDownload(string? detail) =>
        new(InstallProblemCode.DamagedDownload, "The downloaded file is damaged or incomplete", "Try again. If it happens again, the release itself is broken.", detail);

    public static InstallProblem MapsFailed(InstallProblem reason) =>
        new(InstallProblemCode.MapsFailed, "The maps could not be installed", $"{reason.What}. {reason.WhatToDo} You can also install the UI without new maps.", reason.Detail);

    public static InstallProblem NotAGameFolder() =>
        new(InstallProblemCode.NotAGameFolder, "This is not a Dark Age of Camelot folder", "Choose the folder that contains camelot.exe and a ui folder.");

    public static InstallProblem GitCheckout(string folder) =>
        new(InstallProblemCode.GitCheckout, $"{folder} is a git checkout", "The tool does not replace it, because uncommitted work would be lost. Update it with git, or move it away.");

    public static InstallProblem LinkedFolder(string path) =>
        new(InstallProblemCode.LinkedFolder, $"{path} is a link to another place", "The tool does not follow links. Replace the link with a normal folder.");

    public static InstallProblem CannotReadUi(string folder, string? detail) =>
        new(InstallProblemCode.CannotReadUi, $"The tool cannot read {folder}", "Check that your user may open this folder, then try again.", detail);

    public static InstallProblem MadeForEden() =>
        new(
            InstallProblemCode.MadeForEden,
            "This UI is made for Eden",
            "You can use it on Blackthorn too, and you get the maps and the war map that fit there. But there is no special Blackthorn version: some windows and information may be wrong or missing. If you already use another UI, it is saved as a backup first.");

    public static InstallProblem LauncherNotFound() =>
        new(InstallProblemCode.LauncherNotFound, "The Eden launcher was not found", "Install it, or switch off the launcher maps.");

    public static InstallProblem LauncherRunning() =>
        new(InstallProblemCode.LauncherRunning, "The Eden launcher is running", "Close it, also next to the clock in the taskbar, and try again.");

    public static InstallProblem LauncherRightsDeclined() =>
        new(InstallProblemCode.LauncherRightsDeclined, "The launcher maps were not changed", "Windows needs your permission for that. Try again and choose Yes.");

    public static InstallProblem LauncherOriginalsMissing() =>
        new(InstallProblemCode.LauncherOriginalsMissing, "Not all original launcher maps could be restored", "Install the Eden launcher again to get them back.");

    public static InstallProblem Unknown(string? detail) =>
        new(InstallProblemCode.Unknown, "Something unexpected went wrong", "Try again. If it stays, send us the copied details.", detail);

    private static long ToMegabytes(long bytes) => bytes / (1024 * 1024);
}

public sealed class InstallProblemException(InstallProblem problem, Exception? inner = null) : Exception(problem.What, inner)
{
    public InstallProblem Problem { get; } = problem;
}
