using wee.Memo.Models;

namespace wee.Memo.Services;

public class MemoService
{
    private readonly DatabaseService _db;

    public MemoService(DatabaseService db)
    {
        _db = db;
    }

    public async Task<List<MemoItem>> GetAllAsync()
    {
        return await _db.Connection.Table<MemoItem>()
            .OrderByDescending(m => m.CreatedAt)
            .ToListAsync();
    }

    public async Task<List<MemoItem>> SearchAsync(string keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
            return await GetAllAsync();

        return await _db.Connection.Table<MemoItem>()
            .Where(m => m.PlainText.Contains(keyword))
            .OrderByDescending(m => m.CreatedAt)
            .ToListAsync();
    }

    public async Task<List<MemoItem>> GetPinnedAsync()
    {
        return await _db.Connection.Table<MemoItem>()
            .Where(m => m.IsPinned)
            .ToListAsync();
    }

    public async Task InsertAsync(MemoItem item)
    {
        await _db.Connection.InsertAsync(item);
    }

    public async Task UpdateAsync(MemoItem item)
    {
        await _db.Connection.UpdateAsync(item);
    }

    public async Task DeleteAsync(MemoItem item)
    {
        await _db.Connection.DeleteAsync(item);
    }
}
