namespace Frontend.ViewModels;

public static class CustomerNotices
{
    public static bool ShouldDisplay(string? notice) => notice is not (
        null or "Cart quantity updated." or "Product removed from your cart." or "Note saved." or "Note cleared."
        or "Delivery address updated." or "Address saved and selected for delivery.");
}
