using TiaMcpServer.Cli;
using Xunit;

namespace TiaMcpServer.Tests.Cli;

public class WorkerVersionParserTests
{
    [Fact]
    public void NoOptionPreservesAutomaticSelection()
    {
        var result = WorkerVersionParser.Parse([]);
        Assert.True(result.IsValid);
        Assert.Null(result.Version);
    }

    [Theory]
    [InlineData("--worker-version", "v20", "V20")]
    [InlineData("--WORKER-VERSION", "V21", "V21")]
    [InlineData("--worker-version=v20", null, "V20")]
    public void ParsesSupportedVersions(string flag, string? value, string expected)
    {
        var result = WorkerVersionParser.Parse(value is null ? [flag] : [flag, value]);
        Assert.True(result.IsValid, result.Error);
        Assert.Equal(expected, result.Version);
    }

    [Theory]
    [InlineData("--worker-version")]
    [InlineData("--worker-version=")]
    [InlineData("--worker-version", "V19")]
    [InlineData("--worker-version", "V20", "--worker-version", "V21")]
    public void RejectsInvalidOptions(params string[] args)
    {
        var result = WorkerVersionParser.Parse(args);
        Assert.False(result.IsValid);
        Assert.NotNull(result.Error);
    }

    [Theory]
    [InlineData("--worker-version", "V20")]
    [InlineData("--worker-version=V21")]
    public async Task StartupAcceptsVersionWithoutConfiguredProject(params string[] args)
    {
        var result = await StartupProcess.RunAsync(null, args);
        Assert.Equal(0, result.ExitCode);
        Assert.DoesNotContain("Error:", result.StandardError, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StartupRejectsUnknownVersion()
    {
        var result = await StartupProcess.RunAsync(null, "--worker-version", "V19");
        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Invalid --worker-version", result.StandardError, StringComparison.Ordinal);
    }
}
