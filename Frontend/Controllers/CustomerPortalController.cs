using System.Security.Claims;
using Frontend.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace Frontend.Controllers;

[Authorize(Roles = "customer")]
[AutoValidateAntiforgeryToken]
public sealed class CustomerPortalController(CustomerPortalDatabase database, CustomerAddressDatabase addresses,
    CustomerDatabase customerDatabase, CheckoutDatabase checkoutDatabase,
    ILogger<CustomerPortalController> logger) : Controller
{
    [HttpGet("/customer/orders")]
    public Task<IActionResult> Orders(CancellationToken cancellationToken) => ShowAsync("Orders", cancellationToken);

    [HttpGet("/customer/orders/{orderId:int:min(1)}/track")]
    public async Task<IActionResult> Track(int orderId, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var customerId))
        {
            return Forbid();
        }

        try
        {
            var portal = await database.LoadAsync(customerId, "Orders", cancellationToken, orderId);
            if (portal is null)
            {
                return Forbid();
            }
            var order = portal.Orders.SingleOrDefault();
            if (order is null)
            {
                return NotFound("This order could not be found.");
            }
            ViewData["FromTracking"] = true;
            var savedAddresses = order.IsPast
                ? (await addresses.LoadDeliveryHeaderAsync(customerId, cancellationToken)).Addresses
                : [];
            return View(new Frontend.ViewModels.CustomerOrderTrackingViewModel(order, portal.Address, portal.CartQuantity,
                portal.OrderLines, TempData["OrderNotice"] as string, savedAddresses));
        }
        catch (SqlException exception)
        {
            logger.LogWarning("Order tracking load failed. SQL error {ErrorNumber}.", exception.Number);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "Order tracking is temporarily unavailable. Try again later.");
        }
    }

    [HttpGet("/customer/account")]
    public Task<IActionResult> Account(CancellationToken cancellationToken) => ShowAsync("My account", cancellationToken);

    [HttpGet("/customer/vouchers")]
    public Task<IActionResult> Vouchers(CancellationToken cancellationToken) => ShowAsync("Vouchers", cancellationToken);

    [HttpPost("/customer/vouchers/apply")]
    public async Task<IActionResult> ApplyVoucher([FromForm] int voucherId, [FromForm] int cartId, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var customerId)) return Forbid();

        try
        {
            var cart = await checkoutDatabase.LoadAsync(customerId, voucherId, cancellationToken, voucherCartId: cartId);
            var voucher = cart?.Vouchers.FirstOrDefault(item => item.Id == cart.VoucherId);
            if (cart?.CartId == cartId && voucher is not null && cart.CanUseVoucher(voucher))
            {
                CartVoucherSelection.Save(HttpContext, customerId, cartId, voucher.Id);
            }
            else
            {
                TempData["VoucherNotice"] = "This voucher cannot be applied to your current cart.";
            }
        }
        catch (SqlException exception)
        {
            logger.LogWarning("Voucher application failed. SQL error {ErrorNumber}.", exception.Number);
            TempData["VoucherNotice"] = "The voucher could not be applied. Try again.";
        }

        return RedirectToAction(nameof(Vouchers));
    }

    [HttpPost("/customer/vouchers/remove")]
    public IActionResult RemoveVoucher()
    {
        CartVoucherSelection.Clear(HttpContext);
        return RedirectToAction(nameof(Vouchers));
    }

    [HttpGet("/customer/favourites")]
    public Task<IActionResult> Favourites([FromQuery] string? tab, CancellationToken cancellationToken) =>
        ShowAsync("Favourites", cancellationToken, tab is "products" or "recommended" ? tab : "businesses");

    [HttpGet("/customer/settings")]
    public Task<IActionResult> Settings(CancellationToken cancellationToken) => ShowAsync("Settings", cancellationToken);

    [HttpPost("/customer/orders/{id:int:min(1)}/action")]
    public async Task<IActionResult> OrderAction(int id, [FromForm] string actionType, [FromForm] int? suborderId,
        [FromForm] int? addressId, [FromForm] decimal? refund, [FromForm] int? rating,
        [FromForm] string? headline, [FromForm] string? description, [FromForm] bool review, CancellationToken cancellationToken,
        [FromForm] bool fromTracking)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var customerId))
        {
            return Forbid();
        }

        var reviewFragment = review && actionType is ("Feedback" or "Rider") ? $"review-{id}" : null;
        RedirectToActionResult ReturnToOrder() => fromTracking
            ? RedirectToAction(nameof(Track), null, new { orderId = id },
                suborderId is int partId && actionType is ("Feedback" or "Rider") ? $"delivery-review-{partId}"
                    : actionType == "Reorder" ? "order-details" : null)
            : RedirectToAction(nameof(Orders), null, null, reviewFragment);
        headline = headline?.Trim();
        if (!ModelState.IsValid || actionType is not ("Cancel" or "Reorder" or "Feedback" or "Rider")
            || (actionType == "Cancel" && refund is null or < 0)
            || (actionType == "Reorder" && addressId is null or < 1)
            || ((actionType is "Feedback" or "Rider") && (suborderId is null or < 1 || rating is null or < 1 or > 5))
            || (actionType == "Feedback" && (string.IsNullOrEmpty(headline) || headline.Length > 100 || description?.Length > 500)))
        {
            TempData["OrderNotice"] = "Check the details and try again.";
            return ReturnToOrder();
        }

        try
        {
            var result = await database.RunOrderActionAsync(customerId, id, suborderId, actionType, addressId,
                refund, rating, headline, description, cancellationToken);
            if (result == 0 && actionType == "Reorder")
            {
                TempData["CartPageNotice"] = "Available items were copied to your cart for the selected address.";
                return RedirectToAction("Cart", "Customer");
            }
            TempData["OrderNotice"] = result switch
            {
                0 when actionType == "Cancel" => "Order cancelled.",
                0 when actionType == "Rider" => "Rider rating submitted.",
                0 => "Feedback submitted.",
                -2 when actionType == "Reorder" => "That address already has an active cart. Choose another address.",
                -2 => "You already submitted feedback or a rating for this delivery.",
                -5 => "Choose one of your addresses in the original order’s zone.",
                -9 => "None of the items from this order are currently available to reorder.",
                -11 => "The refund amount changed. Review the new amount before cancelling.",
                -4 => "This action is unavailable for the order’s current status. Review its progress.",
                _ => "This action could not be completed. Check your order and try again."
            };
        }
        catch (SqlException exception)
        {
            logger.LogWarning("Order action failed. SQL error {ErrorNumber}.", exception.Number);
            TempData["OrderNotice"] = "The order could not be updated. Try again later.";
        }

        return ReturnToOrder();
    }

    private async Task<IActionResult> ShowAsync(string section, CancellationToken cancellationToken, string favoriteTab = "products")
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var customerId))
        {
            return Forbid();
        }

        try
        {
            var model = await database.LoadAsync(customerId, section, cancellationToken);
            if (model is not null && section == "Vouchers")
            {
                var (cartId, voucherId) = CartVoucherSelection.Read(Request, customerId);
                model = model with
                {
                    VoucherCart = await checkoutDatabase.LoadAsync(customerId, voucherId, cancellationToken, voucherCartId: cartId),
                    Notice = TempData["VoucherNotice"] as string
                };
            }
            if (model is not null && section == "Favourites")
            {
                var home = favoriteTab == "businesses" ? await customerDatabase.LoadHomeAsync(customerId, cancellationToken) : null;
                model = model with
                {
                    FavoriteTab = favoriteTab,
                    FavoriteBusinesses = home?.Businesses.Where(business => business.IsFavorite).ToArray() ?? [],
                    Notice = TempData["FavoritesNotice"] as string
                };
            }
            if (model is not null && section == "Orders")
            {
                model = model with
                {
                    Addresses = (await addresses.LoadDeliveryHeaderAsync(customerId, cancellationToken)).Addresses,
                    Notice = TempData["OrderNotice"] as string
                };
            }
            return model is null ? Forbid() : View("Portal", model);
        }
        catch (SqlException exception)
        {
            logger.LogWarning("Customer portal load failed. SQL error {ErrorNumber}.", exception.Number);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "This page is temporarily unavailable. Try again later.");
        }
    }
}
