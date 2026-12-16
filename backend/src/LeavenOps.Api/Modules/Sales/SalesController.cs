using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Shared.Persistence;
using LeavenOps.Api.Shared.Time;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LeavenOps.Api.Modules.Production;

namespace LeavenOps.Api.Modules.Sales;

// Both roles sell. The cashier only sees the sales of the open register (section 6).
[ApiController]
[Route("api/sales")]
[Authorize]
public class SalesController(AppDbContext db, BusinessClock clock, ProductStockLedger stock) : ControllerBase
{
    public const int MaxLines = 100;
    public const int MaxQuantity = 9_999;

    // POST /api/sales
    // Idempotent: sending the same idempotency key twice returns the sale saved the first time.
    [HttpPost]
    public async Task<ActionResult<SaleResponse>> Store(RecordSaleRequest request)
    {
        if (request.IdempotencyKey is null || request.IdempotencyKey == Guid.Empty)
        {
            ModelState.AddModelError("idempotencyKey", "required");
            return ValidationProblem(ModelState);
        }
        if (await FindByKeyAsync(request.IdempotencyKey.Value) is { } existing) return await ReplayAsync(existing);

        var lines = await ValidateLinesAsync(request.Items);
        var discount = ValidateDiscount(request.Discount, request.DiscountReason, out var discountReason);
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var wholesale = request.IsWholesale ?? false;
        var totals = SaleCalculator.Price(lines!, wholesale, discount);
        if (totals.Discount >= totals.Subtotal) ModelState.AddModelError("discount", "discount_too_high");
        var payments = ValidatePayments(request.Payments, totals.Total);
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        await using var transaction = await db.Database.BeginTransactionAsync();

        // Locks the open register so a close-out cannot slip in between the check and the insert.
        var session = await db.CashSessions
            .FromSql($"SELECT * FROM cash_sessions WHERE status = 'open' FOR UPDATE")
            .SingleOrDefaultAsync();
        if (session is null) return Conflict(new { error = "no_open_cash_session" });
        if (session.BusinessDate != clock.Today) return Conflict(new { error = "cash_session_outdated" });

        var sale = new Sale
        {
            CashSessionId = session.Id,
            SoldAt = clock.UtcNow,
            BusinessDate = session.BusinessDate,
            IsWholesale = wholesale,
            Subtotal = totals.Subtotal,
            Discount = totals.Discount,
            DiscountReason = discountReason,
            Total = totals.Total,
            IdempotencyKey = request.IdempotencyKey.Value,
            CreatedById = AuthClaims.GetUserId(User)!.Value,
            Items = totals.Lines.Select(l => new SaleItem
            {
                LineNumber = l.LineNumber,
                ProductId = l.Product.Id,
                ProductName = l.Product.Name,
                PriceType = l.PriceType,
                UnitPrice = l.UnitPrice,
                Quantity = l.Quantity,
                Amount = l.Amount,
            }).ToList(),
            Payments = payments!,
        };

        try
        {
            db.Sales.Add(sale);
            await db.SaveChangesAsync();
            // Takes the pieces of bread that tracks stock, in the same transaction (E5).
            await stock.OnSaleAsync(sale);
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation("ix_sales_idempotency_key"))
        {
            // A concurrent request with the same key won the race; answer with its sale.
            await transaction.RollbackAsync();
            db.ChangeTracker.Clear();
            return await ReplayAsync((await FindByKeyAsync(request.IdempotencyKey.Value))!);
        }

        db.ChangeTracker.Clear();
        return Created($"/api/sales/{sale.Id}", SaleResponse.From((await LoadAsync(sale.Id))!));
    }

    // GET /api/sales?date=&productId=&method=&status=&wholesale=
    // The admin filters by business date (default today). The cashier always gets the open register.
    [HttpGet]
    public async Task<IEnumerable<SaleSummaryResponse>> Index(
        DateOnly? date, Guid? productId, string? method, string? status, bool? wholesale)
    {
        var query = db.Sales.AsNoTracking();
        if (IsAdmin)
        {
            var day = date ?? clock.Today;
            query = query.Where(s => s.BusinessDate == day);
        }
        else
        {
            var sessionId = await OpenSessionIdAsync();
            if (sessionId is null) return [];
            query = query.Where(s => s.CashSessionId == sessionId);
        }

        if (productId is not null) query = query.Where(s => s.Items.Any(i => i.ProductId == productId));
        if (method is not null) query = query.Where(s => s.Payments.Any(p => p.Method == method));
        if (status is not null) query = query.Where(s => s.Status == status);
        if (wholesale is not null) query = query.Where(s => s.IsWholesale == wholesale);

        var rows = await query
            .OrderByDescending(s => s.Number)
            .Select(s => new
            {
                s.Id, s.Number, s.SoldAt, s.BusinessDate, s.IsWholesale, s.Total, s.Status,
                Pieces = s.Items.Sum(i => i.Quantity),
                Methods = s.Payments.OrderBy(p => p.Method).Select(p => p.Method).ToList(),
                CreatedByName = s.CreatedBy.Name,
            })
            .ToListAsync();
        return rows.Select(s => new SaleSummaryResponse(s.Id, Sale.FormatFolio(s.Number), s.SoldAt, s.BusinessDate,
            s.IsWholesale, s.Total, s.Status, s.Pieces, s.Methods, s.CreatedByName));
    }

