namespace Frontend.ViewModels;

public sealed record CustomerBusiness(
    int Id, string Name, string Type, string Category, string? Description,
    decimal? Rating, int DeliveryMinutes, bool IsFavorite, string[] ProductCategories,
    int ReviewCount, bool IsOpen, decimal DeliveryFee, string? FoodCategory, bool IsRecommended = false, string[]? MenuCategories = null);

public sealed record CustomerHomeViewModel(
    string Name, string? Address, decimal Wallet, IReadOnlyList<CustomerBusiness> Businesses,
    string? Notice = null, int CartQuantity = 0);

public sealed record CustomerProduct(int Id, string Name, string? Description, string Category,
    decimal Price, decimal FinalPrice, int Quantity, bool IsFavorite, bool IsRecommended);

public sealed record CustomerBusinessViewModel(
    int Id, string Name, string Type, string? Description, string Zone, bool IsOpen, int DeliveryMinutes,
    decimal? Rating, IReadOnlyList<CustomerProduct> Products, string? Address, int CartQuantity,
    TimeSpan Opening, TimeSpan Closing, bool IsFavorite, string? FoodCategory, string? Cuisine, decimal? DeliveryFee)
{
    public CustomerCartViewModel? Cart { get; init; }
}

public sealed record CustomerHeaderViewModel(
    string? Address, int CartQuantity, bool IsHome = false, bool IsCart = false, string? AddressReturnTo = null);
