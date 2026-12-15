using System.Net;
using System.Net.Http.Json;
using LeavenOps.Api.Modules.Expenses;
using static LeavenOps.Api.Tests.TestClients;

namespace LeavenOps.Api.Tests;

[Collection(ApiCollection.Name)]
public class RecurringExpensesTests(ApiFactory factory)
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(
        TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("America/Monterrey")).DateTime);

    private static readonly string PreviousMonth = Today.AddMonths(-1).ToString("yyyy-MM");

    private async Task<(HttpClient Admin, Guid CategoryId)> SetupAsync()
    {
        var admin = await factory.LoggedInAdminAsync();
        var response = await admin.PostAsJsonAsync("/api/expense-categories",
            new ExpenseCategoryRequest(Unique("Renta"), ExpenseCategoryType.Operating, null));
        return (admin, (await response.Content.ReadFromJsonAsync<ExpenseCategoryResponse>())!.Id);
    }

    private static async Task<RecurringExpenseResponse> TemplateAsync(HttpClient admin, Guid categoryId, int day = 1)
    {
        var response = await admin.PostAsJsonAsync("/api/recurring-expenses",
            new RecurringExpenseRequest(categoryId, Unique("Renta del local"), 4000m, day, null));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RecurringExpenseResponse>())!;
    }

    private static async Task<List<DueRecurringExpenseResponse>> DueAsync(HttpClient admin, string month) =>
        (await admin.GetFromJsonAsync<List<DueRecurringExpenseResponse>>($"/api/recurring-expenses/due?month={month}"))!;

    [Fact]
    public async Task A_template_is_proposed_once_per_month_until_confirmed()
    {
        var (admin, categoryId) = await SetupAsync();
        var template = await TemplateAsync(admin, categoryId, day: 5);

        var due = (await DueAsync(admin, PreviousMonth)).Single(d => d.Template.Id == template.Id);
        var request = new RecordExpenseRequest(Guid.NewGuid(), due.SuggestedDate, categoryId, template.Description, 4100m,
            template.PersonId, null, null, null, null, template.Id);
        var confirmed = await admin.PostAsJsonAsync("/api/expenses", request);
        var twice = await admin.PostAsJsonAsync("/api/expenses", request with { IdempotencyKey = Guid.NewGuid() });
        var after = await DueAsync(admin, PreviousMonth);

        Assert.Equal((PreviousMonth, 5), (due.Period, due.SuggestedDate.Day));
        Assert.Equal(HttpStatusCode.Created, confirmed.StatusCode);
        Assert.Equal(PreviousMonth, (await confirmed.Content.ReadFromJsonAsync<ExpenseResponse>())!.Period);
        Assert.Equal("already_recorded_this_month", (await twice.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
        Assert.DoesNotContain(after, d => d.Template.Id == template.Id);
    }

    [Fact]
    public async Task A_weekly_template_is_proposed_once_per_week_from_its_weekday()
    {
        var (admin, categoryId) = await SetupAsync();
        var isoToday = Today.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)Today.DayOfWeek;
        var monday = Today.AddDays(1 - isoToday);
        var week = $"{System.Globalization.ISOWeek.GetYear(Today.ToDateTime(TimeOnly.MinValue))}-W{System.Globalization.ISOWeek.GetWeekOfYear(Today.ToDateTime(TimeOnly.MinValue)):D2}";
        var created = await admin.PostAsJsonAsync("/api/recurring-expenses",
            new RecurringExpenseRequest(categoryId, Unique("Gas semanal"), 350m, null, null, RecurringFrequency.Weekly, 1));
        var template = (await created.Content.ReadFromJsonAsync<RecurringExpenseResponse>())!;

        var due = (await DueAsync(admin, Today.ToString("yyyy-MM"))).Single(d => d.Template.Id == template.Id);
        var request = new RecordExpenseRequest(Guid.NewGuid(), due.SuggestedDate, categoryId, template.Description, 350m,
            null, null, null, null, null, template.Id);
        var confirmed = await admin.PostAsJsonAsync("/api/expenses", request);
        var twice = await admin.PostAsJsonAsync("/api/expenses", request with { IdempotencyKey = Guid.NewGuid() });
        var after = await DueAsync(admin, Today.ToString("yyyy-MM"));

        Assert.Equal((RecurringFrequency.Weekly, (int?)1, (int?)null), (template.Frequency, template.DayOfWeek, template.DayOfMonth));
        Assert.Equal((week, monday), (due.Period, due.SuggestedDate));
        Assert.Equal(week, (await confirmed.Content.ReadFromJsonAsync<ExpenseResponse>())!.Period);
        Assert.Equal("already_recorded_this_month", (await twice.Content.ReadFromJsonAsync<ErrorBody>())!.Error);
        Assert.DoesNotContain(after, d => d.Template.Id == template.Id);
    }

    [Fact]
    public async Task A_weekly_template_waits_for_its_weekday_and_can_skip_the_week()
    {
        var (admin, categoryId) = await SetupAsync();
        var isoToday = Today.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)Today.DayOfWeek;
        var later = await admin.PostAsJsonAsync("/api/recurring-expenses",
            new RecurringExpenseRequest(categoryId, Unique("Ayudante"), 300m, null, null, RecurringFrequency.Weekly, 7));
        var today = await admin.PostAsJsonAsync("/api/recurring-expenses",
            new RecurringExpenseRequest(categoryId, Unique("Limpieza"), 120m, null, null, RecurringFrequency.Weekly, isoToday));
        var laterId = (await later.Content.ReadFromJsonAsync<RecurringExpenseResponse>())!.Id;
        var todayTemplate = (await today.Content.ReadFromJsonAsync<RecurringExpenseResponse>())!;
        var invalid = await admin.PostAsJsonAsync("/api/recurring-expenses",
            new RecurringExpenseRequest(categoryId, "Algo", 10m, null, null, RecurringFrequency.Weekly, 8));

        var due = await DueAsync(admin, Today.ToString("yyyy-MM"));
        var skip = await admin.PostAsync($"/api/recurring-expenses/{todayTemplate.Id}/skip", null);
        var afterSkip = await DueAsync(admin, Today.ToString("yyyy-MM"));

        if (isoToday < 7) Assert.DoesNotContain(due, d => d.Template.Id == laterId);
        Assert.Contains(due, d => d.Template.Id == todayTemplate.Id && d.SuggestedDate == Today);
        Assert.Equal(HttpStatusCode.NoContent, skip.StatusCode);
        Assert.DoesNotContain(afterSkip, d => d.Template.Id == todayTemplate.Id);
        Assert.Equal(["invalid_weekday"], (await invalid.Content.ReadFromJsonAsync<ValidationBody>())!.Errors["dayOfWeek"]);
    }

    [Fact]
    public async Task Skipping_a_month_removes_the_proposal()
    {
        var (admin, categoryId) = await SetupAsync();
        var template = await TemplateAsync(admin, categoryId);

        var skip = await admin.PostAsync($"/api/recurring-expenses/{template.Id}/skip?month={PreviousMonth}", null);
        var again = await admin.PostAsync($"/api/recurring-expenses/{template.Id}/skip?month={PreviousMonth}", null);

        Assert.Equal((HttpStatusCode.NoContent, HttpStatusCode.NoContent), (skip.StatusCode, again.StatusCode));
        Assert.DoesNotContain(await DueAsync(admin, PreviousMonth), d => d.Template.Id == template.Id);
    }

    [Fact]
    public async Task Inactive_templates_and_invalid_input_are_not_proposed()
    {
        var (admin, categoryId) = await SetupAsync();
        var template = await TemplateAsync(admin, categoryId);
        await admin.PatchAsJsonAsync($"/api/recurring-expenses/{template.Id}/active", new { isActive = false });

        var invalid = await admin.PostAsJsonAsync("/api/recurring-expenses", new RecurringExpenseRequest(categoryId, " ", 0m, 31, null));
        var errors = (await invalid.Content.ReadFromJsonAsync<ValidationBody>())!.Errors;

        Assert.DoesNotContain(await DueAsync(admin, PreviousMonth), d => d.Template.Id == template.Id);
        Assert.Equal(["required"], errors["description"]);
        Assert.Equal(["must_be_positive"], errors["suggestedAmount"]);
        Assert.Equal(["invalid_day"], errors["dayOfMonth"]);

        var wages = await admin.PostAsJsonAsync("/api/recurring-expenses",
            new RecurringExpenseRequest(ExpenseCategory.WagesId, "Sueldo", 500m, 1, null));
        var wageErrors = (await wages.Content.ReadFromJsonAsync<ValidationBody>())!.Errors;
        Assert.Equal(["required"], wageErrors["personId"]);
    }

    [Fact]
    public async Task The_report_groups_by_category_and_separates_non_operating_and_pending()
    {
        var (admin, categoryId) = await SetupAsync();
        var owner = await admin.PostAsJsonAsync("/api/expense-categories",
            new ExpenseCategoryRequest(Unique("Retiro"), ExpenseCategoryType.NonOperating, null));
        var ownerId = (await owner.Content.ReadFromJsonAsync<ExpenseCategoryResponse>())!.Id;
        var day = Today.AddMonths(-2);
        var range = $"from={day:yyyy-MM-dd}&to={day:yyyy-MM-dd}";
        var before = await admin.GetFromJsonAsync<ExpenseReportResponse>($"/api/reports/expenses?{range}");

        await admin.PostAsJsonAsync("/api/expenses", new RecordExpenseRequest(Guid.NewGuid(), day, categoryId, "Renta", 4000m, null, null, null, null,
            new ExpensePaymentRequest(null, null, day, ExpensePaymentMethod.Transfer, false), null));
        await admin.PostAsJsonAsync("/api/expenses", new RecordExpenseRequest(Guid.NewGuid(), day, categoryId, "Luz", 600m, null, null, null, null, null, null));
        await admin.PostAsJsonAsync("/api/expenses", new RecordExpenseRequest(Guid.NewGuid(), day, ownerId, "Retiro", 1000m, null, null, null, null,
            new ExpensePaymentRequest(null, null, day, ExpensePaymentMethod.Cash, false), null));
        var report = await admin.GetFromJsonAsync<ExpenseReportResponse>($"/api/reports/expenses?{range}&groupBy=category");
        var byMonth = await admin.GetFromJsonAsync<ExpenseReportResponse>($"/api/reports/expenses?{range}&groupBy=month");
        var cashier = await factory.LoggedInCashierAsync();

        Assert.Equal((4600m, 1000m, 5000m, 600m),
            (report!.OperatingTotal - before!.OperatingTotal, report.NonOperatingTotal - before.NonOperatingTotal,
             report.Paid - before.Paid, report.Pending - before.Pending));
        var row = report.Rows.Single(r => r.Key == categoryId.ToString());
        Assert.Equal((2, 4600m, 4000m, 600m, ExpenseCategoryType.Operating), (row.Count, row.Amount, row.Paid, row.Pending, row.Type));
        Assert.Contains(byMonth!.Rows, r => r.Key == day.ToString("yyyy-MM"));
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.GetAsync("/api/reports/expenses")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.GetAsync("/api/recurring-expenses")).StatusCode);
    }
}
