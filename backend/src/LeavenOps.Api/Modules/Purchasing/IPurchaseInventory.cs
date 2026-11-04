namespace LeavenOps.Api.Modules.Purchasing;

// Implemented by the Inventory module. Called inside the purchase transaction, after the
// purchase is saved, so stock and purchases never disagree.
public interface IPurchaseInventory
{
    // Takes the inventory lock. Called first in every purchase transaction, before any row lock,
    // so purchases and stock counts always acquire locks in the same order (no deadlocks).
    Task LockAsync();

    Task OnConfirmedAsync(Purchase purchase);

    Task OnCancelledAsync(Purchase purchase, Guid userId, string reason);
}
