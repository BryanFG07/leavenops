using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Shared.Persistence;
using LeavenOps.Api.Shared.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Catalog;

[ApiController]
[Route("api/suppliers")]
[Authorize(Policy = AuthPolicies.AdminOnly)]
public class SuppliersController(AppDbContext db) : ControllerBase
{
    // GET /api/suppliers?active=
    [HttpGet]
    public async Task<IEnumerable<SupplierResponse>> Index(bool? active)
    {
        var query = db.Suppliers.AsNoTracking();
        if (active is not null) query = query.Where(s => s.IsActive == active);
        var suppliers = await query.OrderBy(s => s.NameKey).ToListAsync();
        return suppliers.Select(SupplierResponse.From);
    }

    // POST /api/suppliers
    [HttpPost]
    public async Task<ActionResult<SupplierResponse>> Store(SupplierRequest request)
    {
        Validate(request);
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var name = NameKey.Clean(request.Name);
        var key = NameKey.From(name);
        if (await db.Suppliers.AnyAsync(s => s.NameKey == key)) return Conflict(new { error = "name_taken" });

        var supplier = new Supplier { Name = name, NameKey = key, Phone = Clean(request.Phone), Notes = Clean(request.Notes) };
        db.Suppliers.Add(supplier);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return Conflict(new { error = "name_taken" });
        }

        return Created($"/api/suppliers/{supplier.Id}", SupplierResponse.From(supplier));
    }

    // PUT /api/suppliers/{id}
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<SupplierResponse>> Update(Guid id, SupplierRequest request)
    {
        var supplier = await db.Suppliers.SingleOrDefaultAsync(s => s.Id == id);
        if (supplier is null) return NotFound();

        Validate(request);
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var name = NameKey.Clean(request.Name);
        var key = NameKey.From(name);
        if (await db.Suppliers.AnyAsync(s => s.NameKey == key && s.Id != id)) return Conflict(new { error = "name_taken" });

        supplier.Name = name;
        supplier.NameKey = key;
        supplier.Phone = Clean(request.Phone);
        supplier.Notes = Clean(request.Notes);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return Conflict(new { error = "name_taken" });
        }

        return SupplierResponse.From(supplier);
    }

    // PATCH /api/suppliers/{id}/active
    [HttpPatch("{id:guid}/active")]
    public async Task<ActionResult<SupplierResponse>> SetActive(Guid id, SetActiveRequest request)
    {
        if (request.IsActive is null)
        {
            ModelState.AddModelError("isActive", "required");
            return ValidationProblem(ModelState);
        }

        var supplier = await db.Suppliers.SingleOrDefaultAsync(s => s.Id == id);
        if (supplier is null) return NotFound();

        supplier.IsActive = request.IsActive.Value;
        await db.SaveChangesAsync();
        return SupplierResponse.From(supplier);
    }

    private void Validate(SupplierRequest request)
    {
        var name = NameKey.Clean(request.Name);
        if (name.Length == 0) ModelState.AddModelError("name", "required");
        else if (name.Length > Supplier.NameMaxLength) ModelState.AddModelError("name", "too_long");

        if (request.Phone?.Trim().Length > Supplier.PhoneMaxLength) ModelState.AddModelError("phone", "too_long");
        if (request.Notes?.Trim().Length > Supplier.NotesMaxLength) ModelState.AddModelError("notes", "too_long");
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
