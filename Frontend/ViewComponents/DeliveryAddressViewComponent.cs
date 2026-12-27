using System.Security.Claims;
using Frontend.Data;
using Frontend.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace Frontend.ViewComponents;

public sealed class DeliveryAddressViewComponent(
    CustomerAddressDatabase database, ILogger<DeliveryAddressViewComponent> logger) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(string? currentAddress, string returnTo)
    {
        if (!int.TryParse(HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier), out var customerId))
        {
            return View(new CustomerDeliveryAddressViewModel(currentAddress, [], returnTo, IsUnavailable: true));
        }

        try
        {
            var (addresses, walletBalance, cartZoneId) = await database.LoadDeliveryHeaderAsync(customerId, HttpContext.RequestAborted);
            return View(new CustomerDeliveryAddressViewModel(currentAddress, addresses, returnTo,
                WalletBalance: walletBalance, CartZoneId: returnTo == "cart" ? cartZoneId : null));
        }
        catch (SqlException exception)
        {
            logger.LogWarning("Saved address load failed. SQL error {ErrorNumber}.", exception.Number);
            return View(new CustomerDeliveryAddressViewModel(currentAddress, [], returnTo, IsUnavailable: true));
        }
    }
}
