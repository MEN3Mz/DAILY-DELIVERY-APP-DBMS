using System.Security.Claims;
using Frontend.Data;
using Frontend.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace Frontend.Controllers;

[Authorize(Roles = "customer")]
[AutoValidateAntiforgeryToken]
public sealed class CustomerController(
    CustomerDatabase database, CheckoutDatabase checkoutDatabase, ILogger<CustomerController> logger) : Controller
{
    [HttpPost("/customer/logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync();
        return RedirectToAction("Login", "Account");
    }

    [HttpGet("/customer")]
    public async Task<IActionResult> Home(CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var customerId))
        {
            return Forbid();
        }

        try
        {
            var model = await database.LoadHomeAsync(customerId, cancellationToken);
            return model is null ? Forbid() : View(model with { Notice = TempData["CustomerNotice"] as string });
        }
        catch (SqlException exception)
        {
            logger.LogWarning("Customer home database request failed. SQL error {ErrorNumber}.", exception.Number);
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return View(new CustomerHomeViewModel(User.Identity?.Name ?? "Customer", null, 0, [],
                "The marketplace is temporarily unavailable. Refresh to try again."));
        }
    }

    [HttpGet("/customer/businesses/find")]
    public async Task<IActionResult> FindBusinesses(string? q, string? category, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var customerId)) return Forbid();
        if (q?.Length > 100 || category?.Length > 50) return BadRequest();
        try
        {
            var ids = await database.FindBusinessIdsAsync(customerId,
                string.IsNullOrWhiteSpace(q) ? null : q.Trim(),
                string.IsNullOrWhiteSpace(category) ? null : category.Trim(), cancellationToken);
            return Json(ids);
        }
        catch (SqlException exception)
        {
            logger.LogWarning("Business search failed. SQL error {ErrorNumber}.", exception.Number);
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
    }

    [HttpGet("/customer/businesses/{id:int:min(1)}")]
    public async Task<IActionResult> Business(int id, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var customerId))
        {
            return Forbid();
        }

        try
        {
            var model = await database.LoadBusinessAsync(customerId, id, cancellationToken);
            if (model is null)
            {
                return NotFound();
            }
            var cart = await database.LoadCartAsync(customerId, cancellationToken);
            return View(model with { Cart = cart, CartQuantity = cart?.CartQuantity ?? model.CartQuantity });
        }
        catch (SqlException exception)
        {
            logger.LogWarning("Business database request failed. SQL error {ErrorNumber}.", exception.Number);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "This business is temporarily unavailable. Try again later.");
        }
    }

    [HttpGet("/customer/cart")]
    public async Task<IActionResult> Cart(CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var customerId))
        {
            return Forbid();
        }

        try
        {
            var model = await database.LoadCartAsync(customerId, cancellationToken);
            return model is null ? Forbid() : View(model with { Notice = TempData["CartPageNotice"] as string });
        }
        catch (SqlException exception)
        {
            logger.LogWarning("Cart load failed. SQL error {ErrorNumber}.", exception.Number);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "Your cart is temporarily unavailable. Try again later.");
        }
    }

    [HttpPost("/customer/cart/note")]
    public async Task<IActionResult> SaveCartNote([FromForm] int productId, [FromForm] string? notes,
        [FromForm] bool returnToCheckout, [FromForm] int? voucherId, [FromForm] string? paymentMethod,
        [FromForm] int? cardId, CancellationToken cancellationToken, [FromForm] int? returnToBusinessId)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var customerId))
        {
            return Forbid();
        }
        RedirectToActionResult ReturnToItemPage(string? error)
        {
            if (!returnToCheckout && returnToBusinessId is > 0)
            {
                if (error is not null) TempData["MenuCartError"] = error;
                return RedirectToAction(nameof(Business), new { id = returnToBusinessId });
            }
            if (error is not null)
                TempData[returnToCheckout ? "CheckoutNotice" : "CartPageNotice"] = error;
            return returnToCheckout
                ? RedirectToAction(nameof(Checkout), new { voucherId, paymentMethod, cardId })
                : RedirectToAction(nameof(Cart));
        }
        if (productId <= 0) return ReturnToItemPage("This product is no longer in your active cart.");
        if (notes?.Length > 255) return ReturnToItemPage("Keep your note to 255 characters or fewer.");

        var note = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        try
        {
            var updated = await database.SaveCartNoteAsync(customerId, productId, note, cancellationToken);
            return ReturnToItemPage(updated ? null : "This product is no longer in your active cart.");
        }
        catch (SqlException exception)
        {
            logger.LogWarning("Cart note update failed. SQL error {ErrorNumber}.", exception.Number);
            return ReturnToItemPage("Your note could not be saved. Try again later.");
        }
    }

    [HttpPost("/customer/cart/remove")]
    public Task<IActionResult> RemoveCartItem(
        [FromForm] int productId, [FromForm] bool returnToCheckout, [FromForm] int? voucherId,
        CancellationToken cancellationToken, [FromForm] string? paymentMethod, [FromForm] int? cardId,
        [FromForm] int? returnToBusinessId) =>
        UpdateCartItemAsync(productId, previousQuantity: null, quantity: null, returnToCheckout,
            voucherId, cancellationToken, paymentMethod, cardId, returnToBusinessId);

    [HttpPost("/customer/cart/quantity")]
    public async Task<IActionResult> ChangeCartItem(
        [FromForm] int productId, [FromForm] int previousQuantity, [FromForm] int quantity,
        [FromForm] bool returnToCheckout, [FromForm] int? voucherId, CancellationToken cancellationToken,
        [FromForm] string? paymentMethod, [FromForm] int? cardId, [FromForm] int? returnToBusinessId)
    {
        if (!ModelState.IsValid || previousQuantity is < 1 or > 10 || quantity is < 1 or > 10)
        {
            return BadRequest();
        }

        return await UpdateCartItemAsync(productId, previousQuantity, quantity, returnToCheckout, voucherId,
            cancellationToken, paymentMethod, cardId, returnToBusinessId);
    }

    private async Task<IActionResult> UpdateCartItemAsync(
        int productId, int? previousQuantity, int? quantity, bool returnToCheckout, int? voucherId,
        CancellationToken cancellationToken, string? paymentMethod, int? cardId, int? returnToBusinessId)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var customerId))
        {
            return Forbid();
        }
        if (productId <= 0)
        {
            return BadRequest();
        }

        string notice;
        var updated = false;
        try
        {
            var result = await database.UpdateCartItemAsync(customerId, productId, previousQuantity, quantity, cancellationToken);
            updated = result == 0;
            notice = result switch
            {
                0 => quantity is null ? "Product removed from your cart." : "Cart quantity updated.",
                -1 => "This product is no longer in your cart.",
                -6 => "You can add up to 10 of this product.",
                -11 => "The cart quantity changed. Check the current quantity and try again.",
                -13 => "Use Remove to take this product out of your cart.",
                _ => "The cart could not be updated. Check availability or remove this product."
            };
        }
        catch (SqlException exception)
        {
            logger.LogWarning("Cart item update failed. SQL error {ErrorNumber}.", exception.Number);
            notice = "Your cart is temporarily unavailable. Try again later.";
        }

        if (returnToCheckout)
        {
            TempData["CheckoutNotice"] = notice;
            return RedirectToAction(nameof(Checkout), new { voucherId, paymentMethod, cardId });
        }

        if (returnToBusinessId is > 0)
        {
            if (!updated) TempData["MenuCartError"] = notice;
            return RedirectToAction(nameof(Business), new { id = returnToBusinessId });
        }

        TempData["CartPageNotice"] = notice;
        return RedirectToAction(nameof(Cart));
    }

    [HttpGet("/customer/checkout")]
    public async Task<IActionResult> Checkout([FromQuery] int? voucherId, [FromQuery] string? voucherCode,
        CancellationToken cancellationToken, [FromQuery] string? paymentMethod, [FromQuery] int? cardId, [FromQuery] bool removeVoucher)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var customerId))
        {
            return Forbid();
        }

        var (savedCartId, savedVoucherId) = CartVoucherSelection.Read(Request, customerId);
        if (removeVoucher) CartVoucherSelection.Clear(HttpContext);
        var useSaved = !removeVoucher && voucherId is null && string.IsNullOrWhiteSpace(voucherCode);
        var savedPaymentMethod = TempData["CheckoutPaymentMethod"] as string;
        return await ShowCheckoutAsync(customerId, removeVoucher ? null : voucherId ?? (useSaved ? savedVoucherId : null),
            paymentMethod ?? savedPaymentMethod, cardId, TempData["CheckoutNotice"] as string,
            TempData["CheckoutOrderId"] as int?, cancellationToken, removeVoucher ? null : voucherCode?.Trim(),
            useSaved ? savedCartId : null, rememberVoucher: !removeVoucher);
    }

    [HttpPost("/customer/checkout")]
    public async Task<IActionResult> PlaceOrder(
        [FromForm] string? paymentMethod, [FromForm] int? cardId, [FromForm] int? voucherId,
        [FromForm] string? reviewToken, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var customerId))
        {
            return Forbid();
        }

        string? notice = null;
        if (paymentMethod is not ("Cash" or "Card" or "Wallet"))
        {
            notice = "Choose a payment method.";
        }
        else if (paymentMethod == "Card" && cardId is null or <= 0)
        {
            notice = "Choose one of your saved cards.";
        }
        else if (string.IsNullOrEmpty(reviewToken) || reviewToken.Length > 128 || !ModelState.IsValid)
        {
            notice = "Review your cart total again before placing the order.";
        }

        if (notice is null)
        {
            try
            {
                var result = await checkoutDatabase.PlaceAsync(
                    customerId, paymentMethod!, paymentMethod == "Card" ? cardId : null,
                    voucherId, reviewToken!, cancellationToken);
                if (result.Code == 0 && result.OrderId is int orderId)
                {
                    CartVoucherSelection.Clear(HttpContext);
                    TempData["CheckoutOrderId"] = orderId;
                    return RedirectToAction(nameof(Checkout));
                }

                notice = result.Code switch
                {
                    -12 => "That voucher is no longer available. Review your total and try again.",
                    -1 when voucherId.HasValue => "That voucher could not be applied. Review your total and try again.",
                    -3 => "This account cannot place an order. Contact support for help.",
                    -4 => "A business may be closed, or your cart may have changed. Check your cart and try again.",
                    -5 => "A business in your cart cannot deliver to your active address. Check your cart.",
                    -7 when paymentMethod == "Wallet" => "Your wallet balance is too low. Choose Cash or Card.",
                    -7 when paymentMethod == "Card" => "That card is unavailable. Choose another saved card or payment method.",
                    -8 => "No rider is available in your zone right now. Try again in a few minutes.",
                    -9 => "Your cart is empty. Add products before checking out.",
                    -11 => "Your cart or total changed. Review the updated total before placing your order.",
                    _ => "The order could not be placed. Review your cart and try again."
                };
            }
            catch (SqlException exception)
            {
                logger.LogWarning("Checkout failed. SQL error {ErrorNumber}.", exception.Number);
                notice = "Checkout is temporarily unavailable. Review your cart and try again.";
            }
        }

        return await ShowCheckoutAsync(customerId, voucherId, paymentMethod, cardId, notice, null, cancellationToken);
    }

    private async Task<IActionResult> ShowCheckoutAsync(
        int customerId, int? voucherId, string? paymentMethod, int? cardId,
        string? notice, int? orderId, CancellationToken cancellationToken, string? voucherCode = null,
        int? voucherCartId = null, bool rememberVoucher = false)
    {
        try
        {
            var hasCode = !string.IsNullOrEmpty(voucherCode);
            var model = await checkoutDatabase.LoadAsync(customerId, hasCode ? null : voucherId, cancellationToken,
                voucherCode is { Length: > 0 and <= 30 } ? voucherCode : null, voucherCartId);
            if (model is null)
            {
                return Forbid();
            }

            var voucherError = hasCode && model.VoucherId is null
                ? "That voucher code is invalid or unavailable for this account."
                : !hasCode && voucherId.HasValue && model.VoucherId != voucherId
                    ? "That voucher is no longer available. Review your total before placing your order."
                    : null;

            var selected = model.Vouchers.FirstOrDefault(voucher => voucher.Id == model.VoucherId);
            if (rememberVoucher && selected is not null && model.CartId is int cartId && model.CanUseVoucher(selected))
            {
                CartVoucherSelection.Save(HttpContext, customerId, cartId, selected.Id);
            }
            else if (selected is not null && !model.CanUseVoucher(selected))
            {
                model = await checkoutDatabase.LoadAsync(customerId, null, cancellationToken) ?? model;
                voucherError = "This voucher cannot be applied to your current cart.";
                if (voucherCartId is not null) CartVoucherSelection.Clear(HttpContext);
            }
            else if (voucherCartId is not null && selected is null)
            {
                CartVoucherSelection.Clear(HttpContext);
            }

            return View(nameof(Checkout), model with
            {
                PaymentMethod = paymentMethod switch
                {
                    "Cash" or "Card" => paymentMethod,
                    "Wallet" when model.WalletBalance >= model.Total => paymentMethod,
                    _ => null
                },
                CardId = paymentMethod == "Card" && model.Cards.Any(card => card.Id == cardId) ? cardId : null,
                Notice = notice, OrderId = orderId, VoucherError = voucherError,
                Receipt = orderId is int confirmedId
                    ? await checkoutDatabase.LoadReceiptAsync(customerId, confirmedId, cancellationToken)
                    : null
            });
        }
        catch (SqlException exception)
        {
            logger.LogWarning("Checkout review failed. SQL error {ErrorNumber}.", exception.Number);
            if (orderId.HasValue)
            {
                return View(nameof(Checkout), new CustomerCheckoutViewModel(
                    null, null, [], 0, 0, [], [], null, 0, "", OrderId: orderId));
            }

            return StatusCode(StatusCodes.Status503ServiceUnavailable, "Checkout is temporarily unavailable. Try again later.");
        }
    }

    [HttpPost("/customer/businesses/{id:int:min(1)}/cart")]
    public async Task<IActionResult> AddToCart(
        int id, [FromForm] int productId, [FromForm] int quantity, [FromForm] string? notes,
        [FromForm] bool returnToFavorites, CancellationToken cancellationToken, [FromForm] string? favoriteTab)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var customerId))
        {
            return Forbid();
        }
        if (productId <= 0 || quantity is < 1 or > 10 || notes?.Length > 255)
        {
            return BadRequest();
        }

        try
        {
            var result = await database.AddToCartAsync(customerId, id, productId, quantity, notes?.Trim(), cancellationToken);
            TempData["CartAdded"] = result == 0;
            TempData["CartNotice"] = result switch
            {
                0 => quantity == 1 ? "Added one item to your cart." : $"Added {quantity} items to your cart.",
                -10 => "Set an active delivery address before adding items to your cart.",
                -5 => "This business does not deliver to your active address.",
                -6 => "You can add up to 10 of this product.",
                _ => "The cart could not be updated. Refresh to check availability."
            };
        }
        catch (SqlException exception)
        {
            logger.LogWarning("Cart update failed. SQL error {ErrorNumber}.", exception.Number);
            TempData["CartNotice"] = "The cart is temporarily unavailable. Try again later.";
        }

        if (returnToFavorites)
        {
            TempData["FavoritesNotice"] = TempData["CartNotice"];
            return RedirectToAction("Favourites", "CustomerPortal", new { tab = favoriteTab == "recommended" ? "recommended" : "products" });
        }
        TempData["CartProductId"] = productId;
        return RedirectToAction(nameof(Business), new { id });
    }

    [HttpPost("/customer/businesses/{id:int:min(1)}/favorites")]
    public async Task<IActionResult> ToggleProductFavorite(
        int id, [FromForm] int productId, [FromForm] bool returnToFavorites, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var customerId))
        {
            return Forbid();
        }

        var json = Request.Headers.Accept.ToString().Contains("application/json", StringComparison.OrdinalIgnoreCase);
        string? error = null;
        try
        {
            var business = await database.LoadBusinessAsync(customerId, id, cancellationToken);
            var product = business?.Products.FirstOrDefault(item => item.Id == productId);
            if (product is not null && await database.ToggleFavoriteAsync(customerId, productId, cancellationToken, "Product"))
            {
                if (json)
                {
                    return Json(new { isFavorite = !product.IsFavorite });
                }
            }
            else
            {
                error = "This product could not be updated. Refresh and try again.";
            }
        }
        catch (SqlException exception)
        {
            logger.LogWarning("Product favourite failed. SQL error {ErrorNumber}.", exception.Number);
            error = "Favourites are temporarily unavailable. Try again later.";
        }

        if (error is not null)
        {
            if (json)
            {
                return Conflict(new { error });
            }
            TempData["CartProductId"] = productId;
            TempData["CartNotice"] = error;
        }

        if (returnToFavorites)
        {
            TempData["FavoritesNotice"] = TempData["CartNotice"];
            TempData.Remove("CartProductId");
            return RedirectToAction("Favourites", "CustomerPortal", new { tab = "products" });
        }
        return RedirectToAction(nameof(Business), new { id });
    }

    [HttpPost("/customer/favorites")]
    public async Task<IActionResult> ToggleFavorite(
        [FromForm] int businessId, [FromForm] bool fromBusiness, [FromForm] bool returnToFavorites,
        CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var customerId))
        {
            return Forbid();
        }

        var json = Request.Headers.Accept.ToString().Contains("application/json", StringComparison.OrdinalIgnoreCase);
        string? error = null;
        string? group = null;
        try
        {
            var home = await database.LoadHomeAsync(customerId, cancellationToken);
            var business = home?.Businesses.FirstOrDefault(item => item.Id == businessId);
            if (await database.ToggleBusinessFavoriteAsync(customerId, businessId, cancellationToken) is bool isFavorite)
            {
                if (json)
                {
                    return Json(new { isFavorite });
                }
                group = business?.Type == "Pharmacy" ? "pharmacies" : "restaurants";
            }
            else
            {
                error = "That business could not be updated. Refresh and try again.";
            }
        }
        catch (SqlException exception)
        {
            logger.LogWarning("Favourite update failed. SQL error {ErrorNumber}.", exception.Number);
            error = "Favourites are temporarily unavailable. Try again later.";
        }

        if (error is not null)
        {
            if (json)
            {
                return Conflict(new { error });
            }
            TempData[fromBusiness ? "BusinessNotice" : returnToFavorites ? "FavoritesNotice" : "CustomerNotice"] = error;
        }

        if (fromBusiness)
        {
            return RedirectToAction(nameof(Business), new { id = businessId });
        }
        if (returnToFavorites)
        {
            return RedirectToAction("Favourites", "CustomerPortal");
        }
        return RedirectToAction(nameof(Home), controllerName: null, routeValues: null, fragment: group);
    }
}