    // GET /api/sales/{id}
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<SaleResponse>> Show(Guid id)
    {
        var sale = await LoadAsync(id);
        if (sale is null || !await CanSeeAsync(sale)) return NotFound();
        return SaleResponse.From(sale);
    }

    // POST /api/sales/{id}/cancel
    // The whole sale, with a reason (P4). The cashier only cancels sales of the open register; the admin
    // also cancels sales of closed ones, whose close-out is not recalculated (section 5.3).
    [HttpPost("{id:guid}/cancel")]
    public async Task<ActionResult<SaleResponse>> Cancel(Guid id, CancelSaleRequest request)
    {
        var reason = request.Reason?.Trim() ?? string.Empty;
        if (reason.Length == 0) ModelState.AddModelError("reason", "required");
        else if (reason.Length > Sale.ReasonMaxLength) ModelState.AddModelError("reason", "too_long");
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        await using var transaction = await db.Database.BeginTransactionAsync();
        var sale = await db.Sales.FromSql($"SELECT * FROM sales WHERE id = {id} FOR UPDATE").SingleOrDefaultAsync();
        if (sale is null) return NotFound();

        // Waits for a close-out in progress, so a cancellation is either counted in it or reported as late.
        var session = await db.CashSessions
            .FromSql($"SELECT * FROM cash_sessions WHERE id = {sale.CashSessionId} FOR UPDATE")
            .SingleAsync();
        if (!IsAdmin && session.Status != CashSessionStatus.Open) return Conflict(new { error = "cash_session_closed" });
        if (sale.Status == SaleStatus.Cancelled) return Conflict(new { error = "already_cancelled" });

        sale.Status = SaleStatus.Cancelled;
        sale.CancelledAt = clock.UtcNow;
        sale.CancelledById = AuthClaims.GetUserId(User)!.Value;
        sale.CancelReason = reason;
        await db.SaveChangesAsync();
        // Returns the pieces the sale took (E5).
        await stock.OnSaleCancelledAsync(sale.Id, sale.CancelledById.Value);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        db.ChangeTracker.Clear();
        return SaleResponse.From((await LoadAsync(id))!);
    }

    // A replayed key answers with the saved sale, under the same visibility rule as GET /api/sales/{id}.
    private async Task<ActionResult<SaleResponse>> ReplayAsync(Sale sale) =>
        await CanSeeAsync(sale) ? Ok(SaleResponse.From(sale)) : Conflict(new { error = "idempotency_key_used" });

    private bool IsAdmin => User.IsInRole(UserRole.Admin);

    private async Task<bool> CanSeeAsync(Sale sale) => IsAdmin || sale.CashSessionId == await OpenSessionIdAsync();

    private Task<Guid?> OpenSessionIdAsync() =>
        db.CashSessions.Where(s => s.Status == CashSessionStatus.Open).Select(s => (Guid?)s.Id).SingleOrDefaultAsync();

    private Task<Sale?> FindByKeyAsync(Guid key) => Full().SingleOrDefaultAsync(s => s.IdempotencyKey == key);

    private Task<Sale?> LoadAsync(Guid id) => Full().SingleOrDefaultAsync(s => s.Id == id);

    private IQueryable<Sale> Full() => db.Sales.AsNoTracking()
        .Include(s => s.Items).Include(s => s.Payments).Include(s => s.CreatedBy).Include(s => s.CancelledBy)
        .AsSplitQuery();

