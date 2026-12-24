namespace TokaZerkUIConfig.Domain;

public sealed record UiBackup(string Path, string Name, DateTime Created, long Bytes);
