using Frontend.Data;
using Frontend.Controllers;
using Microsoft.AspNetCore.Authentication.Cookies;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRouting(options => options.LowercaseUrls = true);
builder.Services.AddControllersWithViews();
builder.Services.AddScoped<AccountDatabase>();
builder.Services.AddScoped<CustomerDatabase>();
builder.Services.AddScoped<CustomerAddressDatabase>();
builder.Services.AddScoped<CustomerPortalDatabase>();
builder.Services.AddScoped<ManagementDatabase>();
builder.Services.AddScoped<CheckoutDatabase>();
builder.Services.AddScoped<CustomerAccessCookieEvents>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/login";
        options.EventsType = typeof(CustomerAccessCookieEvents);
    });

var app = builder.Build();

app.UseStaticFiles();
app.UseAuthentication();
app.Use(async (context, next) =>
{
    if (context.Items.ContainsKey(CustomerAccessCookieEvents.BlacklistWarning) && context.Request.Path != "/login")
    {
        context.Response.Redirect($"{context.Request.PathBase}/login");
        return;
    }
    await next(context);
});
app.UseAuthorization();
app.MapGet("/", (HttpContext context) => Results.Redirect($"{context.Request.PathBase}/login"));
app.MapControllers();

app.Run();
