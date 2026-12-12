using LeavenOps.Api.Modules.Sales;
using LeavenOps.Api.Shared.Persistence;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Expenses;

// Shared rules for paying expenses and for the cash that leaves (or returns to) the register.
public static class ExpensePayments
{
    public const decimal MaxAmount = 1_000_000m;

    public record Validated(decimal? Amount, DateOnly PaidOn, string Method, bool FromCashRegister);

    // Amount null means "the whole balance"; the caller resolves it.
    public static Validated? Validate(ExpensePaymentRequest request, string prefix, DateOnly earliest, DateOnly today, ModelStateDictionary errors)
    {
        var paidOn = request.PaidOn ?? today;
        if (paidOn > today) errors.AddModelError($"{prefix}paidOn", "future_date");
        else if (paidOn < earliest) errors.AddModelError($"{prefix}paidOn", "before_expense");

        if (!ExpensePaymentMethod.IsValid(request.Method)) errors.AddModelError($"{prefix}method", "invalid_payment_method");

        var fromRegister = request.FromCashRegister ?? false;
        if (fromRegister && request.Method is not ExpensePaymentMethod.Cash) errors.AddModelError($"{prefix}fromCashRegister", "cash_only");
        else if (fromRegister && paidOn != today) errors.AddModelError($"{prefix}paidOn", "must_be_today");

        decimal? amount = null;
        if (request.Amount is not null)
        {
            amount = Math.Round(request.Amount.Value, 2, MidpointRounding.AwayFromZero);
            if (amount <= 0) errors.AddModelError($"{prefix}amount", "must_be_positive");
            else if (amount > MaxAmount) errors.AddModelError($"{prefix}amount", "too_large");
        }

        return errors.IsValid ? new Validated(amount, paidOn, request.Method!, fromRegister) : null;
    }

    // Locks the open register for a cash payment. Same rule as selling: it must be today's register.
    public static async Task<(CashSession? Session, string? Error)> LockOpenRegisterAsync(AppDbContext db, DateOnly today)
    {
        var session = await db.CashSessions
            .FromSql($"SELECT * FROM cash_sessions WHERE status = 'open' FOR UPDATE")
            .SingleOrDefaultAsync();
        if (session is null) return (null, "no_open_cash_session");
        if (session.BusinessDate != today) return (null, "cash_session_outdated");
        return (session, null);
    }

    public static CashMovement AddMovement(AppDbContext db, Guid sessionId, string type, decimal amount, string reason, Guid userId, DateTime now)
    {
        var movement = new CashMovement
        {
            CashSessionId = sessionId,
            Type = type,
            Amount = amount,
            Reason = reason.Length > CashMovement.ReasonMaxLength ? reason[..CashMovement.ReasonMaxLength] : reason,
            CreatedById = userId,
            CreatedAt = now,
        };
        db.CashMovements.Add(movement);
        return movement;
    }

    public static ExpensePayment Pay(Expense expense, decimal amount, Validated payment, Guid? cashMovementId, Guid? groupId, Guid userId, DateTime now)
    {
        var row = new ExpensePayment
        {
            ExpenseId = expense.Id,
            PaidOn = payment.PaidOn,
            Amount = amount,
            Method = payment.Method,
            CashMovementId = cashMovementId,
            PaymentGroupId = groupId,
            CreatedById = userId,
            CreatedAt = now,
        };
        expense.Payments.Add(row);
        expense.ApplyPayment(amount);
        return row;
    }
}
