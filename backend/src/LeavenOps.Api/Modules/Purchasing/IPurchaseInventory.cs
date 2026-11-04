namespace LeavenOps.Api.Modules.Purchasing;

// Implemented by the Inventory module. Called inside the purchase transaction, after the
// purchase is saved, so stock and purchases never disagree.
public interface IPurchaseInventory
{
    Task OnConfirmedAsync(Purchase purchase);

    Task OnCancelledAsync(Purchase purchase, Guid userId, string reason);
}
