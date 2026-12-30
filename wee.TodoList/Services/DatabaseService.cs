using SQLite;
using wee.TodoList.Models;

namespace wee.TodoList.Services;

public class DatabaseService
{
    private readonly SQLiteAsyncConnection _db;

    public DatabaseService()
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "wee");
        Directory.CreateDirectory(folder);
        _db = new SQLiteAsyncConnection(Path.Combine(folder, "todo.db"));
    }

    public async Task InitializeAsync()
    {
        await _db.CreateTableAsync<TodoItem>();
    }

    public SQLiteAsyncConnection Connection => _db;
}
