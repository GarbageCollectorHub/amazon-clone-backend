using Xunit;

namespace AMZN.Tests.Infrastructure;

// Атрибут только включает SQL-тест. Временную базу создаёт LocalDatabase.RunAsync.
internal sealed class LocalDbFactAttribute : FactAttribute
{
    public LocalDbFactAttribute()
    {
        Skip = LocalDatabase.SkipReason;
    }
}
