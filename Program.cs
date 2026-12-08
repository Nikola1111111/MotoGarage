using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MotoGarage.Data;
using MotoGarage.Services;

var setupAdmin = args is ["--setup-admin"];
var builder = WebApplication.CreateBuilder(setupAdmin ? [] : args);
var connection = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default is required.");
builder.Services.AddDbContext<AppDb>(options => options.UseSqlServer(connection));
builder.Services.AddIdentity<IdentityUser, IdentityRole>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 12;
    options.Password.RequireDigit = false;
    options.Password.RequireLowercase = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;
    options.Lockout.MaxFailedAccessAttempts = 5;
}).AddEntityFrameworkStores<AppDb>().AddDefaultTokenProviders().AddPasswordValidator<GaragePasswordValidator>();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/Denied";
});
builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddScoped<ICatalogService, CatalogService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<MaintenanceService>();
builder.Services.AddScoped<IMaintenanceService>(services => services.GetRequiredService<MaintenanceService>());
builder.Services.AddScoped<IWorkshopSchedule>(services => services.GetRequiredService<MaintenanceService>());

var app = builder.Build();
app.UseExceptionHandler("/Error/500");
app.UseStatusCodePagesWithReExecute("/Error/{0}");
if (!app.Environment.IsDevelopment())
    app.UseHsts();
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute("areas", "{area:exists}/{controller=Guides}/{action=Index}/{id?}");
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");

using (var scope = app.Services.CreateScope())
{
    var database = scope.ServiceProvider.GetRequiredService<AppDb>();
    await database.Database.EnsureCreatedAsync();
    await BookingSchema.UpgradeAsync(database);
    if (setupAdmin)
    {
        await IdentitySeed.EnsureRolesAsync(scope.ServiceProvider);
        Environment.ExitCode = await AdminConsole.RunAsync(scope.ServiceProvider);
        return;
    }
    await IdentitySeed.RunAsync(scope.ServiceProvider, app.Configuration);
}
if (app.Environment.IsDevelopment() && app.Configuration["MotoGarage:OpenBrowser"] == "1")
{
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("http://localhost:5000")
            {
                UseShellExecute = true
            });
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            app.Logger.LogWarning("Open http://localhost:5000 in your browser.");
        }
    });
}
await app.RunAsync();

public partial class Program { }
