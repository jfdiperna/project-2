using GastosBot.Models;

namespace GastosBot.Storage;

public interface IExpenseStore
{
    Task AppendAsync(ExpenseRecord record, CancellationToken ct);

    /// <summary>Borra el último gasto cargado. Devuelve null si no había ninguno.</summary>
    Task<Expense?> RemoveLastAsync(CancellationToken ct);

    Task<IReadOnlyList<Expense>> GetMonthAsync(int year, int month, CancellationToken ct);
}
