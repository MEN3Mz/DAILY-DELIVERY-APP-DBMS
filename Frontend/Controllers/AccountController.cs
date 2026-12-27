using System.Globalization;
using System.Security.Claims;
using Frontend.Data;
using Frontend.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.SqlClient;

namespace Frontend.Controllers;

[AutoValidateAntiforgeryToken]
public sealed class AccountController(AccountDatabase database, ILogger<AccountController> logger) : Controller
{
    private static readonly AccountZone[] PreviewZones =
        [new(1, "Downtown"), new(2, "East District"), new(3, "West District")];

    [Authorize(Roles = "customer,rider")]
    [HttpPost("/{role:regex(^(customer|rider)$)}/account/password")]
    public async Task<IActionResult> ChangePassword(string role, [FromForm] string? currentPassword,
        [FromForm] string? newPassword, [FromForm] string? repeatedPassword, CancellationToken cancellationToken)
    {
        if (!User.IsInRole(role) || !int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            return Forbid();
        }

        string notice;
        var changed = false;
        if (!ModelState.IsValid || currentPassword is not { Length: > 0 and <= 30 } ||
            newPassword is not { Length: > 0 and <= 30 } || string.IsNullOrWhiteSpace(newPassword) ||
            !string.Equals(newPassword, repeatedPassword, StringComparison.Ordinal) ||
            string.Equals(currentPassword, newPassword, StringComparison.Ordinal))
        {
            notice = "Enter your current password and two matching new passwords. The new password must differ from the current one.";
        }
        else
        {
            try
            {
                changed = await database.ChangePasswordAsync(userId, role == "rider", currentPassword, newPassword,
                    repeatedPassword!, cancellationToken);
                notice = changed ? "Password changed." : "The password could not be changed. Check your current password and try again.";
            }
            catch (SqlException exception)
            {
                logger.LogWarning("Password change failed. SQL error {ErrorNumber}.", exception.Number);
                notice = "Password changes are temporarily unavailable. Try again later.";
            }
        }

        TempData["PasswordNotice"] = notice;
        TempData["PasswordChangeFailed"] = !changed;
        return role == "rider"
            ? RedirectToAction("RiderAccount", "Management", null, "change-password")
            : RedirectToAction("Account", "CustomerPortal", null, "change-password");
    }

    [HttpGet("/login")]
    public async Task<IActionResult> Login(CancellationToken cancellationToken)
    {
        ViewData["AlternateRegistration"] = await RegistrationViewAsync(new(), "customer", cancellationToken);
        return View(new LoginViewModel
        {
            Notice = TempData["AccountNotice"] as string,
            BlacklistReason = HttpContext.Items[CustomerAccessCookieEvents.BlacklistWarning] as string
        });
    }

    [HttpGet("/admin/login")]
    public IActionResult AdminLogin() => View("Login", new LoginViewModel { IsAdminLogin = true });

    [HttpGet("/register")]
    public async Task<IActionResult> Register(CancellationToken cancellationToken) =>
        View(await RegistrationViewAsync(new(), "customer", cancellationToken));

    [HttpPost("/login")]
    public Task<IActionResult> LoginPost([FromForm(Name = "Credentials")] LoginInput credentials, CancellationToken cancellationToken) =>
        SignInAsync(credentials, admin: false, cancellationToken);

    [HttpPost("/admin/login")]
    public Task<IActionResult> AdminLoginPost([FromForm(Name = "Credentials")] LoginInput credentials, CancellationToken cancellationToken) =>
        SignInAsync(credentials, admin: true, cancellationToken);

    [HttpPost("/register")]
    public async Task<IActionResult> RegisterPost(
        [FromForm(Name = "Input")] RegistrationInput input, [FromForm] string? role, CancellationToken cancellationToken)
    {
        if (role is not ("customer" or "partner" or "rider"))
        {
            return NotFound();
        }

        var model = await RegistrationViewAsync(input, role, cancellationToken);

        if (role == "rider")
        {
            RequireRiderField(input.VehicleType, nameof(input.VehicleType), "Enter your vehicle type.");
            RequireRiderField(input.PlateNumber, nameof(input.PlateNumber), "Enter your plate number.");
            RequireRiderField(input.LicenseNumber, nameof(input.LicenseNumber), "Enter your license number.");
            if (!model.Zones.Any(zone => zone.Id == input.Zone))
            {
                ModelState.AddModelError("Input.Zone",
                    model.Zones.Count == 0 ? "Zone selection is unavailable. Try again later." : "Select a zone from the list.");
            }
        }

        if (input.DateOfBirth > DateOnly.FromDateTime(DateTime.Today))
        {
            ModelState.AddModelError("Input.DateOfBirth", "Date of birth cannot be in the future.");
        }

        IActionResult RegistrationError() => Request.Headers["X-Daily-Form"] == "inline"
            ? InlineAccountError(model.Notice) : View("Register", model);

        if (!ModelState.IsValid || input.DateOfBirth is not DateOnly dateOfBirth)
        {
            return RegistrationError();
        }

        if (!database.IsConfigured)
        {
            model.Notice = "Registration is unavailable until SQL Server is configured.";
            return RegistrationError();
        }

        try
        {
            var account = new AccountRegistration(
                role, input.FirstName, input.MiddleName?.Trim(), input.LastName, input.Username, input.Password, input.Email,
                input.Phone, dateOfBirth, input.VehicleType, input.PlateNumber, input.LicenseNumber, input.Zone);
            var result = await database.RegisterAsync(account, cancellationToken);
            if (result == 0)
            {
                TempData["AccountNotice"] = "Account created. Log in with your username and password.";
                return AccountRedirect(nameof(Login));
            }

            ModelState.AddModelError(string.Empty, result switch
            {
                -1 => "Some registration details are invalid. Check the fields and try again.",
                -2 when role == "rider" => "The username, email, plate number or license number is already in use.",
                -2 => "The username or email is already in use.",
                _ => "Registration could not be completed. Try again later."
            });
        }
        catch (SqlException exception)
        {
            logger.LogWarning("Registration database request failed. SQL error {ErrorNumber}.", exception.Number);
            model.Notice = "Registration is temporarily unavailable. Try again later.";
        }

        return RegistrationError();
    }

