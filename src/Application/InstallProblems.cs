using System.Net;
using TokaZerkUIConfig.Domain;

namespace TokaZerkUIConfig.Application;

public static class InstallProblems
{
    private const int SHARING_VIOLATION = unchecked((int)0x80070020);
    private const int LOCK_VIOLATION = unchecked((int)0x80070021);
    private const int HANDLE_DISK_FULL = unchecked((int)0x80070027);
    private const int DISK_FULL = unchecked((int)0x80070070);
    private const int LINUX_NO_SPACE = 28;

    public static InstallProblem From(Exception exception, string folder) => exception switch
    {
        InstallProblemException known => known.Problem,
        HttpRequestException { StatusCode: null } => InstallProblem.Offline(exception.ToString()),
        HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests } => InstallProblem.GitHubLimit(null),
        HttpRequestException => InstallProblem.GitHubError(exception.ToString()),
        // HttpClient reports its own timeout as a cancellation.
        OperationCanceledException { InnerException: TimeoutException } => InstallProblem.Offline(exception.ToString()),
        HttpIOException => InstallProblem.Offline(exception.ToString()),
        InvalidDataException => InstallProblem.DamagedDownload(exception.ToString()),
        UnauthorizedAccessException => InstallProblem.NoWriteAccess(folder, exception.ToString()),
        IOException { HResult: SHARING_VIOLATION or LOCK_VIOLATION } => InstallProblem.FileInUse(folder, exception.ToString()),
        IOException { HResult: DISK_FULL or HANDLE_DISK_FULL or LINUX_NO_SPACE } => InstallProblem.DiskFull(null, 0, 0, exception.ToString()),
        IOException { InnerException: System.Net.Sockets.SocketException } => InstallProblem.Offline(exception.ToString()),
        _ => InstallProblem.Unknown(exception.ToString()),
    };
}
