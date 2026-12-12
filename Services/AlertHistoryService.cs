using SQLite;

namespace DetectorBarulho.Services;

internal sealed class AlertHistoryService
{
    private readonly SQLiteAsyncConnection _database;

    public AlertHistoryService()
    {
        var databasePath = Path.Combine(FileSystem.AppDataDirectory, "alerts.db3");
        _database = new SQLiteAsyncConnection(databasePath);
    }

    public async Task AddAsync(NoiseAlert alert)
    {
        await _database.CreateTableAsync<NoiseAlert>();
        await _database.InsertAsync(alert);
    }

    public async Task<List<NoiseAlert>> GetRecentAsync(int limit)
    {
        await _database.CreateTableAsync<NoiseAlert>();
        return await _database.Table<NoiseAlert>()
            .OrderByDescending(alert => alert.OccurredAt)
            .Take(limit)
            .ToListAsync();
    }
}
