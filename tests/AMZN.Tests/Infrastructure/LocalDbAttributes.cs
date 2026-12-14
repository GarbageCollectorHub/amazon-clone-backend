using Xunit;

namespace AMZN.Tests.Infrastructure;

// Атрибуты только включают SQL-тесты. Временную базу создаёт LocalDatabase.RunAsync.
internal sealed class LocalDbFactAttribute : FactAttribute
{
    public LocalDbFactAttribute()
    {
        Skip = LocalDatabase.SkipReason;
    }
}

internal sealed class LocalDbTheoryAttribute : TheoryAttribute
{
    public LocalDbTheoryAttribute()
    {
        Skip = LocalDatabase.SkipReason;
    }
}
