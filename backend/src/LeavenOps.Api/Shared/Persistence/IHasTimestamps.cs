namespace LeavenOps.Api.Shared.Persistence;

// Entities whose created_at / updated_at are stamped by AppDbContext on save.
public interface IHasTimestamps
{
    DateTime CreatedAt { get; set; }
    DateTime UpdatedAt { get; set; }
}
