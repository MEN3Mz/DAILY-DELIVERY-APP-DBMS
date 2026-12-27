namespace Frontend.ViewModels;

public sealed record CustomerCartItem(
    int ProductId, string ProductName, int BusinessId, string BusinessName,
    int Quantity, decimal UnitPrice, decimal LineTotal, bool IsAvailable, bool IsPharmacy = false, string? Notes = null);

public sealed record CustomerCartQuantityViewModel(
    int ProductId, string ProductName, int Quantity, bool IsAvailable,
    bool ReturnToCheckout = false, int? VoucherId = null);

public sealed record CustomerCartNoteViewModel(
    CustomerCartItem Item, bool ReturnToCheckout = false, int? VoucherId = null, int? ReturnToBusinessId = null);

public sealed record CustomerCartViewModel(
    string? Address, IReadOnlyList<CustomerCartItem> Items, string? Notice = null)
{
    public int CartQuantity => Items.Sum(item => item.Quantity);
    public decimal Subtotal => Items.Sum(item => item.LineTotal);
}
