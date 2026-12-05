using GastosBot.Models;

namespace GastosBot.Storage;

/// <summary>Planilla en memoria, para pruebas locales y tests. Se pierde al reiniciar.</summary>
public sealed class InMemoryExpenseStore : IExpenseStore
{
    private readonly List<ExpenseRecord> _records = [];
    private readonly Lock _lock = new();

    public IReadOnlyList<ExpenseRecord> Records
    {
        get { lock (_lock) return _records.ToList(); }
    }

    public Task AppendAsync(ExpenseRecord record, CancellationToken ct)
    {
        lock (_lock) _records.Add(record);
        return Task.CompletedTask;
    }

    public Task<Expense?> RemoveLastAsync(CancellationToken ct)
    {
        lock (_lock)
        {
            if (_records.Count == 0) return Task.FromResult<Expense?>(null);
            var last = _records[^1];
            _records.RemoveAt(_records.Count - 1);
            return Task.FromResult<Expense?>(last.Expense);
        }
    }

    public Task<IReadOnlyList<Expense>> GetMonthAsync(int year, int month, CancellationToken ct)
    {
        lock (_lock)
        {
            IReadOnlyList<Expense> result = _records
                .Select(r => r.Expense)
                .Where(e => e.Fecha.Year == year && e.Fecha.Month == month)
                .ToList();
            return Task.FromResult(result);
        }
    }
}