    private async Task<IActionResult> SignInAsync(LoginInput credentials, bool admin, CancellationToken cancellationToken)
    {
        var model = new LoginViewModel
        {
            Credentials = credentials,
            IsAdminLogin = admin,
            BlacklistReason = HttpContext.Items[CustomerAccessCookieEvents.BlacklistWarning] as string
        };
        if (!admin)
        {
            ViewData["AlternateRegistration"] = await RegistrationViewAsync(new(), "customer", cancellationToken);
            if (credentials.AccountType is not ("customer" or "partner" or "rider"))
            {
                ModelState.AddModelError("Credentials.AccountType", "Select an account type.");
            }
        }

        IActionResult LoginError() => Request.Headers["X-Daily-Form"] == "inline"
            ? InlineAccountError(model.Notice) : View("Login", model);

        if (!ModelState.IsValid)
        {
            return LoginError();
        }

        if (!database.IsConfigured)
        {
            model.Notice = "Login is unavailable until SQL Server is configured.";
            return LoginError();
        }

        try
        {
            var account = await database.AuthenticateAsync(credentials.Username, credentials.Password, admin, cancellationToken);
            if (account is null || (!admin && account.Role != credentials.AccountType))
            {
                ModelState.AddModelError(string.Empty, admin ? "Wrong username or password." : "Check your account type, username, and password.");
                return LoginError();
            }

            var identity = new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, account.UserId.ToString(CultureInfo.InvariantCulture)),
                    new Claim(ClaimTypes.Name, credentials.Username),
                    new Claim(ClaimTypes.Role, account.IsBlacklisted ? CustomerAccessCookieEvents.RestrictedRole : account.Role)
                ],
                CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(new ClaimsPrincipal(identity));
            if (account.IsBlacklisted)
            {
                return AccountRedirect(nameof(Login));
            }
            if (account.Role == "customer")
            {
                return AccountRedirect("Home", "Customer");
            }

            return AccountRedirect("Dashboard", "Management", new { role = account.Role });

        }
        catch (SqlException exception)
        {
            logger.LogWarning("Login database request failed. SQL error {ErrorNumber}.", exception.Number);
            model.Notice = "Login is temporarily unavailable. Try again later.";
        }

        return LoginError();
    }

    private IActionResult InlineAccountError(string? notice) => UnprocessableEntity(new
    {
        error = notice ?? ModelState.Values.SelectMany(value => value.Errors)
            .Select(error => error.ErrorMessage).FirstOrDefault(message => !string.IsNullOrWhiteSpace(message))
            ?? "Check your entries and try again."
    });

    private IActionResult AccountRedirect(string action, string? controller = null, object? values = null) =>
        Request.Headers["X-Daily-Form"] == "inline"
            ? Json(new { redirect = Url.Action(action, controller, values) })
            : RedirectToAction(action, controller, values);

    private async Task<RegistrationViewModel> RegistrationViewAsync(
        RegistrationInput input, string role, CancellationToken cancellationToken)
    {
        IReadOnlyList<AccountZone> zones;
        string? hint = null;
        if (!database.IsConfigured)
        {
            zones = PreviewZones;
            hint = "Sample zones for this preview.";
        }
        else
        {
            try
            {
                zones = await database.GetZonesAsync(cancellationToken);
                if (zones.Count == 0)
                {
                    hint = "No delivery zones are available yet.";
                }
            }
            catch (SqlException exception)
            {
                logger.LogWarning("Zone lookup failed. SQL error {ErrorNumber}.", exception.Number);
                zones = [];
                hint = "Zones could not be loaded. Try again later.";
            }
        }

        return new RegistrationViewModel { Input = input, Role = role, Zones = zones, ZoneHint = hint };
    }

    private void RequireRiderField(string? value, string field, string message)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            ModelState.AddModelError($"Input.{field}", message);
        }
    }
}
