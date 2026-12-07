using AMZN.Middleware;

namespace AMZN.ErrorHandling;

public static class ExceptionHandlingExtensions
{
    public static void UseAmznExceptionHandling(this WebApplication app)
    {
        app.UseMiddleware<ApiExceptionMiddleware>();

        if (!app.Environment.IsDevelopment())
        {
            // При сбое в админке показываем HTML-страницу /Home/Error.
            // Для /api её обработчик не запускаем: API-клиент ждёт JSON с нужным HTTP-статусом.
            // Например, для отсутствующего товара ApiExceptionMiddleware вернёт 404, а не страницу 500.
            app.UseWhen(context => !context.Request.Path.StartsWithSegments("/api"), mvc =>
            {
                mvc.UseExceptionHandler("/Home/Error");
            });
        }
    }
}
