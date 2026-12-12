using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Shared.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LeavenOps.Api.Modules.Attachments;

public record AttachmentResponse(Guid Id, string OriginalName, string ContentType, long SizeBytes, string UploadedByName, DateTime CreatedAt)
{
    public static AttachmentResponse From(Attachment a) =>
        new(a.Id, a.OriginalName, a.ContentType, a.SizeBytes, a.UploadedBy.Name, a.CreatedAt);
}

// Receipts of expenses and purchases. Admin-only, like both modules; files are never served
// from a public folder.
[ApiController]
[Authorize(Policy = AuthPolicies.AdminOnly)]
public class AttachmentsController(AppDbContext db, AttachmentStorage storage, TimeProvider time) : ControllerBase
{
    // GET /api/expenses/{id}/attachments · GET /api/purchases/{id}/attachments
    [HttpGet("/api/{owner:regex(^(expenses|purchases)$)}/{id:guid}/attachments")]
    public async Task<ActionResult<IEnumerable<AttachmentResponse>>> Index(string owner, Guid id)
    {
        var type = OwnerType(owner);
        if (!await OwnerExistsAsync(type, id)) return NotFound();
        var rows = await db.Attachments.AsNoTracking().Include(a => a.UploadedBy)
            .Where(a => a.OwnerType == type && a.OwnerId == id).OrderBy(a => a.CreatedAt).ToListAsync();
        return rows.Select(AttachmentResponse.From).ToList();
    }

    // POST /api/expenses/{id}/attachments · POST /api/purchases/{id}/attachments (multipart "file")
    [HttpPost("/api/{owner:regex(^(expenses|purchases)$)}/{id:guid}/attachments")]
    [RequestSizeLimit(Attachment.MaxBytes + 1024 * 1024)]
    public async Task<ActionResult<AttachmentResponse>> Store(string owner, Guid id, IFormFile? file)
    {
        var type = OwnerType(owner);
        if (!await OwnerExistsAsync(type, id)) return NotFound();
        if (file is null || file.Length == 0)
        {
            ModelState.AddModelError("file", "required");
            return ValidationProblem(ModelState);
        }
        if (file.Length > Attachment.MaxBytes)
        {
            ModelState.AddModelError("file", "file_too_large");
            return ValidationProblem(ModelState);
        }

        await using var stream = file.OpenReadStream();
        var contentType = await AttachmentStorage.DetectContentTypeAsync(stream);
        if (contentType is null)
        {
            ModelState.AddModelError("file", "invalid_file_type");
            return ValidationProblem(ModelState);
        }

        var key = Guid.CreateVersion7().ToString("N");
        stream.Position = 0;
        await storage.SaveAsync(key, stream);

        var name = Path.GetFileName(file.FileName ?? string.Empty).Trim();
        if (name.Length == 0) name = "comprobante";
        if (name.Length > Attachment.OriginalNameMaxLength) name = name[^Attachment.OriginalNameMaxLength..];

        var attachment = new Attachment
        {
            OwnerType = type,
            OwnerId = id,
            StorageKey = key,
            OriginalName = name,
            ContentType = contentType,
            SizeBytes = file.Length,
            UploadedById = AuthClaims.GetUserId(User)!.Value,
            CreatedAt = time.GetUtcNow().UtcDateTime,
        };
        db.Attachments.Add(attachment);
        try
        {
            await db.SaveChangesAsync();
        }
        catch
        {
            storage.Delete(key);
            throw;
        }

        var saved = await db.Attachments.AsNoTracking().Include(a => a.UploadedBy).SingleAsync(a => a.Id == attachment.Id);
        return Created($"/api/attachments/{attachment.Id}", AttachmentResponse.From(saved));
    }

    // GET /api/attachments/{id}
    [HttpGet("/api/attachments/{id:guid}")]
    public async Task<IActionResult> Show(Guid id)
    {
        var attachment = await db.Attachments.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id);
        if (attachment is null) return NotFound();
        var stream = storage.Open(attachment.StorageKey);
        if (stream is null) return NotFound();

        // Shown inline (photo or PDF viewer); the content type was detected from the file itself.
        Response.Headers.CacheControl = "private, max-age=86400";
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.ContentDisposition =
            new System.Net.Http.Headers.ContentDispositionHeaderValue("inline") { FileNameStar = attachment.OriginalName }.ToString();
        return File(stream, attachment.ContentType);
    }

    // DELETE /api/attachments/{id}
    [HttpDelete("/api/attachments/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var attachment = await db.Attachments.SingleOrDefaultAsync(a => a.Id == id);
        if (attachment is null) return NotFound();
        db.Attachments.Remove(attachment);
        await db.SaveChangesAsync();
        storage.Delete(attachment.StorageKey);
        return NoContent();
    }

    private static string OwnerType(string owner) => owner == "expenses" ? AttachmentOwner.Expense : AttachmentOwner.Purchase;

    private Task<bool> OwnerExistsAsync(string type, Guid id) => type == AttachmentOwner.Expense
        ? db.Expenses.AnyAsync(e => e.Id == id)
        : db.Purchases.AnyAsync(p => p.Id == id);
}
