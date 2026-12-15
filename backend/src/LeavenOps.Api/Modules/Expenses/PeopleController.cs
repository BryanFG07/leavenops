using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Shared.Persistence;
using LeavenOps.Api.Shared.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Expenses;

public record PersonRequest(string? Name, decimal? DailyRate, string? Notes);

public record PersonResponse(Guid Id, string Name, decimal? DailyRate, string? Notes, bool IsActive)
{
    public static PersonResponse From(Person p) => new(p.Id, p.Name, p.DailyRate, p.Notes, p.IsActive);
}

// People the business pays ("Gastos → Personas"). Admin-only, like expenses.
[ApiController]
[Route("api/people")]
[Authorize(Policy = AuthPolicies.AdminOnly)]
public class PeopleController(AppDbContext db) : ControllerBase
{
    // GET /api/people?active=
    [HttpGet]
    public async Task<IEnumerable<PersonResponse>> Index(bool? active)
    {
        var query = db.People.AsNoTracking();
        if (active is not null) query = query.Where(p => p.IsActive == active);
        var people = await query.OrderBy(p => p.NameKey).ToListAsync();
        return people.Select(PersonResponse.From);
    }

    // POST /api/people
    [HttpPost]
    public async Task<ActionResult<PersonResponse>> Store(PersonRequest request)
    {
        var person = new Person { Name = string.Empty, NameKey = string.Empty };
        if (!Apply(person, request)) return ValidationProblem(ModelState);
        if (await db.People.AnyAsync(p => p.NameKey == person.NameKey)) return Conflict(new { error = "name_taken" });

        db.People.Add(person);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return Conflict(new { error = "name_taken" });
        }
        return Created($"/api/people/{person.Id}", PersonResponse.From(person));
    }

    // PUT /api/people/{id}
    // Renaming does not rewrite past expenses: they keep the name they were paid under.
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<PersonResponse>> Update(Guid id, PersonRequest request)
    {
        var person = await db.People.SingleOrDefaultAsync(p => p.Id == id);
        if (person is null) return NotFound();
        if (!Apply(person, request)) return ValidationProblem(ModelState);
        if (await db.People.AnyAsync(p => p.NameKey == person.NameKey && p.Id != id)) return Conflict(new { error = "name_taken" });

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return Conflict(new { error = "name_taken" });
        }
        return PersonResponse.From(person);
    }

    // PATCH /api/people/{id}/active
    [HttpPatch("{id:guid}/active")]
    public async Task<ActionResult<PersonResponse>> SetActive(Guid id, Catalog.SetActiveRequest request)
    {
        var person = await db.People.SingleOrDefaultAsync(p => p.Id == id);
        if (person is null) return NotFound();
        if (request.IsActive is null)
        {
            ModelState.AddModelError("isActive", "required");
            return ValidationProblem(ModelState);
        }
        person.IsActive = request.IsActive.Value;
        await db.SaveChangesAsync();
        return PersonResponse.From(person);
    }

    private bool Apply(Person person, PersonRequest request)
    {
        var name = NameKey.Clean(request.Name);
        if (name.Length == 0) ModelState.AddModelError("name", "required");
        else if (name.Length > Person.NameMaxLength) ModelState.AddModelError("name", "too_long");

        decimal? rate = null;
        if (request.DailyRate is not null)
        {
            rate = Math.Round(request.DailyRate.Value, 2, MidpointRounding.AwayFromZero);
            if (rate <= 0) ModelState.AddModelError("dailyRate", "must_be_positive");
            else if (rate > ExpensePayments.MaxAmount) ModelState.AddModelError("dailyRate", "too_large");
        }

        var notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        if (notes?.Length > Person.NotesMaxLength) ModelState.AddModelError("notes", "too_long");
        if (!ModelState.IsValid) return false;

        person.Name = name;
        person.NameKey = NameKey.From(name);
        person.DailyRate = rate;
        person.Notes = notes;
        return true;
    }
}
