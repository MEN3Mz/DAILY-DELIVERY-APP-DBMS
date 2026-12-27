using System.Security.Claims;
using Frontend.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Data.SqlClient;

namespace Frontend.Controllers;

public sealed class CustomerAccessCookieEvents(AccountDatabase database, ILogger<CustomerAccessCookieEvents> logger)
    : CookieAuthenticationEvents
{
    internal const string RestrictedRole = "blacklisted-customer";
    internal static readonly object BlacklistWarning = new();

    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var principal = context.Principal;
        if (principal is null) return;
        var restricted = principal.IsInRole(RestrictedRole);
        if (!restricted && !principal.IsInRole("customer")) return;

        try
        {
            var access = int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var customerId)
                ? await database.GetCustomerAccessAsync(customerId, context.HttpContext.RequestAborted)
                : null;
            if (access is { Status: "Blacklisted" })
            {
                context.HttpContext.Items[BlacklistWarning] = access.Reason ?? "";
                if (!restricted)
                {
                    var identity = (ClaimsIdentity)principal.Identity!;
                    var claims = identity.Claims.Where(claim => claim.Type != identity.RoleClaimType)
                        .Append(new Claim(identity.RoleClaimType, RestrictedRole));
                    context.ReplacePrincipal(new ClaimsPrincipal(new ClaimsIdentity(
                        claims, identity.AuthenticationType, identity.NameClaimType, identity.RoleClaimType)));
                    context.ShouldRenew = true;
                }
                return;
            }

            if (restricted || access?.Status != "Active")
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(context.Scheme.Name);
            }
        }
        catch (SqlException exception)
        {
            context.RejectPrincipal();
            logger.LogWarning("Customer access check failed. SQL error {ErrorNumber}.", exception.Number);
        }
    }
}
