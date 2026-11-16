using LeavenOps.Api.Modules.Auth;
using LeavenOps.Api.Shared.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeavenOps.Api.Modules.Sales;

// A confirmed sale is never edited: it is cancelled with a reason and stays visible.
public class Sale
{
    public const int ReasonMaxLength = 300;

    public Guid Id { get; init; } = Guid.CreateVersion7();
    public int Number { get; init; }
    public Guid CashSessionId { get; init; }
    public DateTime SoldAt { get; init; }
    public DateOnly BusinessDate { get; init; }
    public bool IsWholesale { get; init; }
    public decimal Subtotal { get; init; }
    public decimal Discount { get; init; }
    public string? DiscountReason { get; init; }
    public decimal Total { get; init; }
    public string Status { get; set; } = SaleStatus.Confirmed;
    public DateTime? CancelledAt { get; set; }
    public Guid? CancelledById { get; set; }
    public User? CancelledBy { get; set; }
    public string? CancelReason { get; set; }
    public Guid IdempotencyKey { get; init; }
    public Guid CreatedById { get; init; }
    public User CreatedBy { get; init; } = null!;
    public List<SaleItem> Items { get; init; } = [];
    public List<SalePayment> Payments { get; init; } = [];

    public string Folio => FormatFolio(Number);

    public static string FormatFolio(int number) => $"V-{number:D6}";
}

public class SaleItem
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid SaleId { get; init; }
    public int LineNumber { get; init; }
    public Guid ProductId { get; init; }

    // Copies of what was charged, so later price or name changes never rewrite the sale.
    public required string ProductName { get; init; }
    public required string PriceType { get; init; }
    public decimal UnitPrice { get; init; }

    public int Quantity { get; init; }
    public decimal Amount { get; init; }
}

public class SalePayment
{
    public const int ReferenceMaxLength = 60;

    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid SaleId { get; init; }
    public required string Method { get; init; }
    public decimal Amount { get; init; }

    // Cash only, optional: what the customer handed over and the change returned.
    public decimal? Received { get; init; }
    public decimal? Change { get; init; }

    // Transfer only, optional.
    public string? Reference { get; init; }
}

public static class SaleStatus
{
    public const string Confirmed = "confirmed";
    public const string Cancelled = "cancelled";
}

public static class SalePaymentMethod
{
    public const string Cash = "cash";
    public const string Transfer = "transfer";

    public static bool IsValid(string? method) => method is Cash or Transfer;
}

public class SaleConfiguration : IEntityTypeConfiguration<Sale>
{
    public void Configure(EntityTypeBuilder<Sale> builder)
    {
        builder.ToTable("sales", t =>
        {
            t.HasCheckConstraint("ck_sales_status", "status IN ('confirmed', 'cancelled')");
            t.HasCheckConstraint("ck_sales_amounts", "subtotal > 0 AND discount >= 0 AND discount < subtotal AND total = subtotal - discount");
            t.HasCheckConstraint("ck_sales_discount_reason", "discount = 0 OR discount_reason IS NOT NULL");
            t.HasCheckConstraint("ck_sales_cancellation",
                "(status = 'cancelled') = (cancelled_at IS NOT NULL AND cancelled_by_id IS NOT NULL AND cancel_reason IS NOT NULL)");
        });
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Number).UseIdentityByDefaultColumn();
        builder.HasIndex(s => s.Number).IsUnique();
        builder.HasIndex(s => s.IdempotencyKey).IsUnique();
        builder.HasIndex(s => s.BusinessDate);
        builder.HasIndex(s => s.CashSessionId);
        builder.Property(s => s.Status).HasMaxLength(20);
        builder.Property(s => s.Subtotal).HasPrecision(12, 2);
        builder.Property(s => s.Discount).HasPrecision(12, 2);
        builder.Property(s => s.Total).HasPrecision(12, 2);
        builder.Property(s => s.DiscountReason).HasMaxLength(Sale.ReasonMaxLength);
        builder.Property(s => s.CancelReason).HasMaxLength(Sale.ReasonMaxLength);
        builder.Ignore(s => s.Folio);
        builder.HasOne<CashSession>().WithMany().HasForeignKey(s => s.CashSessionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.CreatedBy).WithMany().HasForeignKey(s => s.CreatedById).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.CancelledBy).WithMany().HasForeignKey(s => s.CancelledById).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(s => s.Items).WithOne().HasForeignKey(i => i.SaleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(s => s.Payments).WithOne().HasForeignKey(p => p.SaleId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class SaleItemConfiguration : IEntityTypeConfiguration<SaleItem>
{
    public void Configure(EntityTypeBuilder<SaleItem> builder)
    {
        builder.ToTable("sale_items", t =>
        {
            t.HasCheckConstraint("ck_sale_items_quantity", "quantity > 0");
            t.HasCheckConstraint("ck_sale_items_price", "unit_price > 0 AND amount = unit_price * quantity");
            t.HasCheckConstraint("ck_sale_items_price_type", "price_type IN ('retail', 'wholesale')");
        });
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.HasIndex(i => new { i.SaleId, i.LineNumber }).IsUnique();
        builder.HasIndex(i => i.ProductId);
        builder.Property(i => i.ProductName).HasMaxLength(Product.NameMaxLength);
        builder.Property(i => i.PriceType).HasMaxLength(20);
        builder.Property(i => i.UnitPrice).HasPrecision(12, 2);
        builder.Property(i => i.Amount).HasPrecision(12, 2);
        builder.HasOne<Product>().WithMany().HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class SalePaymentConfiguration : IEntityTypeConfiguration<SalePayment>
{
    public void Configure(EntityTypeBuilder<SalePayment> builder)
    {
        builder.ToTable("sale_payments", t =>
        {
            t.HasCheckConstraint("ck_sale_payments_method", "method IN ('cash', 'transfer')");
            t.HasCheckConstraint("ck_sale_payments_amount", "amount > 0");
            t.HasCheckConstraint("ck_sale_payments_cash",
                "(method = 'cash' AND reference IS NULL AND (received IS NULL OR (received >= amount AND change = received - amount))) "
                + "OR (method = 'transfer' AND received IS NULL AND change IS NULL)");
        });
        builder.Property(p => p.Id).ValueGeneratedNever();
        builder.HasIndex(p => new { p.SaleId, p.Method }).IsUnique();
        builder.Property(p => p.Method).HasMaxLength(20);
        builder.Property(p => p.Amount).HasPrecision(12, 2);
        builder.Property(p => p.Received).HasPrecision(12, 2);
        builder.Property(p => p.Change).HasPrecision(12, 2);
        builder.Property(p => p.Reference).HasMaxLength(SalePayment.ReferenceMaxLength);
    }
}
