using System.Security.Claims;
using System.Text.Json;
using Frontend.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Frontend.ViewModels;

namespace Frontend.Controllers;

[Authorize(Roles = "admin,partner,rider")]
[AutoValidateAntiforgeryToken]
public sealed class ManagementController(ManagementDatabase database, AccountDatabase accounts,
    ILogger<ManagementController> logger) : Controller
{
    private static readonly string[] PartnerSections = ["profile", "phones", "products", "sales", "feedback"];

    [HttpGet("/admin/{section}")]
    public Task<IActionResult> AdminPage(string section, DateOnly? from, DateOnly? to, int? zoneId, string? businessType, CancellationToken token)
    {
        var slug = section.ToLowerInvariant();
        if (slug == "platform-health")
            return Task.FromResult<IActionResult>(RedirectToAction(nameof(Dashboard), new { role = "admin" }));
        if (!ManagementDatabase.AdminSections.Any(item => item.Slug == slug))
            return Task.FromResult<IActionResult>(NotFound());
        var page = ManagementDatabase.AdminPageFor(slug);
        if (page != slug)
            return Task.FromResult<IActionResult>(RedirectToAction(nameof(AdminPage), new { section = page, from, to }));
        ViewData["AdminSection"] = slug;
        if (slug == "revenue")
            ViewData["RevenueFilter"] = new AdminRevenueFilter(zoneId > 0 ? zoneId : null,
                businessType is "Restaurant" or "Pharmacy" ? businessType : null);
        return Dashboard("admin", from, to, token);
    }

    [HttpGet("/partner/{section:regex(^(profile|phones|products|sales|feedback)$)}")]
    public Task<IActionResult> PartnerPage(string section, DateOnly? from, DateOnly? to, CancellationToken token)
    {
        if (!User.IsInRole("partner")) return Task.FromResult<IActionResult>(Forbid());
        if (section.Equals("phones", StringComparison.OrdinalIgnoreCase))
            return Task.FromResult<IActionResult>(RedirectToAction(nameof(PartnerPage), new { section = "profile" }));
        ViewData["PartnerSection"] = section.ToLowerInvariant();
        return Dashboard("partner", from, to, token);
    }

    [HttpPost("/{role:regex(^(admin|partner|rider)$)}/logout")]
    public async Task<IActionResult> Logout(string role)
    {
        if (!User.IsInRole(role))
        {
            return Forbid();
        }
        await HttpContext.SignOutAsync();
        return RedirectToAction("Login", "Account");
    }

    [Authorize(Roles = "rider")]
    [HttpGet("/rider/account")]
    public async Task<IActionResult> RiderAccount(DateOnly? from, DateOnly? to, CancellationToken token)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)) return Forbid();
        try
        {
            var profile = await database.LoadRiderAccountAsync(id, token);
            if (profile is null) return Forbid();
            var end = to ?? DateOnly.FromDateTime(DateTime.Today);
            return View(nameof(Dashboard), new ManagementViewModel("rider", profile.Name, $"{profile.Zone} · {profile.Vehicle}",
                from ?? end.AddYears(-1), end, [], []) { RiderAccount = profile });
        }
        catch (SqlException error)
        {
            logger.LogWarning("Rider account load failed. SQL error {ErrorNumber}.", error.Number);
            return StatusCode(503, "Account information is temporarily unavailable.");
        }
    }

    [HttpGet("/{role:regex(^(admin|partner|rider)$)}")]
    public async Task<IActionResult> Dashboard(string role, DateOnly? from, DateOnly? to, CancellationToken token)
    {
        if (!User.IsInRole(role) || !int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
        {
            return Forbid();
        }
        var end = to ?? DateOnly.FromDateTime(DateTime.Today);
        var start = from ?? end.AddYears(-1);
        if (start > end)
        {
            TempData["ManagementNotice"] = "Choose a start date on or before the end date.";
            start = end;
        }
        try
        {
            var adminSection = ViewData["AdminSection"] as string;
            var model = await database.LoadAsync(role, id, start, end, token,
                adminOverview: role == "admin" && adminSection is null,
                revenueFilter: ViewData["RevenueFilter"] as AdminRevenueFilter);
            if (model is null)
            {
                return Forbid();
            }
            if (!ManagementDatabase.CanOpenAdminPage(adminSection, model.IsSuperAdmin)) return Forbid();
            if (role == "admin")
            {
                ViewData["AdminFailedDialog"] = TempData["AdminFailedDialog"] as string;
                ViewData["AdminFormValues"] = TempData["AdminFormValues"] as string;
            }
            var view = role switch { "partner" => "PartnerDashboard", "admin" => "AdminDashboard", _ => nameof(Dashboard) };
            return View(view, model with
            {
                Notice = TempData["ManagementNotice"] as string,
                Zones = role == "partner" || model.IsSuperAdmin ? await accounts.GetZonesAsync(token) : []
            });
        }
        catch (SqlException error)
        {
            logger.LogWarning("Management data request failed. SQL error {ErrorNumber}.", error.Number);
            if (role == "admin")
            {
                Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                return View("AdminUnavailable", new ManagementViewModel("admin", User.Identity?.Name ?? "Administrator",
                    "Administration", start, end, [], []));
            }
            return StatusCode(503, "The workspace is temporarily unavailable. Try again later.");
        }
    }

    [HttpPost("/{role:regex(^(admin|partner|rider)$)}/action")]
    public async Task<IActionResult> Update(string role, [FromForm] string action, [FromForm] int? target,
        [FromForm] bool? available, [FromForm] string? name, [FromForm] string? description,
        [FromForm] string? category, [FromForm] decimal? price, [FromForm] decimal? discount,
        [FromForm] TimeOnly? opening, [FromForm] TimeOnly? closing, [FromForm] string? phone,
        [FromForm] string? website, [FromForm(Name = "Options")] ManagementOptions options, CancellationToken token)
    {
        if (!User.IsInRole(role) || !int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
        {
            return Forbid();
        }
        var inlineValidation = Request.Headers["X-Daily-Form"] == "inline";
        IActionResult ReturnUpdateError(string message)
        {
            if (inlineValidation) return UnprocessableEntity(new { error = message });
            SetUpdateNotice(message);
            return ReturnToDashboard();
        }
        RedirectToActionResult ReturnToDashboard()
        {
            var section = Request.Query["section"].ToString();
            if (role == "admin" && ManagementDatabase.AdminSections.Any(item => item.Slug == section))
                return RedirectToAction(nameof(AdminPage), new { section = ManagementDatabase.AdminPageFor(section),
                    from = Request.Query["from"].FirstOrDefault(), to = Request.Query["to"].FirstOrDefault() });
            if (role == "partner" && PartnerSections.Contains(section))
                return RedirectToAction(nameof(PartnerPage), new { section });
            if (role == "rider")
                return RedirectToAction(nameof(Dashboard), new { role, section,
                    from = Request.Query["from"].ToString(), to = Request.Query["to"].ToString() });
            return RedirectToAction(nameof(Dashboard), new { role });
        }
        var addingBusinessPhone = role == "partner" && action == "add-business-phone";
        void SetUpdateNotice(string message)
        {
            TempData["ManagementNotice"] = message;
            if (role == "admin")
            {
                TempData["AdminFailedDialog"] = $"admin-{action}-{(target is int idValue ? idValue.ToString() : "new")}";
                var values = new Dictionary<string, string>
                {
                    ["name"] = name ?? "", ["description"] = description ?? "", ["category"] = category ?? "",
                    ["price"] = Request.Form["price"].ToString(), ["available"] = Request.Form["available"].ToString(),
                    ["Options.Expiry"] = Request.Form["Options.Expiry"].ToString(),
                    ["Options.FirstName"] = options.FirstName ?? "", ["Options.MiddleName"] = options.MiddleName ?? "",
                    ["Options.LastName"] = options.LastName ?? "",
                    ["Options.Username"] = options.Username ?? "", ["Options.Email"] = options.Email ?? "",
                    ["Options.Type"] = options.Type ?? "", ["Options.ZoneId"] = Request.Form["Options.ZoneId"].ToString()
                };
                TempData["AdminFormValues"] = JsonSerializer.Serialize(values
                    .Where(item => item.Value.Length is > 0 and <= 255).ToDictionary());
            }
        }
        RedirectToActionResult ReturnPhoneError(string message)
        {
            TempData["AddBusinessPhoneError"] = message;
            TempData["AddBusinessPhoneValue"] = phone is { Length: <= 11 } ? phone : null;
            return RedirectToAction(nameof(PartnerPage), new { section = "profile" });
        }

        var availabilityJson = role == "rider" && action == "availability" &&
            Request.Headers.Accept.ToString().Contains("application/json", StringComparison.OrdinalIgnoreCase);
        if (availabilityJson && (!ModelState.IsValid || available is null))
        {
            return BadRequest(new { error = "Choose a valid availability setting." });
        }
        if (addingBusinessPhone && !IsBusinessPhone(phone))
        {
            if (inlineValidation) return ReturnUpdateError("Enter an 11-digit business phone number.");
            return ReturnPhoneError("Enter an 11-digit business phone number.");
        }
        website = website?.Trim();
        if (website?.StartsWith("www.", StringComparison.OrdinalIgnoreCase) == true)
        {
            website = $"https://{website}";
        }
        if (!string.IsNullOrEmpty(website) &&
            (!Uri.TryCreate(website, UriKind.Absolute, out var webAddress) ||
             webAddress.Scheme is not ("https" or "http") ||
             string.IsNullOrEmpty(webAddress.Host) || !string.IsNullOrEmpty(webAddress.UserInfo)))
        {
            return ReturnUpdateError("Enter a valid website, such as www.example.com.");
        }
        if (!ModelState.IsValid || name?.Length > 100 || description?.Length > 255 ||
            category?.Length > 50 || website?.Length > 255 || phone?.Length > 11 ||
            price is > 99999999.99m || discount is > 99999999.99m || options.Type?.Length > 20 ||
            options.FoodCategory?.Length > 50 || options.FirstName?.Length > 30 || options.MiddleName?.Length > 30 ||
            options.LastName?.Length > 30 ||
            options.Username?.Length > 30 || options.Password?.Length > 30 || options.Email?.Length > 100 ||
            (action == "voucher" && name?.Length > 30))
        {
            return ReturnUpdateError("Check the entered values and try again.");
        }
        try
        {
            var status = await database.UpdateAsync(id, role, action, target, available, name, description,
                category, price, discount, opening, closing, phone, website, options, token);
            if (addingBusinessPhone && status != 0)
            {
                var message = status == -2
                    ? "This phone number is already listed for your business."
                    : "The phone number could not be added. Check the number and try again.";
                return inlineValidation ? ReturnUpdateError(message) : ReturnPhoneError(message);
            }
            var notice = status switch
            {
                0 => action switch
                {
                    "voucher" => $"Voucher {name?.Trim()} was issued.",
                    "approve" => "Business approved.",
                    "reject" => "Business application rejected.",
                    "suspend" => "Business suspended.",
                    "reinstate" => "Business reinstated.",
                    "blacklist" => "Customer blacklisted.",
                    "lift-blacklist" => "Blacklist lifted.",
                    "create-admin" => "Administrator created.",
                    "assign-zone" => "Administrator zone updated.",
                    "create-zone" => "Zone created.",
                    "zone-fee" => "Delivery fee updated.",
                    "promotion" => discount == 0 ? "Discount removed." : "Discount saved.",
                    _ => "Changes saved."
                },
                -1 when action == "promotion" => "Enter a discount from zero up to half the product price. Enter zero to remove it.",
                -1 when action == "voucher" => "Check the voucher code, amount and expiration. Use a future or current date, and keep percentage discounts at 100% or less.",
                -1 when action == "create-admin" => "Check the account details. Choose a zone for a Zone Admin and leave the zone empty for a Super Admin.",
                -1 => "Check the entered values and try again.",
                -2 when action == "create-zone" => "That zone name is already in use. Enter a different name.",
                -2 when action == "voucher" => "That voucher code is already in use. Enter a different code.",
                -2 when action == "register-business" => "A business is already registered to this partner account.",
                -2 when action == "create-admin" => "That username or email address is already in use.",
                -3 when action == "lift-blacklist" => "Only the administrator who set this blacklist can lift it. Contact that administrator.",
                -3 => "You are not allowed to change this record. Choose a record in your assigned scope.",
                -4 when action is "approve" or "reject" => "This business application is no longer pending. Refresh the directory to see its current status.",
                -4 when action == "suspend" => "Only an active business can be suspended. Refresh the directory to see its current status.",
                -4 when action == "reinstate" => "Only a suspended business can be reinstated. Refresh the directory to see its current status.",
                -4 => "This action is unavailable for the current status. Refresh the page and review the record.",
                _ => "The change could not be saved."
            };
            if (availabilityJson)
            {
                return status == 0 ? Json(new { available }) : Conflict(new { error = notice });
            }
            if (status != 0) return ReturnUpdateError(notice);
            if (role == "admin") TempData["AdminSuccessNotice"] = notice;
            else SetUpdateNotice(notice);
        }
        catch (SqlException error)
        {
            logger.LogWarning("Management update failed. SQL error {ErrorNumber}.", error.Number);
            if (availabilityJson)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = "Availability could not be saved. Try again." });
            }
            if (addingBusinessPhone && !inlineValidation) return ReturnPhoneError("The phone number could not be added. Try again later.");
            return ReturnUpdateError("The change could not be saved. Try again later.");
        }
        var redirect = ReturnToDashboard();
        return inlineValidation
            ? Json(new { redirect = Url.Action(redirect.ActionName, redirect.RouteValues) })
            : redirect;
    }

    private static bool IsBusinessPhone(string? phone) =>
        phone is { Length: 11 } && phone.All(char.IsAsciiDigit);
}
