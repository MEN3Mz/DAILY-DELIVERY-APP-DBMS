using System.Security.Claims;
using Frontend.Data;
using Frontend.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace Frontend.Controllers;

[Authorize(Roles = "customer")]
[AutoValidateAntiforgeryToken]
public sealed class CustomerAddressController(
    CustomerAddressDatabase addresses, CustomerDatabase customerDatabase, AccountDatabase accountDatabase,
    CustomerPortalDatabase portalDatabase,
    ILogger<CustomerAddressController> logger) : Controller
{
    [HttpGet("/customer/addresses")]
    public Task<IActionResult> Addresses(CancellationToken cancellationToken) =>
        ShowAddressPageAsync(nameof(Addresses), "addresses", cancellationToken);

    [HttpGet("/customer/payment-methods")]
    public Task<IActionResult> PaymentMethods(CancellationToken cancellationToken) =>
        ShowAddressPageAsync(nameof(PaymentMethods), "payment-methods", cancellationToken);

    private async Task<IActionResult> ShowAddressPageAsync(string viewName, string returnTo, CancellationToken token)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var customerId))
        {
            return Forbid();
        }

        return await ShowNewAddressAsync(customerId, new CustomerAddressInput(), returnTo, token, viewName);
    }

    [HttpPost("/customer/addresses/change")]
    public async Task<IActionResult> ChangeAddress([FromForm] int addressId, [FromForm] string operation,
        [FromForm] string? description, [FromForm] int? zoneId, CancellationToken token)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var customerId))
        {
            return Forbid();
        }
        var delete = operation == "delete";
        description = description?.Trim();
        if (!ModelState.IsValid || addressId < 1 || operation is not ("delete" or "update")
            || (!delete && (string.IsNullOrWhiteSpace(description) || description.Length > 150 || zoneId is null or < 1)))
        {
            return ReturnToCustomerPage("addresses", "Check the address and delivery zone.");
        }
        try
        {
            var result = await addresses.ChangeAddressAsync(customerId, addressId, description, zoneId, delete, token);
            return ReturnToCustomerPage("addresses", result switch
            {
                0 => delete ? "Address deleted." : "Address updated.",
                -4 => "This address is linked to a cart or an active order and cannot be changed this way.",
                _ => "The address could not be changed. Check the details and try again."
            });
        }
        catch (SqlException exception)
        {
            logger.LogWarning("Address change failed. SQL error {ErrorNumber}.", exception.Number);
            return ReturnToCustomerPage("addresses", "Address changes are temporarily unavailable.");
        }
    }

    [HttpPost("/customer/cards")]
    public async Task<IActionResult> SaveCard([FromForm] string? number, [FromForm] string? holder,
        [FromForm] DateOnly? expiration, CancellationToken token,
        [FromForm] bool fromCheckout, [FromForm] int? voucherId)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var customerId))
        {
            return Forbid();
        }
        if (!ModelState.IsValid || number?.Length != 16 || number.Any(digit => digit is < '0' or > '9')
            || string.IsNullOrWhiteSpace(holder) || holder.Length > 100 || expiration is null)
        {
            return ReturnAfterCardSave("Enter a 16-digit card number, cardholder name and expiration date.");
        }
        try
        {
            var result = await addresses.SaveCardAsync(customerId, number, holder.Trim(), expiration.Value, token);
            return ReturnAfterCardSave(result switch
            {
                0 => "Card saved.",
                -2 => "This card is already saved.",
                _ => "The card could not be saved. Check the expiration date and try again."
            });
        }
        catch (SqlException exception)
        {
            logger.LogWarning("Saving a payment card failed. SQL error {ErrorNumber}.", exception.Number);
            return ReturnAfterCardSave("Saving cards is temporarily unavailable.");
        }
        RedirectToActionResult ReturnAfterCardSave(string notice)
        {
            if (!fromCheckout)
            {
                return ReturnToCustomerPage("payment-methods", notice);
            }

            TempData["CheckoutNotice"] = notice;
            TempData["CheckoutPaymentMethod"] = "Card";
            return RedirectToAction(nameof(CustomerController.Checkout), "Customer", new { voucherId });
        }
    }

    [HttpPost("/customer/addresses/select")]
    public async Task<IActionResult> SelectAddress(
        [FromForm] int addressId, [FromForm] string? returnTo, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var customerId))
        {
            return Forbid();
        }
        if (returnTo == "checkout")
        {
            return RedirectToAction(nameof(CustomerController.Checkout), "Customer");
        }
        if (!ModelState.IsValid || addressId < 1)
        {
            return ReturnToCustomerPage(returnTo, "Choose a saved delivery address.");
        }

        try
        {
            var result = await addresses.SelectAddressAsync(customerId, addressId, cancellationToken, returnTo is "cart" or "checkout");
            return ReturnToCustomerPage(returnTo, result switch
            {
                0 => "Delivery address updated.",
                -20 => "Choose an address in your cart’s delivery zone.",
                _ => "That address is no longer available. Choose one of your saved addresses."
            });
        }
        catch (SqlException exception)
        {
            logger.LogWarning("Address selection failed. SQL error {ErrorNumber}.", exception.Number);
            return ReturnToCustomerPage(returnTo, "Your delivery address could not be updated. Try again later.");
        }
    }

    [HttpGet("/customer/addresses/new")]
    public async Task<IActionResult> NewAddress([FromQuery] string? returnTo, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var customerId))
        {
            return Forbid();
        }
        if (returnTo == "checkout")
        {
            return RedirectToAction(nameof(CustomerController.Checkout), "Customer");
        }

        return await ShowNewAddressAsync(customerId, new CustomerAddressInput(), returnTo, cancellationToken);
    }

    [HttpPost("/customer/addresses/new")]
    public async Task<IActionResult> AddAddress(
        [FromForm(Name = "Input")] CustomerAddressInput input, [FromForm] string? returnTo,
        CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var customerId))
        {
            return Forbid();
        }
        if (returnTo == "checkout")
        {
            return RedirectToAction(nameof(CustomerController.Checkout), "Customer");
        }

        var description = input.Description?.Trim();
        if (ModelState.IsValid && !string.IsNullOrEmpty(description) && input.ZoneId is int zoneId)
        {
            try
            {
                var result = await addresses.AddAddressAsync(customerId, description, zoneId, cancellationToken, returnTo == "cart");
                if (result == 0)
                {
                    return ReturnToCustomerPage(returnTo, "Address saved and selected for delivery.");
                }
                if (result == -3)
                {
                    return Forbid();
                }

                ModelState.AddModelError("Input.ZoneId", result == -20
                    ? "Choose an address in your cart’s delivery zone." : "Choose an available delivery zone.");
            }
            catch (SqlException exception)
            {
                logger.LogWarning("Adding a delivery address failed. SQL error {ErrorNumber}.", exception.Number);
                ModelState.AddModelError(string.Empty, "Your address could not be saved. Try again later.");
            }
        }

        return await ShowNewAddressAsync(customerId, input, returnTo, cancellationToken);
    }

    private async Task<IActionResult> ShowNewAddressAsync(
        int customerId, CustomerAddressInput input, string? returnTo, CancellationToken cancellationToken,
        string viewName = nameof(NewAddress))
    {
        try
        {
            var cart = await customerDatabase.LoadCartAsync(customerId, cancellationToken);
            if (cart is null)
            {
                return Forbid();
            }

            var zones = viewName == nameof(PaymentMethods) ? [] : await accountDatabase.GetZonesAsync(cancellationToken);
            var destination = returnTo is "cart" or "checkout" or "addresses" or "payment-methods" ? returnTo : "home";
            IReadOnlyList<CustomerSavedAddress> saved = [];
            if (viewName == nameof(Addresses) || (destination is "cart" or "checkout" && cart.Items.Count > 0))
            {
                var header = await addresses.LoadDeliveryHeaderAsync(customerId, cancellationToken);
                if (viewName == nameof(Addresses)) saved = header.Addresses;
                if (header.CartZoneId is int zoneId && destination is "cart" or "checkout")
                {
                    zones = zones.Where(zone => zone.Id == zoneId).ToArray();
                }
            }
            var cards = viewName == nameof(PaymentMethods) ? await addresses.LoadCardsAsync(customerId, cancellationToken) : [];
            var profile = viewName == nameof(NewAddress) ? null
                : (await portalDatabase.LoadAsync(customerId, "My account", cancellationToken))?.PersonalInformation;
            if (viewName != nameof(NewAddress) && profile is null)
            {
                return Forbid();
            }
            return View(viewName,
                new CustomerNewAddressViewModel(input, zones, destination, cart.Address, cart.CartQuantity, saved,
                    cards, TempData["AddressPageNotice"] as string, profile));
        }
        catch (SqlException exception)
        {
            logger.LogWarning("Delivery address form failed to load. SQL error {ErrorNumber}.", exception.Number);
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                "Delivery zones are temporarily unavailable. Try again later.");
        }
    }

    private RedirectToActionResult ReturnToCustomerPage(string? returnTo, string notice)
    {
        if (returnTo is "addresses" or "payment-methods")
        {
            TempData["AddressPageNotice"] = notice;
            return RedirectToAction(returnTo == "addresses" ? nameof(Addresses) : nameof(PaymentMethods));
        }
        var (action, noticeKey) = returnTo switch
        {
            "cart" => (nameof(CustomerController.Cart), "CartPageNotice"),
            "checkout" => (nameof(CustomerController.Checkout), "CheckoutNotice"),
            _ => (nameof(CustomerController.Home), "CustomerNotice")
        };
        TempData[noticeKey] = notice;
        return RedirectToAction(action, "Customer");
    }
}
