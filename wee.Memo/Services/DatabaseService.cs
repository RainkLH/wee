using SQLite;
using wee.Memo.Models;

namespace wee.Memo.Services;

public class DatabaseService
{
    private readonly SQLiteAsyncConnection _connection;

    public SQLiteAsyncConnection Connection => _connection;

    public DatabaseService()
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "wee");
        Directory.CreateDirectory(folder);
        var dbPath = Path.Combine(folder, "memo.db");
        _connection = new SQLiteAsyncConnection(dbPath,
            SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create | SQLiteOpenFlags.SharedCache);
    }

    public async Task InitializeAsync()
    {
        await _connection.CreateTableAsync<MemoItem>();
    }
}