    // Repeated products are merged into one line, in the order they first appear.
    private async Task<List<SaleCalculator.Line>?> ValidateLinesAsync(List<SaleLineRequest>? items)
    {
        if (items is null || items.Count == 0)
        {
            ModelState.AddModelError("items", "required");
            return null;
        }
        if (items.Count > MaxLines)
        {
            ModelState.AddModelError("items", "too_many");
            return null;
        }

        for (var i = 0; i < items.Count; i++)
        {
            if (items[i].ProductId is null) ModelState.AddModelError($"items[{i}].productId", "required");
            if (items[i].Quantity is not { } q) ModelState.AddModelError($"items[{i}].quantity", "required");
            else if (q <= 0) ModelState.AddModelError($"items[{i}].quantity", "must_be_positive");
            else if (q > MaxQuantity) ModelState.AddModelError($"items[{i}].quantity", "too_large");
        }
        if (!ModelState.IsValid) return null;

        var ids = items.Select(i => i.ProductId!.Value).Distinct().ToList();
        var products = await db.Products.AsNoTracking().Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
        for (var i = 0; i < items.Count; i++)
        {
            if (!products.TryGetValue(items[i].ProductId!.Value, out var product))
            {
                ModelState.AddModelError($"items[{i}].productId", "not_found");
            }
            else if (!product.IsActive)
            {
                ModelState.AddModelError($"items[{i}].productId", "product_inactive");
            }
        }
        if (!ModelState.IsValid) return null;

        var merged = items.GroupBy(i => i.ProductId!.Value)
            .Select(g => new SaleCalculator.Line(products[g.Key], g.Sum(i => i.Quantity!.Value)))
            .ToList();
        foreach (var line in merged.Where(l => l.Quantity > MaxQuantity))
        {
            ModelState.AddModelError("items", "too_large");
        }
        return merged;
    }

    // A discount needs a reason (P5). A zero or missing discount ignores the reason.
    private decimal ValidateDiscount(decimal? discount, string? reason, out string? cleanReason)
    {
        cleanReason = null;
        if (discount is null || discount == 0) return 0m;

        var rounded = Math.Round(discount.Value, 2, MidpointRounding.AwayFromZero);
        if (rounded <= 0) ModelState.AddModelError("discount", "must_be_positive");

        cleanReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (cleanReason is null) ModelState.AddModelError("discountReason", "required");
        else if (cleanReason.Length > Sale.ReasonMaxLength) ModelState.AddModelError("discountReason", "too_long");
        return rounded;
    }

    // At most one cash and one transfer payment; together they must equal the total exactly.
    private List<SalePayment>? ValidatePayments(List<SalePaymentRequest>? requests, decimal total)
    {
        if (requests is null || requests.Count == 0)
        {
            ModelState.AddModelError("payments", "required");
            return null;
        }

        var payments = new List<SalePayment>();
        for (var i = 0; i < requests.Count; i++)
        {
            var request = requests[i];
            var field = $"payments[{i}]";
            if (!SalePaymentMethod.IsValid(request.Method))
            {
                ModelState.AddModelError($"{field}.method", "invalid_payment_method");
                continue;
            }
            if (payments.Any(p => p.Method == request.Method))
            {
                ModelState.AddModelError($"{field}.method", "duplicate_payment_method");
                continue;
            }

            var amount = CashAmounts.Validate($"{field}.amount", request.Amount, ModelState);
            if (amount is null || amount <= 0) continue;

            if (request.Method == SalePaymentMethod.Cash)
            {
                decimal? received = request.Received is null
                    ? null
                    : Math.Round(request.Received.Value, 2, MidpointRounding.AwayFromZero);
                if (received < amount)
                {
                    ModelState.AddModelError($"{field}.received", "received_too_low");
                    continue;
                }
                if (received > CashSessionsController.MaxAmount)
                {
                    ModelState.AddModelError($"{field}.received", "too_large");
                    continue;
                }
                payments.Add(new SalePayment
                {
                    Method = SalePaymentMethod.Cash,
                    Amount = amount.Value,
                    Received = received,
                    Change = SaleCalculator.Change(amount.Value, received),
                });
            }
            else
            {
                var reference = string.IsNullOrWhiteSpace(request.Reference) ? null : request.Reference.Trim();
                if (reference?.Length > SalePayment.ReferenceMaxLength)
                {
                    ModelState.AddModelError($"{field}.reference", "too_long");
                    continue;
                }
                payments.Add(new SalePayment { Method = SalePaymentMethod.Transfer, Amount = amount.Value, Reference = reference });
            }
        }

        if (ModelState.IsValid && payments.Sum(p => p.Amount) != total)
        {
            ModelState.AddModelError("payments", "payments_mismatch");
        }
        return ModelState.IsValid ? payments : null;
    }
}
