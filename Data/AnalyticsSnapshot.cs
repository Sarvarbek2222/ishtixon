/// <summary>
/// Admin "Tahlil" va haftalik guruhlar uchun tayyor ma'lumot. Sahifa oxirgi tayyor natijani darhol oladi,
/// eskirgan bo'lsa (StaleAfter) yangisi fonda hisoblanadi. Juda eskirgan yoki hali yo'q bo'lsa — kutiladi.
/// </summary>
public class AnalyticsSnapshot : BackgroundService
{
    private static readonly TimeSpan StaleAfter = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(2);

    public sealed record Data(PlatformStats Platform, List<UserStats> Students, LeagueData League, DateTime BuiltAt);

    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<AnalyticsSnapshot> _log;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private volatile Data? _data;
    private int _refreshing;

    public AnalyticsSnapshot(IServiceScopeFactory scopes, ILogger<AnalyticsSnapshot> log)
    {
        _scopes = scopes;
        _log = log;
    }

    public async Task<Data> GetAsync()
    {
        var d = _data;
        if (d == null || DateTime.UtcNow - d.BuiltAt > MaxAge) return await RefreshAsync();
        if (DateTime.UtcNow - d.BuiltAt > StaleAfter && Interlocked.Exchange(ref _refreshing, 1) == 0)
            _ = Task.Run(async () =>
            {
                try { await RefreshAsync(); }
                catch (Exception ex) { _log.LogWarning(ex, "Tahlil ma'lumotini fonda yangilab bo'lmadi"); }
                finally { Interlocked.Exchange(ref _refreshing, 0); }
            });
        return d;
    }

    private async Task<Data> RefreshAsync()
    {
        await _gate.WaitAsync();
        try
        {
            // Navbatda turganda boshqa so'rov yangilagan bo'lsa — qayta hisoblamaymiz
            if (_data is { } fresh && DateTime.UtcNow - fresh.BuiltAt < TimeSpan.FromSeconds(3)) return fresh;

            using var scope = _scopes.CreateScope();
            var stats = scope.ServiceProvider.GetRequiredService<StatsService>();
            var (platform, students, week) = await stats.GetAdminDataAsync();
            var data = new Data(platform, students, League.Build(students, week, DateTime.UtcNow), DateTime.UtcNow);
            _data = data;
            return data;
        }
        finally
        {
            _gate.Release();
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Sayt ishga tushishi bilan natijani oldindan tayyorlab qo'yamiz
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
            await RefreshAsync();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _log.LogWarning(ex, "Tahlil ma'lumotini oldindan tayyorlab bo'lmadi"); }
    }
}
