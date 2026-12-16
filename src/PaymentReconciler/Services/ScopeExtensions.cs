namespace PaymentReconciler.Services;

/// <summary>
/// Blazor Server keeps one DI scope per browser connection, which would make a DbContext live
/// for minutes. Pages use a fresh scope (and DbContext) per operation instead.
/// </summary>
public static class ScopeExtensions
{
    public static async Task<TResult> RunAsync<TService, TResult>(this IServiceScopeFactory factory, Func<TService, Task<TResult>> work)
        where TService : notnull
    {
        await using var scope = factory.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<TService>());
    }

    public static async Task RunAsync<TService>(this IServiceScopeFactory factory, Func<TService, Task> work)
        where TService : notnull
    {
        await using var scope = factory.CreateAsyncScope();
        await work(scope.ServiceProvider.GetRequiredService<TService>());
    }
}
