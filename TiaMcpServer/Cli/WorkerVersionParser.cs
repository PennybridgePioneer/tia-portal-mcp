namespace TiaMcpServer.Cli;

public sealed record WorkerVersionParseResult(bool IsValid, string? Version, string? Error);

public static class WorkerVersionParser
{
    public const string Flag = "--worker-version";

    public static WorkerVersionParseResult Parse(string[] args)
    {
        var option = StartupOptionReader.ReadSingle(args, Flag);
        if (option.Error is not null)
            return new(false, null, option.Error);
        if (option.Value is null)
            return new(true, null, null);
        if (string.Equals(option.Value, "V20", StringComparison.OrdinalIgnoreCase))
            return new(true, "V20", null);
        if (string.Equals(option.Value, "V21", StringComparison.OrdinalIgnoreCase))
            return new(true, "V21", null);
        return new(false, null, $"Invalid {Flag} value '{option.Value}'. Valid values: V20, V21.");
    }
}
