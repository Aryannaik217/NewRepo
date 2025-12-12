using Intern_Management.Data;           // DapperContext
using Intern_Managment.Data;            // IUserRepository, UserRepository
using Intern_Managment.Services;        // IEncryptedRouteService, EncryptedRouteService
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

// Encrypted route service (short encrypted-looking URLs)
builder.Services.AddSingleton<IEncryptedRouteService, EncryptedRouteService>();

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

// ================== ENCRYPTED TOKEN ROUTES ==================

using (var scope = app.Services.CreateScope())
{
    var encryptedRouteService = scope.ServiceProvider.GetRequiredService<IEncryptedRouteService>();

    foreach (var route in encryptedRouteService.GetAllRoutes())
    {
        // e.g. token "Xyrn7tAb6k" -> Dashboard/Admin
        app.MapControllerRoute(
            name: $"enc-{route.Controller}-{route.Action}",
            pattern: route.Token, // URL piece, e.g. "Xyrn7tAb6k"
            defaults: new { controller = route.Controller, action = route.Action });
    }
}

// ================== DEFAULT ROUTE (START AT LOGIN) ==================

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Login}/{id?}");

app.Run();
