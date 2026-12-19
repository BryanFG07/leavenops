namespace LeavenOps.Api.Modules.Sales;

// Pure sale math (section 5.1 of docs/e3-sales-cash-register.md). Prices always come from the product,
// never from the client.
public static class SaleCalculator
{
    public record Line(Product Product, int Quantity);

    public record PricedLine(int LineNumber, Product Product, int Quantity, decimal UnitPrice, string PriceType, decimal Amount);

    public record Totals(IReadOnlyList<PricedLine> Lines, decimal Subtotal, decimal Discount, decimal Total);

    // Wholesale sales charge each product's wholesale price, or its regular price when it has none.
    public static Totals Price(IReadOnlyList<Line> lines, bool wholesale, decimal discount)
    {
        var priced = lines.Select((line, index) =>
        {
            var (unitPrice, priceType) = line.Product.PriceFor(wholesale);
            return new PricedLine(index + 1, line.Product, line.Quantity, unitPrice, priceType, unitPrice * line.Quantity);
        }).ToList();

        var subtotal = priced.Sum(l => l.Amount);
        return new Totals(priced, subtotal, discount, subtotal - discount);
    }

    // Change returned on the cash part. Null when the received amount was not captured.
    public static decimal? Change(decimal cashAmount, decimal? received) => received - cashAmount;
}
