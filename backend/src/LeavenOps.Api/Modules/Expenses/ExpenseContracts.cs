namespace LeavenOps.Api.Modules.Expenses;

public record ExpenseCategoryRequest(string? Name, string? Type, int? SortOrder);

public record ExpenseCategoryResponse(Guid Id, string Name, string Type, int SortOrder, bool IsActive, bool IsWages)
{
    public static ExpenseCategoryResponse From(ExpenseCategory c) => new(c.Id, c.Name, c.Type, c.SortOrder, c.IsActive, c.IsWages);
}

// A payment for one expense. Amount defaults to the whole balance; PaidOn defaults to today.
public record ExpensePaymentRequest(Guid? IdempotencyKey, decimal? Amount, DateOnly? PaidOn, string? Method, bool? FromCashRegister);

// Payment null = the expense is recorded as pending ("por pagar").
public record RecordExpenseRequest(
    Guid? IdempotencyKey,
    DateOnly? IncurredOn,
    Guid? CategoryId,
    string? Description,
    decimal? Amount,
    Guid? PersonId,
    Guid? SupplierId,
    string? Kind,
    string? Notes,
    ExpensePaymentRequest? Payment,
    Guid? RecurringExpenseId);

// PersonId changes who is paid (null keeps it).
// A null field keeps its value; ClearPerson removes the person ("No aplica"), never on wages.
public record UpdateExpenseRequest(string? Description, Guid? PersonId, string? Notes, bool ClearPerson = false);

public record CancelExpenseRequest(string? Reason);

// Pays what is owed to a payee, oldest expense first ("Pagar semana").
public record PayBalanceRequest(Guid? IdempotencyKey, Guid? PersonId, decimal? Amount, DateOnly? PaidOn, string? Method, bool? FromCashRegister);

public record ConvertCashMovementRequest(Guid? CategoryId, string? Description, Guid? PersonId, string? Notes);

public record ExpensePaymentResponse(Guid Id, DateOnly PaidOn, decimal Amount, string Method, bool FromCashRegister, string CreatedByName, DateTime CreatedAt);

public record ExpenseResponse(
    Guid Id,
    int Number,
    string Folio,
    DateOnly IncurredOn,
    Guid CategoryId,
    string CategoryName,
    string CategoryType,
    string Description,
    decimal Amount,
    decimal PaidAmount,
    decimal Balance,
    string PaymentStatus,
    Guid? PersonId,
    string? Payee,
    Guid? SupplierId,
    string? SupplierName,
    string Kind,
    bool FromCashMovement,
    Guid? RecurringExpenseId,
    string? Period,
    string? Notes,
    string Status,
    DateTime CreatedAt,
    string CreatedByName,
    DateTime? CancelledAt,
    string? CancelledByName,
    string? CancelReason,
    List<ExpensePaymentResponse> Payments)
{
    // Expects Category, Supplier, CreatedBy, CancelledBy and Payments (with CreatedBy) to be loaded.
    public static ExpenseResponse From(Expense e) => new(
        e.Id, e.Number, e.Folio, e.IncurredOn, e.CategoryId, e.Category.Name, e.Category.Type, e.Description, e.Amount,
        e.PaidAmount, e.Balance, e.PaymentStatus, e.PersonId, e.Payee, e.SupplierId, e.Supplier?.Name, e.Kind, e.SourceCashMovementId is not null,
        e.RecurringExpenseId, e.Period, e.Notes, e.Status, e.CreatedAt, e.CreatedBy.Name, e.CancelledAt, e.CancelledBy?.Name,
        e.CancelReason,
        e.Payments.OrderBy(p => p.CreatedAt)
            .Select(p => new ExpensePaymentResponse(p.Id, p.PaidOn, p.Amount, p.Method, p.CashMovementId is not null, p.CreatedBy.Name, p.CreatedAt))
            .ToList());
}

public record ExpenseSummaryResponse(
    Guid Id,
    string Folio,
    DateOnly IncurredOn,
    string CategoryName,
    string CategoryType,
    string Description,
    Guid? PersonId,
    string? Payee,
    decimal Amount,
    decimal Balance,
    string PaymentStatus,
    string Kind,
    string Status);

public record PayeeBalanceResponse(Guid PersonId, string Payee, decimal Owed, int PendingCount, DateOnly OldestIncurredOn);

// One week (Monday to Sunday) that still has unpaid wages and no rest day yet. InProgress: the week
// has not ended (Sunday counts as ended), so the screen starts its rest day at $0.
public record RestDayWeekResponse(
    DateOnly WeekStart,
    DateOnly WeekEnd,
    int DaysWorked,
    decimal? DailyRate,
    decimal? SuggestedRestDay,
    bool InProgress);

// What "Pagar semana" shows: everything owed and the rest day of each pending week, oldest first.
public record PayeeWeeksResponse(Guid PersonId, string Payee, decimal Owed, List<RestDayWeekResponse> Weeks);

public record PayBalanceResponse(Guid PersonId, string Payee, decimal Paid, decimal Owed, List<ExpenseSummaryResponse> Expenses);
