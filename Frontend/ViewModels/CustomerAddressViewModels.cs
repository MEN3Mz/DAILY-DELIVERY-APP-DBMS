using System.ComponentModel.DataAnnotations;
using Frontend.Data;

namespace Frontend.ViewModels;

public sealed record CustomerSavedAddress(int Id, string Description, string ZoneName, bool IsActive, int ZoneId);

public sealed class CustomerAddressInput
{
    [Display(Name = "Delivery address")]
    [Required(ErrorMessage = "Enter your delivery address.")]
    [StringLength(150, ErrorMessage = "Keep your delivery address to 150 characters or fewer.")]
    public string? Description { get; set; }

    [Display(Name = "Delivery zone")]
    [Required(ErrorMessage = "Choose your delivery zone.")]
    [Range(1, int.MaxValue, ErrorMessage = "Choose an available delivery zone.")]
    public int? ZoneId { get; set; }
}

public sealed record CustomerNewAddressViewModel(
    CustomerAddressInput Input, IReadOnlyList<AccountZone> Zones,
    string ReturnTo, string? Address, int CartQuantity, IReadOnlyList<CustomerSavedAddress> Saved,
    IReadOnlyList<CustomerCheckoutCard> Cards, string? Notice = null, CustomerPersonalInformation? Profile = null);
