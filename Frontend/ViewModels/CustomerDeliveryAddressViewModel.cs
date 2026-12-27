namespace Frontend.ViewModels;

public sealed record CustomerDeliveryAddressViewModel(
    string? CurrentAddress, IReadOnlyList<CustomerSavedAddress> Addresses, string ReturnTo, bool IsUnavailable = false,
    decimal? WalletBalance = null, int? CartZoneId = null);
