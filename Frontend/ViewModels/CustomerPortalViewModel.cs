namespace Frontend.ViewModels;

public sealed record CustomerPortalViewModel(string Section, string Name, string? Address, int CartQuantity,
    IReadOnlyList<CustomerPortalOrder> Orders,
    IReadOnlyList<CustomerSavedAddress> Addresses, string? Notice = null)
{
    public IReadOnlyList<CustomerPortalProduct> Products { get; init; } = [];
    public IReadOnlyList<CustomerBusiness> FavoriteBusinesses { get; init; } = [];
    public string FavoriteTab { get; init; } = "businesses";
    public IReadOnlyList<CustomerOrderLine> OrderLines { get; init; } = [];
    public CustomerPersonalInformation? PersonalInformation { get; init; }
    public CustomerCheckoutViewModel? VoucherCart { get; init; }
}
public sealed record CustomerPersonalInformation(string FullName, string Username, string Email, IReadOnlyList<string> Phones,
    decimal WalletBalance);
public sealed record CustomerOrderLine(int SuborderId, string Name, int Quantity, decimal? UnitPrice, string? Notes);
public sealed record CustomerOrderTrackingViewModel(CustomerPortalOrder Order, string? ActiveAddress, int CartQuantity,
    IReadOnlyList<CustomerOrderLine> Lines, string? Notice, IReadOnlyList<CustomerSavedAddress> Addresses);
public sealed record CustomerPortalProduct(string Name, string Business, int BusinessId, bool IsAvailable, bool IsRecommended,
    int ProductId, decimal Price, bool IsPharmacy, bool IsFavorite);
public sealed record CustomerPortalOrder(int Id, DateTime PlacedAt, string Status, decimal Total,
    List<CustomerPortalDelivery> Deliveries, decimal RefundAmount, string? PaymentMethod,
    string? ShippingAddress, string? ShippingZone, decimal Discount, int ShippingZoneId)
{
    public bool IsPast => Status is "Delivered" or "Cancelled";
    public int DeliveredCount => Deliveries.Count(delivery => delivery.Status == "Delivered");
    public string DisplayStatus => Status switch
    {
        "Delivered" when Deliveries.Count > 0 && DeliveredCount < Deliveries.Count => "Completed with cancellations",
        "Delivered" or "Cancelled" => Status,
        _ when Deliveries.Count == 1 => Deliveries[0].DisplayStatus,
        "Placed" when Deliveries.Any(delivery => delivery.Status == "Assigned") => "Rider assigned",
        _ => Status
    };
    public bool CanCancel => !IsPast && Deliveries.Count > 0 &&
        Deliveries.All(delivery => delivery.Status is not ("Picked Up" or "Delivered"));
}
public sealed record CustomerPortalDelivery(int Id, string Business, string Status, string? Rider,
    DateTime? AssignedAt, DateTime? PickedUpAt, DateTime? DeliveredAt, int ExpectedMinutes,
    decimal? ZoneMinutes, bool HasFeedback, int? RiderRating, decimal Subtotal, decimal DeliveryFee)
{
    public string DisplayStatus => Status switch
    {
        "Assigned" => "Rider assigned",
        "Picked Up" => "On the way",
        _ => Status
    };
    public DateTime? EstimatedArrival => Status switch
    {
        "Assigned" when AssignedAt is DateTime assigned && ExpectedMinutes > 0 =>
            assigned.AddMinutes(ExpectedMinutes),
        "Picked Up" when PickedUpAt is DateTime pickedUp && ZoneMinutes is > 0 =>
            pickedUp.AddMinutes((double)ZoneMinutes.Value),
        "Picked Up" when PickedUpAt is DateTime pickedUp && ExpectedMinutes > 0 =>
            pickedUp.AddMinutes(ExpectedMinutes),
        _ => null
    };
}
