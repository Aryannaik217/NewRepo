using Intern_Management.Data;           // DapperContext
using Intern_Managment.Data;            // IUserRepository, UserRepository
using Intern_Managment.Services;        // IEncryptedRouteService, EncryptedRouteService
using Intern_Managment.Helpers;         // ShortUrlEncryptor
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

var builder = WebApplication.CreateBuilder(args);

// ================== SERVICES ==================

// MVC
builder.Services.AddControllersWithViews();

// Dapper context
builder.Services.AddSingleton<DapperContext>();

// User repository (Dapper)
builder.Services.AddScoped<IUserRepository, UserRepository>();

// Load & configure ShortUrlEncryptor BEFORE any service that might use it
var shortKey = builder.Configuration["ShortUrl:Key"];
if (string.IsNullOrWhiteSpace(shortKey))
    throw new Exception("ShortUrl:Key missing from configuration (appsettings or environment).");
ShortUrlEncryptor.Configure(shortKey);

// Encrypted route service (short encrypted-looking URLs)
// uses ShortUrlEncryptor.DeterministicToken in ctor, so encryptor must be configured already
builder.Services.AddSingleton<IEncryptedRouteService, EncryptedRouteService>();

// Cookie Authentication
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/Login";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = false;          // do NOT auto-extend cookie lifetime
        options.Cookie.IsEssential = true;
        options.Cookie.HttpOnly = true;
    });

builder.Services.AddAuthorization();

// Session
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(8);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

var app = builder.Build();

// ================== MIDDLEWARE PIPELINE ==================

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseSession();
app.UseAuthentication();

// If user has auth cookie but session is empty, force logout & go to login
app.Use(async (context, next) =>
{
    if (context.User?.Identity?.IsAuthenticated == true)
    {
        // We use "AvailableRoles" as marker that the session is valid
        var hasRoles = !string.IsNullOrEmpty(context.Session.GetString("AvailableRoles"));

        if (!hasRoles)
        {
            // Session expired (e.g. app restart/ browser closed) ? sign out + redirect to login
            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            context.Response.Redirect("/Account/Login");
            return;
        }
    }

    await next();
});

app.UseAuthorization();

// ================== SHORT LINK ROUTE ==================
// Single route that handles /s/{token} and lets ShortController resolve+redirect.
// This is safer than exposing tokens at the app root.
app.MapControllerRoute(
    name: "short",
    pattern: "s/{token}",
    defaults: new { controller = "Short", action = "RedirectTo" }
);

// ================== DEFAULT ROUTE (START AT LOGIN) ==================

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Login}/{id?}");

app.Run();
