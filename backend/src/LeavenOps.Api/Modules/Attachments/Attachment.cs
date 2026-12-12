using LeavenOps.Api.Modules.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeavenOps.Api.Modules.Attachments;

// A receipt (photo or PDF) of an expense or a purchase. The file lives on disk under a random
// name; the database keeps who it belongs to and how to serve it.
public class Attachment
{
    public const long MaxBytes = 5 * 1024 * 1024;
    public const int OriginalNameMaxLength = 200;

    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string OwnerType { get; init; }
    public Guid OwnerId { get; init; }
    public required string StorageKey { get; init; }
    public required string OriginalName { get; init; }
    public required string ContentType { get; init; }
    public long SizeBytes { get; init; }
    public Guid UploadedById { get; init; }
    public User UploadedBy { get; init; } = null!;
    public DateTime CreatedAt { get; init; }
}

public static class AttachmentOwner
{
    public const string Expense = "expense";
    public const string Purchase = "purchase";
}

public class AttachmentConfiguration : IEntityTypeConfiguration<Attachment>
{
    public void Configure(EntityTypeBuilder<Attachment> builder)
    {
        builder.ToTable("attachments", t =>
        {
            t.HasCheckConstraint("ck_attachments_owner_type", "owner_type IN ('expense', 'purchase')");
            t.HasCheckConstraint("ck_attachments_size", $"size_bytes > 0 AND size_bytes <= {Attachment.MaxBytes}");
        });
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.OwnerType).HasMaxLength(20);
        builder.Property(a => a.StorageKey).HasMaxLength(64);
        builder.HasIndex(a => a.StorageKey).IsUnique();
        builder.Property(a => a.OriginalName).HasMaxLength(Attachment.OriginalNameMaxLength);
        builder.Property(a => a.ContentType).HasMaxLength(40);
        builder.HasIndex(a => new { a.OwnerType, a.OwnerId });
        builder.HasOne(a => a.UploadedBy).WithMany().HasForeignKey(a => a.UploadedById).OnDelete(DeleteBehavior.Restrict);
    }
}
