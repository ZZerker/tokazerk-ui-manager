using Xunit;

namespace TokaZerkUIConfig.Infrastructure.Tests;

public sealed class WindowsFactAttribute : FactAttribute
{
    public WindowsFactAttribute()
    {
        if (!OperatingSystem.IsWindows())
        {
            this.Skip = "Uses Windows drive paths.";
        }
    }
}
