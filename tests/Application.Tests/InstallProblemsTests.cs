using System.Net;
using TokaZerkUIConfig.Domain;
using Xunit;

namespace TokaZerkUIConfig.Application.Tests;

public class InstallProblemsTests
{
    public static TheoryData<Exception, InstallProblemCode> Cases => new()
    {
        { new InstallProblemException(InstallProblem.GameRunning()), InstallProblemCode.GameRunning },
        { new HttpRequestException("dns"), InstallProblemCode.Offline },
        { new HttpRequestException("limit", null, HttpStatusCode.TooManyRequests), InstallProblemCode.GitHubLimit },
        { new HttpRequestException("server", null, HttpStatusCode.BadGateway), InstallProblemCode.GitHubError },
        { new TaskCanceledException("timeout", new TimeoutException()), InstallProblemCode.Offline },
        { new InvalidDataException("zip"), InstallProblemCode.DamagedDownload },
        { new UnauthorizedAccessException(), InstallProblemCode.NoWriteAccess },
        { new IOException("shared", unchecked((int)0x80070020)), InstallProblemCode.FileInUse },
        { new IOException("full", unchecked((int)0x80070070)), InstallProblemCode.DiskFull },
        { new InvalidOperationException("bug"), InstallProblemCode.Unknown },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void ExceptionsBecomeProblemsWithAdvice(Exception exception, InstallProblemCode expected)
    {
        var problem = InstallProblems.From(exception, "ui");

        Assert.Equal(expected, problem.Code);
        Assert.False(string.IsNullOrWhiteSpace(problem.WhatToDo));
    }
}
