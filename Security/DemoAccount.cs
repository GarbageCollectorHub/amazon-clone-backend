namespace AMZN.Security;

internal static class DemoAccount
{
    // Публичный вход разрешён только для выделенной записи в демонстрационной БД.
    // Нельзя принимать ID из запроса или искать замену по email, если запись удалена.
    internal static readonly Guid UserId = new("48af888c-64f3-4149-a660-fa0cbea2577e");
}
