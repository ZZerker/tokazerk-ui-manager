namespace TokaZerkUIConfig.Domain.Ports;

public interface IVariantStore
{
    /// <summary>False if the installed UI is too old and does not have the files of this choice.</summary>
    bool IsAvailable(string customPath, Variant variant, VariantChoice choice);

    Task ApplyAsync(string customPath, Variant variant, VariantChoice choice, CancellationToken ct);
}
