using System.Net;
using System.Net.Http.Json;
using LeavenOps.Api.Modules.Expenses;
using LeavenOps.Api.Modules.Sales;
using static LeavenOps.Api.Tests.TestClients;

namespace LeavenOps.Api.Tests;

[Collection(ApiCollection.Name)]
public class ExpensesTests(ApiFactory factory)
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(
        TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("America/Monterrey")).DateTime);

    private static ExpensePaymentRequest Paid(string method = ExpensePaymentMethod.Transfer, decimal? amount = null, bool fromRegister = false) =>
        new(Guid.NewGuid(), amount, null, method, fromRegister);

    private static RecordExpenseRequest Expense(Guid categoryId, decimal amount, ExpensePaymentRequest? payment = null,
        Guid? person = null, DateOnly? on = null, string kind = ExpenseKind.Regular, string description = "Recarga de gas") =>
        new(Guid.NewGuid(), on ?? Today, categoryId, description, amount, person, null, kind, null, payment, null);

    private static async Task<Guid> PersonAsync(HttpClient admin, string name = "Panadero", decimal? dailyRate = null)
    {
        var response = await admin.PostAsJsonAsync("/api/people", new PersonRequest(Unique(name), dailyRate, null));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<PersonResponse>())!.Id;
    }

    private async Task<(HttpClient Admin, Guid CategoryId)> SetupAsync()
    {
        var admin = await factory.LoggedInAdminAsync();
        var response = await admin.PostAsJsonAsync("/api/expense-categories",
            new ExpenseCategoryRequest(Unique("Gas"), ExpenseCategoryType.Operating, null));
        response.EnsureSuccessStatusCode();
        return (admin, (await response.Content.ReadFromJsonAsync<ExpenseCategoryResponse>())!.Id);
    }

    private static async Task<ExpenseResponse> RecordAsync(HttpClient admin, RecordExpenseRequest request)
    {
        var response = await admin.PostAsJsonAsync("/api/expenses", request);
        if (response.StatusCode != HttpStatusCode.Created) throw new InvalidOperationException(await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ExpenseResponse>())!;
    }

    [Fact]
    public async Task The_approved_categories_are_seeded()
    {
        var admin = await factory.LoggedInAdminAsync();

        var categories = await admin.GetFromJsonAsync<List<ExpenseCategoryResponse>>("/api/expense-categories");

        Assert.Contains(categories!, c => c is { Name: "Renta", Type: ExpenseCategoryType.Operating });
        Assert.Contains(categories!, c => c is { Name: "Retiro del dueño", Type: ExpenseCategoryType.NonOperating });
    }

    [Fact]
    public async Task A_paid_expense_records_its_payment()
    {
        var (admin, categoryId) = await SetupAsync();

        var expense = await RecordAsync(admin, Expense(categoryId, 350.5m, Paid()));

        Assert.StartsWith("G-", expense.Folio);
        Assert.Equal((ExpensePaymentStatus.Paid, 350.5m, 0m), (expense.PaymentStatus, expense.PaidAmount, expense.Balance));
        var payment = Assert.Single(expense.Payments);
        Assert.Equal((Today, ExpensePaymentMethod.Transfer, false), (payment.PaidOn, payment.Method, payment.FromCashRegister));
    }

    [Fact]
    public async Task A_pending_expense_is_paid_in_parts()
    {
        var (admin, categoryId) = await SetupAsync();
        var expense = await RecordAsync(admin, Expense(categoryId, 500m, person: await PersonAsync(admin)));

        var advance = await admin.PostAsJsonAsync($"/api/expenses/{expense.Id}/payments", Paid(ExpensePaymentMethod.Cash, 200m));
        var partial = await advance.Content.ReadFromJsonAsync<ExpenseResponse>();
        var tooMuch = await admin.PostAsJsonAsync($"/api/expenses/{expense.Id}/payments", Paid(ExpensePaymentMethod.Cash, 400m));
        var rest = await admin.PostAsJsonAsync($"/api/expenses/{expense.Id}/payments", Paid(ExpensePaymentMethod.Cash));
        var paid = await rest.Content.ReadFromJsonAsync<ExpenseResponse>();
        var again = await admin.PostAsJsonAsync($"/api/expenses/{expense.Id}/payments", Paid(ExpensePaymentMethod.Cash));

        Assert.Equal(ExpensePaymentStatus.Pending, expense.PaymentStatus);
        Assert.Equal((ExpensePaymentStatus.Partial, 300m), (partial!.PaymentStatus, partial.Balance));
        Assert.Equal(["exceeds_balance"], (await tooMuch.Content.ReadFromJsonAsync<ValidationBody>())!.Errors["amount"]);
        Assert.Equal((ExpensePaymentStatus.Paid, 2), (paid!.PaymentStatus, paid.Payments.Count));
        Assert.Equal("already_paid", (await again.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
    }

    [Fact]
    public async Task Paying_from_the_register_records_the_withdrawal()
    {
        var (admin, categoryId) = await SetupAsync();
        var session = await factory.FreshCashSessionAsync(admin, 1000m);

        var expense = await RecordAsync(admin, Expense(categoryId, 120m, Paid(ExpensePaymentMethod.Cash, fromRegister: true)));
        var transferFromRegister = await admin.PostAsJsonAsync("/api/expenses",
            Expense(categoryId, 10m, Paid(ExpensePaymentMethod.Transfer, fromRegister: true)));
        var movements = await admin.GetFromJsonAsync<List<CashMovementResponse>>($"/api/cash-sessions/{session.Id}/movements");

        Assert.True(expense.Payments[0].FromCashRegister);
        var movement = Assert.Single(movements!);
        Assert.Equal((CashMovementType.Withdrawal, 120m), (movement.Type, movement.Amount));
        Assert.StartsWith($"Gasto {expense.Folio}", movement.Reason);
        Assert.Equal(["cash_only"], (await transferFromRegister.Content.ReadFromJsonAsync<ValidationBody>())!.Errors["payment.fromCashRegister"]);
    }

    [Fact]
    public async Task Paying_from_the_register_needs_an_open_register()
    {
        var (admin, categoryId) = await SetupAsync();
        await factory.CloseOpenCashSessionsAsync();

        var response = await admin.PostAsJsonAsync("/api/expenses", Expense(categoryId, 50m, Paid(ExpensePaymentMethod.Cash, fromRegister: true)));

        Assert.Equal("no_open_cash_session", (await response.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
    }

    [Fact]
    public async Task Cancelling_returns_register_cash_only_while_the_register_is_open()
    {
        var (admin, categoryId) = await SetupAsync();
        var session = await factory.FreshCashSessionAsync(admin, 500m);
        var open = await RecordAsync(admin, Expense(categoryId, 80m, Paid(ExpensePaymentMethod.Cash, fromRegister: true)));
        var closedLater = await RecordAsync(admin, Expense(categoryId, 30m, Paid(ExpensePaymentMethod.Cash, fromRegister: true)));

        var cancelled = await admin.PostAsJsonAsync($"/api/expenses/{open.Id}/cancel", new CancelExpenseRequest("Se capturó dos veces"));
        var current = await admin.CurrentCashSessionAsync();
        await factory.CloseOpenCashSessionsAsync();
        await admin.PostAsJsonAsync($"/api/expenses/{closedLater.Id}/cancel", new CancelExpenseRequest("Error"));
        var movements = await admin.GetFromJsonAsync<List<CashMovementResponse>>($"/api/cash-sessions/{session.Id}/movements");
        var twice = await admin.PostAsJsonAsync($"/api/expenses/{open.Id}/cancel", new CancelExpenseRequest("Otra vez"));

        Assert.Equal(ExpenseStatus.Cancelled, (await cancelled.Content.ReadFromJsonAsync<ExpenseResponse>())!.Status);
        Assert.Equal((110m, 80m), (current!.Withdrawals, current.Deposits));
        Assert.Equal(3, movements!.Count);
        Assert.Equal("already_cancelled", (await twice.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
    }

    [Fact]
    public async Task The_balance_per_payee_and_paying_the_week_oldest_first()
    {
        var (admin, _) = await SetupAsync();
        var categoryId = ExpenseCategory.WagesId;
        await factory.FreshCashSessionAsync(admin, 2000m);
        var baker = await PersonAsync(admin);
        var monday = Today.AddDays(-(((int)Today.DayOfWeek + 6) % 7));
        var first = await RecordAsync(admin, Expense(categoryId, 500m, person: baker, on: monday, description: "Sueldo"));
        await admin.PostAsJsonAsync($"/api/expenses/{first.Id}/payments", Paid(ExpensePaymentMethod.Cash, 200m));
        var second = await RecordAsync(admin, Expense(categoryId, 500m, person: baker, on: Today, description: "Sueldo"));

        var balances = await admin.GetFromJsonAsync<List<PayeeBalanceResponse>>("/api/expenses/balances");
        var payWeek = await admin.PostAsJsonAsync("/api/expenses/pay-balance",
            new PayBalanceRequest(Guid.NewGuid(), baker, 600m, null, ExpensePaymentMethod.Cash, true));
        var result = await payWeek.Content.ReadFromJsonAsync<PayBalanceResponse>();
        var after = await admin.GetFromJsonAsync<ExpenseResponse>($"/api/expenses/{second.Id}");
        var current = await admin.CurrentCashSessionAsync();

        Assert.Equal((800m, 2), balances!.Where(b => b.PersonId == baker)
            .Select(b => (b.Owed, b.PendingCount)).Single());
        Assert.Equal((600m, 200m), (result!.Paid, result.Owed));
        Assert.Equal((ExpensePaymentStatus.Partial, 200m), (after!.PaymentStatus, after.Balance));
        Assert.Equal(600m, current!.Withdrawals);
    }

    [Fact]
    public async Task Each_pending_week_suggests_its_own_rest_day()
    {
        var (admin, _) = await SetupAsync();
        var wages = ExpenseCategory.WagesId;
        var baker = await PersonAsync(admin);
        var thisWeek = ExpensesController.WeekStartOf(Today);
        var restDone = thisWeek.AddDays(-28);
        var paidUp = thisWeek.AddDays(-21);
        var older = thisWeek.AddDays(-14);
        var newer = thisWeek.AddDays(-7);
        // A week that already has its rest day, and a week paid in full: neither is offered.
        await RecordAsync(admin, Expense(wages, 500m, person: baker, on: restDone, description: "Sueldo"));
        await RecordAsync(admin, Expense(wages, 83.33m, person: baker, on: restDone.AddDays(6), kind: ExpenseKind.RestDay, description: "Descanso"));
        await RecordAsync(admin, Expense(wages, 500m, Paid(), person: baker, on: paidUp, description: "Sueldo"));
        // Two unpaid weeks: 6 days and 5 days. A partial payment does not change their rest days.
        for (var day = 0; day < 6; day++) await RecordAsync(admin, Expense(wages, 500m, person: baker, on: older.AddDays(day), description: "Sueldo"));
        for (var day = 0; day < 5; day++) await RecordAsync(admin, Expense(wages, 500m, person: baker, on: newer.AddDays(day), description: "Sueldo"));
        await RecordAsync(admin, Expense(wages, 500m, person: baker, on: Today, description: "Sueldo"));
        await admin.PostAsJsonAsync("/api/expenses/pay-balance",
            new PayBalanceRequest(Guid.NewGuid(), baker, 700m, null, ExpensePaymentMethod.Cash, false));

        var result = await admin.GetFromJsonAsync<PayeeWeeksResponse>($"/api/expenses/weeks?personId={baker}");

        // Owed: 500 + 83.33 (week with rest day) + 12 days × 500, minus the 700 paid oldest first.
        Assert.Equal(500m + 83.33m + 6000m - 700m, result!.Owed);
        Assert.Equal(
            [
                (older, 6, (decimal?)500m, false),
                (newer, 5, (decimal?)416.67m, false),
                (thisWeek, 1, (decimal?)83.33m, Today < thisWeek.AddDays(6)),
            ],
            result.Weeks.Select(w => (w.WeekStart, w.DaysWorked, w.SuggestedRestDay, w.InProgress)));
    }

    [Fact]
    public async Task A_week_takes_one_rest_day()
    {
        var (admin, _) = await SetupAsync();
        var baker = await PersonAsync(admin);
        var monday = ExpensesController.WeekStartOf(Today).AddDays(-7);
        await RecordAsync(admin, Expense(ExpenseCategory.WagesId, 500m, person: baker, on: monday, description: "Sueldo"));
        await RecordAsync(admin, Expense(ExpenseCategory.WagesId, 83.33m, person: baker, on: monday.AddDays(6), kind: ExpenseKind.RestDay, description: "Descanso"));

        var second = await admin.PostAsJsonAsync("/api/expenses",
            Expense(ExpenseCategory.WagesId, 83.33m, person: baker, on: monday.AddDays(5), kind: ExpenseKind.RestDay, description: "Descanso"));

        Assert.Equal(["rest_day_exists"], (await second.Content.ReadFromJsonAsync<ValidationBody>())!.Errors["kind"]);
    }

    [Fact]
    public async Task Only_unpaid_wages_have_a_payee_balance_and_a_week()
    {
        var (admin, otherCategory) = await SetupAsync();
        var supplier = await PersonAsync(admin, "Gasera");
        var baker = await PersonAsync(admin);
        await RecordAsync(admin, Expense(otherCategory, 900m, person: supplier));
        await RecordAsync(admin, Expense(otherCategory, 100m, person: baker));
        await RecordAsync(admin, Expense(ExpenseCategory.WagesId, 500m, person: baker, description: "Sueldo"));

        var balances = await admin.GetFromJsonAsync<List<PayeeBalanceResponse>>("/api/expenses/balances");
        var supplierWeek = await admin.GetFromJsonAsync<PayeeWeeksResponse>($"/api/expenses/weeks?personId={supplier}");
        var paySupplier = await admin.PostAsJsonAsync("/api/expenses/pay-balance",
            new PayBalanceRequest(Guid.NewGuid(), supplier, null, null, ExpensePaymentMethod.Cash, false));
        var payBaker = await admin.PostAsJsonAsync("/api/expenses/pay-balance",
            new PayBalanceRequest(Guid.NewGuid(), baker, null, null, ExpensePaymentMethod.Cash, false));
        var bakerOther = (await admin.GetFromJsonAsync<List<ExpenseSummaryResponse>>(
            $"/api/expenses?personId={baker}&paymentStatus=pending"))!;
        var categories = await admin.GetFromJsonAsync<List<ExpenseCategoryResponse>>("/api/expense-categories");

        Assert.DoesNotContain(balances!, b => b.PersonId == supplier);
        Assert.Equal((500m, 1), balances!.Where(b => b.PersonId == baker).Select(b => (b.Owed, b.PendingCount)).Single());
        Assert.Equal((0, 0m), (supplierWeek!.Weeks.Count, supplierWeek.Owed));
        Assert.Equal("nothing_owed", (await paySupplier.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
        Assert.Equal(500m, (await payBaker.Content.ReadFromJsonAsync<PayBalanceResponse>())!.Paid);
        // The baker's non-wage expense stays pending, to be paid on its own.
        Assert.Equal([100m], bakerOther.Select(e => e.Balance));
        Assert.True(categories!.Single(c => c.Id == ExpenseCategory.WagesId).IsWages);
    }

    [Fact]
    public async Task A_cashier_withdrawal_becomes_an_expense_once_without_another_movement()
    {
        var (admin, categoryId) = await SetupAsync();
        var cashier = await factory.LoggedInCashierAsync();
        var session = await factory.FreshCashSessionAsync(cashier, 500m);
        var created = await cashier.PostAsJsonAsync($"/api/cash-sessions/{session.Id}/movements",
            new CashMovementRequest(CashMovementType.Withdrawal, 75m, "Pago de gas"));
        var movement = (await created.Content.ReadFromJsonAsync<CashMovementResponse>())!;

        var converted = await admin.PostAsJsonAsync($"/api/cash-movements/{movement.Id}/expense",
            new ConvertCashMovementRequest(categoryId, null, null, null));
        var expense = await converted.Content.ReadFromJsonAsync<ExpenseResponse>();
        var linked = await admin.GetFromJsonAsync<List<CashMovementResponse>>($"/api/cash-sessions/{session.Id}/movements");
        var cashierView = await cashier.GetFromJsonAsync<List<CashMovementResponse>>($"/api/cash-sessions/{session.Id}/movements");
        var twice = await admin.PostAsJsonAsync($"/api/cash-movements/{movement.Id}/expense",
            new ConvertCashMovementRequest(categoryId, null, null, null));
        var byCashier = await cashier.PostAsJsonAsync($"/api/cash-movements/{movement.Id}/expense",
            new ConvertCashMovementRequest(categoryId, null, null, null));
        await admin.PostAsJsonAsync($"/api/expenses/{expense!.Id}/cancel", new CancelExpenseRequest("Era otra cosa"));
        var current = await admin.CurrentCashSessionAsync();

        Assert.Equal(HttpStatusCode.Created, converted.StatusCode);
        Assert.Equal((75m, "Pago de gas", ExpensePaymentStatus.Paid, true), (expense.Amount, expense.Description, expense.PaymentStatus, expense.FromCashMovement));
        Assert.Equal("already_expense", (await twice.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
        Assert.Equal(expense.Id, linked!.Single().ExpenseId);
        Assert.Null(cashierView!.Single().ExpenseId);
        Assert.Equal(HttpStatusCode.Forbidden, byCashier.StatusCode);
        // The money did leave the register: cancelling the expense does not put it back.
        Assert.Equal((75m, 0m), (current!.Withdrawals, current.Deposits));
    }

    [Fact]
    public async Task The_same_payment_sent_twice_at_once_is_paid_once()
    {
        var (admin, _) = await SetupAsync();
        var categoryId = ExpenseCategory.WagesId;
        await factory.FreshCashSessionAsync(admin, 1000m);
        var expense = await RecordAsync(admin, Expense(categoryId, 1000m, person: await PersonAsync(admin)));
        var advance = Paid(ExpensePaymentMethod.Cash, 300m, fromRegister: true);
        var week = new PayBalanceRequest(Guid.NewGuid(), expense.PersonId, 200m, null, ExpensePaymentMethod.Cash, true);

        await Task.WhenAll(
            admin.PostAsJsonAsync($"/api/expenses/{expense.Id}/payments", advance),
            admin.PostAsJsonAsync($"/api/expenses/{expense.Id}/payments", advance));
        await Task.WhenAll(
            admin.PostAsJsonAsync("/api/expenses/pay-balance", week),
            admin.PostAsJsonAsync("/api/expenses/pay-balance", week));
        var after = await admin.GetFromJsonAsync<ExpenseResponse>($"/api/expenses/{expense.Id}");
        var current = await admin.CurrentCashSessionAsync();

        Assert.Equal((2, 500m), (after!.Payments.Count, after.PaidAmount));
        Assert.Equal(500m, current!.Withdrawals);
    }

    [Fact]
    public async Task A_withdrawal_returned_by_a_cancelled_expense_cannot_be_converted()
    {
        var (admin, categoryId) = await SetupAsync();
        var session = await factory.FreshCashSessionAsync(admin, 500m);
        var expense = await RecordAsync(admin, Expense(categoryId, 60m, Paid(ExpensePaymentMethod.Cash, fromRegister: true)));
        await admin.PostAsJsonAsync($"/api/expenses/{expense.Id}/cancel", new CancelExpenseRequest("Error"));
        var movements = await admin.GetFromJsonAsync<List<CashMovementResponse>>($"/api/cash-sessions/{session.Id}/movements");
        var withdrawal = movements!.Single(m => m.Type == CashMovementType.Withdrawal);

        var converted = await admin.PostAsJsonAsync($"/api/cash-movements/{withdrawal.Id}/expense",
            new ConvertCashMovementRequest(categoryId, null, null, null));

        Assert.Equal("already_expense", (await converted.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
    }

    [Fact]
    public async Task Wages_need_an_active_person_and_use_the_persons_daily_rate()
    {
        var (admin, _) = await SetupAsync();
        var baker = await PersonAsync(admin, dailyRate: 480m);
        var retired = await PersonAsync(admin, "Ayudante");
        await admin.PatchAsJsonAsync($"/api/people/{retired}/active", new { isActive = false });
        var monday = Today.AddDays(-(((int)Today.DayOfWeek + 6) % 7)).AddDays(-14);

        var withoutPerson = await admin.PostAsJsonAsync("/api/expenses", Expense(ExpenseCategory.WagesId, 500m, description: "Sueldo"));
        var withInactive = await admin.PostAsJsonAsync("/api/expenses", Expense(ExpenseCategory.WagesId, 500m, person: retired, description: "Sueldo"));
        for (var day = 0; day < 3; day++)
        {
            await RecordAsync(admin, Expense(ExpenseCategory.WagesId, 500m, person: baker, on: monday.AddDays(day), description: "Sueldo"));
        }
        var week = (await admin.GetFromJsonAsync<PayeeWeeksResponse>($"/api/expenses/weeks?personId={baker}"))!.Weeks.Single();

        Assert.Equal(["required"], (await withoutPerson.Content.ReadFromJsonAsync<ValidationBody>())!.Errors["personId"]);
        Assert.Equal(["inactive"], (await withInactive.Content.ReadFromJsonAsync<ValidationBody>())!.Errors["personId"]);
        // The person's usual daily pay (480) wins over the amounts recorded: 480 × 3 ÷ 6.
        Assert.Equal(((decimal?)480m, (decimal?)240m), (week.DailyRate, week.SuggestedRestDay));
    }

    [Fact]
    public async Task Changing_the_person_moves_what_is_owed()
    {
        var (admin, _) = await SetupAsync();
        var first = await PersonAsync(admin, "Panadero");
        var second = await PersonAsync(admin, "Ayudante");
        var retired = await PersonAsync(admin, "Antiguo");
        await admin.PatchAsJsonAsync($"/api/people/{retired}/active", new { isActive = false });
        var wage = await RecordAsync(admin, Expense(ExpenseCategory.WagesId, 500m, person: first, description: "Sueldo"));

        var changed = await admin.PatchAsJsonAsync($"/api/expenses/{wage.Id}", new UpdateExpenseRequest(null, second, null));
        var toInactive = await admin.PatchAsJsonAsync($"/api/expenses/{wage.Id}", new UpdateExpenseRequest(null, retired, null));
        var updated = await changed.Content.ReadFromJsonAsync<ExpenseResponse>();
        var balances = await admin.GetFromJsonAsync<List<PayeeBalanceResponse>>("/api/expenses/balances");

        Assert.Equal(second, updated!.PersonId);
        Assert.StartsWith("Ayudante", updated.Payee);
        Assert.Equal(["inactive"], (await toInactive.Content.ReadFromJsonAsync<ValidationBody>())!.Errors["personId"]);
        Assert.DoesNotContain(balances!, b => b.PersonId == first);
        Assert.Equal(500m, balances!.Single(b => b.PersonId == second).Owed);
    }

    [Fact]
    public async Task A_person_can_be_removed_except_from_wages()
    {
        var (admin, categoryId) = await SetupAsync();
        var gasStation = await PersonAsync(admin, "Gasera");
        var baker = await PersonAsync(admin, "Panadero");
        var gas = await RecordAsync(admin, Expense(categoryId, 300m, person: gasStation, description: "Gas"));
        var wage = await RecordAsync(admin, Expense(ExpenseCategory.WagesId, 500m, person: baker, description: "Sueldo"));

        var cleared = await admin.PatchAsJsonAsync($"/api/expenses/{gas.Id}", new UpdateExpenseRequest(null, null, null, ClearPerson: true));
        var wageCleared = await admin.PatchAsJsonAsync($"/api/expenses/{wage.Id}", new UpdateExpenseRequest(null, null, null, ClearPerson: true));
        var updated = await cleared.Content.ReadFromJsonAsync<ExpenseResponse>();
        var stillWage = await admin.GetFromJsonAsync<ExpenseResponse>($"/api/expenses/{wage.Id}");

        Assert.Equal(((Guid?)null, (string?)null), (updated!.PersonId, updated.Payee));
        Assert.Equal(["required"], (await wageCleared.Content.ReadFromJsonAsync<ValidationBody>())!.Errors["personId"]);
        Assert.Equal(baker, stillWage!.PersonId);
    }

    [Fact]
    public async Task The_people_catalog_keeps_names_unique_and_validates()
    {
        var admin = await factory.LoggedInAdminAsync();
        var name = Unique("Panadero  Juan");

        var created = await admin.PostAsJsonAsync("/api/people", new PersonRequest($" {name} ", 500m, "Turno de noche"));
        var duplicate = await admin.PostAsJsonAsync("/api/people", new PersonRequest(name.ToUpperInvariant(), null, null));
        var invalid = await admin.PostAsJsonAsync("/api/people", new PersonRequest(" ", 0m, new string('x', 501)));
        var cashier = await factory.LoggedInCashierAsync();
        var person = await created.Content.ReadFromJsonAsync<PersonResponse>();

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal((Shared.Text.NameKey.Clean(name), (decimal?)500m, true), (person!.Name, person.DailyRate, person.IsActive));
        Assert.Equal("name_taken", (await duplicate.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
        var errors = (await invalid.Content.ReadFromJsonAsync<ValidationBody>())!.Errors;
        Assert.Equal(["required"], errors["name"]);
        Assert.Equal(["must_be_positive"], errors["dailyRate"]);
        Assert.Equal(["too_long"], errors["notes"]);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.GetAsync("/api/people")).StatusCode);
    }

    [Fact]
    public async Task Invalid_expenses_are_rejected()
    {
        var (admin, categoryId) = await SetupAsync();

        var response = await admin.PostAsJsonAsync("/api/expenses",
            new RecordExpenseRequest(Guid.NewGuid(), Today.AddDays(1), null, " ", 0m, null, null, "other", null,
                new ExpensePaymentRequest(null, null, Today.AddDays(-400), "check", false), null));
        var errors = (await response.Content.ReadFromJsonAsync<ValidationBody>())!.Errors;
        var restDayWithoutPayee = await admin.PostAsJsonAsync("/api/expenses", Expense(categoryId, 100m, kind: ExpenseKind.RestDay));

        Assert.Equal(["future_date"], errors["incurredOn"]);
        Assert.Equal(["required"], errors["categoryId"]);
        Assert.Equal(["required"], errors["description"]);
        Assert.Equal(["must_be_positive"], errors["amount"]);
        Assert.Equal(["invalid_type"], errors["kind"]);
        Assert.Equal(["invalid_payment_method"], errors["payment.method"]);
        Assert.Equal(["required"], (await restDayWithoutPayee.Content.ReadFromJsonAsync<ValidationBody>())!.Errors["personId"]);
    }

    [Fact]
    public async Task Sending_the_same_expense_twice_saves_it_once()
    {
        var (admin, categoryId) = await SetupAsync();
        var request = Expense(categoryId, 99m, Paid());

        var first = await admin.PostAsJsonAsync("/api/expenses", request);
        var second = await admin.PostAsJsonAsync("/api/expenses", request);

        Assert.Equal((HttpStatusCode.Created, HttpStatusCode.OK), (first.StatusCode, second.StatusCode));
        Assert.Equal((await first.Content.ReadFromJsonAsync<ExpenseResponse>())!.Id, (await second.Content.ReadFromJsonAsync<ExpenseResponse>())!.Id);
    }

    [Fact]
    public async Task Expenses_are_admin_only()
    {
        var cashier = await factory.LoggedInCashierAsync();

        var list = await cashier.GetAsync("/api/expenses");
        var categories = await cashier.GetAsync("/api/expense-categories");
        var balances = await cashier.GetAsync("/api/expenses/balances");

        Assert.Equal((HttpStatusCode.Forbidden, HttpStatusCode.Forbidden, HttpStatusCode.Forbidden),
            (list.StatusCode, categories.StatusCode, balances.StatusCode));
    }
}
