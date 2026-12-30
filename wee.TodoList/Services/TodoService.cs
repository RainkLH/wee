using wee.TodoList.Models;

namespace wee.TodoList.Services;

public class TodoService
{
    private readonly DatabaseService _db;

    public TodoService(DatabaseService db)
    {
        _db = db;
    }

    public async Task<int> GetTodayIncompleteCountAsync()
    {
        var today = DateTime.Today.AddDays(1);
        var items = await _db.Connection.Table<TodoItem>()
            .Where(t => t.TargetDate <= today && !t.IsCompleted)
            .ToListAsync();
        return items.Count;
    }

    public async Task<int> GetTodayCompletedCountAsync()
    {
        var today = DateTime.Today.AddDays(1); ;
        var items = await _db.Connection.Table<TodoItem>()
            .Where(t => t.TargetDate == today && t.IsCompleted)
            .ToListAsync();
        return items.Count;
    }

    public async Task<List<TodoItem>> GetIncompleteItemsAsync()
    {
        var today = DateTime.Today;
        return await _db.Connection.Table<TodoItem>()
            .Where(t => t.TargetDate >= today || !t.IsCompleted)
            .ToListAsync();
    }

    public async Task<List<TodoItem>> GetHistoryItemsAsync()
    {
        var today = DateTime.Today;
        return await _db.Connection.Table<TodoItem>()
            .Where(t => t.TargetDate < today)
            .OrderByDescending(t => t.TargetDate)
            .ToListAsync();
    }

    public async Task InsertAsync(TodoItem item)
    {
        await _db.Connection.InsertAsync(item);
    }

    public async Task AddBatchAsync(List<TodoItem> items)
    {
        await _db.Connection.InsertAllAsync(items);
    }

    public async Task ToggleCompleteAsync(TodoItem item)
    {
        item.IsCompleted = !item.IsCompleted;
        item.CompletedAt = item.IsCompleted ? DateTime.Now : null;
        await _db.Connection.UpdateAsync(item);
    }

    public async Task UpdateAsync(TodoItem item)
    {
        await _db.Connection.UpdateAsync(item);
    }

    public async Task DeleteAsync(TodoItem item)
    {
        await _db.Connection.DeleteAsync(item);
    }
}
