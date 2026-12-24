namespace TokaZerkUIConfig.Domain.Ports;

public interface IToolLog
{
    string? FilePath { get; }

    void Write(string message);
}
