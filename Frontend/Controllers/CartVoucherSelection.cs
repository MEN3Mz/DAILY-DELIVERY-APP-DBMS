namespace Frontend.Controllers;

internal static class CartVoucherSelection
{
    private const string CookieName = "LocalLoop.CartVoucher";

    public static (int? CartId, int? VoucherId) Read(HttpRequest request, int customerId)
    {
        var parts = request.Cookies[CookieName]?.Split(':');
        return parts is { Length: 3 } &&
            int.TryParse(parts[0], out var owner) && owner == customerId &&
            int.TryParse(parts[1], out var cartId) && cartId > 0 &&
            int.TryParse(parts[2], out var voucherId) && voucherId > 0
            ? (cartId, voucherId)
            : (null, null);
    }

    public static void Save(HttpContext context, int customerId, int cartId, int voucherId) =>
        context.Response.Cookies.Append(CookieName, $"{customerId}:{cartId}:{voucherId}", Options(context.Request));

    public static void Clear(HttpContext context) =>
        context.Response.Cookies.Delete(CookieName, Options(context.Request));

    private static CookieOptions Options(HttpRequest request) =>
        new() { Path = "/customer", HttpOnly = true, Secure = request.IsHttps, SameSite = SameSiteMode.Lax };
}
