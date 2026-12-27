namespace Frontend.ViewModels;

public sealed record CustomerCheckoutCard(int Id, string LastFour, string HolderName);
public sealed record CustomerCheckoutVoucher(int Id, string Code, bool IsPercentage, decimal Amount,
    DateTime ExpiresAt, decimal Savings);
public sealed record CustomerCheckoutResult(int Code, int? OrderId = null);
public sealed record CustomerOrderPart(int Id, string Business, decimal Subtotal, decimal Fee);
public sealed record CustomerOrderReceipt(decimal Total, decimal Discount, IReadOnlyList<CustomerOrderPart> Parts);

public sealed record CustomerCheckoutViewModel(
    int? CartId, string? Address, IReadOnlyList<CustomerCartItem> Items,
    decimal DeliveryFeePerBusiness, decimal WalletBalance,
    IReadOnlyList<CustomerCheckoutCard> Cards, IReadOnlyList<CustomerCheckoutVoucher> Vouchers,
    int? VoucherId, decimal VoucherDiscount, string ReviewToken,
    string? PaymentMethod = null, int? CardId = null, string? Notice = null, int? OrderId = null,
    CustomerOrderReceipt? Receipt = null, string? DeliveryZone = null, string? VoucherError = null)
{
    public int CartQuantity => Items.Sum(item => item.Quantity);
    public decimal Subtotal => Items.Sum(item => item.LineTotal);
    public decimal DeliveryFees => Items.Select(item => item.BusinessId).Distinct().Count() * DeliveryFeePerBusiness;
    public decimal Total => Subtotal + DeliveryFees - VoucherDiscount;
    public bool CanCheckout => CartId.HasValue && Address is not null && Items.Count > 0 && Items.All(item => item.IsAvailable);
    public bool CanUseVoucher(CustomerCheckoutVoucher voucher) => CanCheckout && voucher.Savings > 0;
}
