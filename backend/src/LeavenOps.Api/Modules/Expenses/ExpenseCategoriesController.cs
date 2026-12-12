using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Modules.Catalog;
using LeavenOps.Api.Shared.Persistence;
using LeavenOps.Api.Shared.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Expenses;

// Expenses are admin-only (P1).
[ApiController]
[Route("api/expense-categories")]
[Authorize(Policy = AuthPolicies.AdminOnly)]
public class ExpenseCategoriesController(AppDbContext db) : ControllerBase
{
    // GET /api/expense-categories
    [HttpGet]
    public async Task<IEnumerable<ExpenseCategoryResponse>> Index()
    {
        var categories = await db.ExpenseCategories.AsNoTracking().OrderBy(c => c.SortOrder).ThenBy(c => c.NameKey).ToListAsync();
        return categories.Select(ExpenseCategoryResponse.From);
    }

    // POST /api/expense-categories
    [HttpPost]
    public async Task<ActionResult<ExpenseCategoryResponse>> Store(ExpenseCategoryRequest request)
    {
        var name = Validate(request);
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var key = NameKey.From(name);
        if (await db.ExpenseCategories.AnyAsync(c => c.NameKey == key)) return Conflict(new { error = "name_taken" });

        var category = new ExpenseCategory
        {
            Name = name,
            NameKey = key,
            Type = request.Type!,
            SortOrder = request.SortOrder ?? (await db.ExpenseCategories.MaxAsync(c => (int?)c.SortOrder) ?? 0) + 1,
        };
        db.ExpenseCategories.Add(category);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return Conflict(new { error = "name_taken" });
        }

        return Created($"/api/expense-categories/{category.Id}", ExpenseCategoryResponse.From(category));
    }

    // PUT /api/expense-categories/{id}
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ExpenseCategoryResponse>> Update(Guid id, ExpenseCategoryRequest request)
    {
        var category = await db.ExpenseCategories.SingleOrDefaultAsync(c => c.Id == id);
        if (category is null) return NotFound();

        var name = Validate(request);
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var key = NameKey.From(name);
        if (await db.ExpenseCategories.AnyAsync(c => c.NameKey == key && c.Id != id)) return Conflict(new { error = "name_taken" });

        category.Name = name;
        category.NameKey = key;
        category.Type = request.Type!;
        if (request.SortOrder is not null) category.SortOrder = request.SortOrder.Value;
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return Conflict(new { error = "name_taken" });
        }

        return ExpenseCategoryResponse.From(category);
    }

    // PATCH /api/expense-categories/{id}/active
    [HttpPatch("{id:guid}/active")]
    public async Task<ActionResult<ExpenseCategoryResponse>> SetActive(Guid id, SetActiveRequest request)
    {
        var category = await db.ExpenseCategories.SingleOrDefaultAsync(c => c.Id == id);
        if (category is null) return NotFound();
        if (request.IsActive is null)
        {
            ModelState.AddModelError("isActive", "required");
            return ValidationProblem(ModelState);
        }

        category.IsActive = request.IsActive.Value;
        await db.SaveChangesAsync();
        return ExpenseCategoryResponse.From(category);
    }

    private string Validate(ExpenseCategoryRequest request)
    {
        var name = NameKey.Clean(request.Name);
        if (name.Length == 0) ModelState.AddModelError("name", "required");
        else if (name.Length > ExpenseCategory.NameMaxLength) ModelState.AddModelError("name", "too_long");
        if (!ExpenseCategoryType.IsValid(request.Type)) ModelState.AddModelError("type", "invalid_type");
        if (request.SortOrder is < 0) ModelState.AddModelError("sortOrder", "must_not_be_negative");
        return name;
    }
}
