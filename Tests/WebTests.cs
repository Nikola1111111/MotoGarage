using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MotoGarage.Data;
using MotoGarage.Domain;
using Xunit;

namespace MotoGarage.Tests;

public sealed class WebTests(WebTests.Factory factory) : IClassFixture<WebTests.Factory>
{
    public sealed class Factory : WebApplicationFactory<Program>
    {
        private readonly SqliteConnection connection = new("Data Source=:memory:");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            connection.Open();
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<AppDb>();
                services.AddScoped(_ => new AppDb(new DbContextOptionsBuilder<AppDb>().UseSqlite(connection).Options));
            });
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
                connection.Dispose();
        }
    }

    private HttpClient Client() => factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,
        BaseAddress = new Uri("https://localhost")
    });

    [Theory]
    [InlineData("/")]
    [InlineData("/Home/About")]
    [InlineData("/Catalog")]
    [InlineData("/Catalog?query=%D0%BC%D0%B0%D1%81%D0%BB%D0%BE&categoryId=2&level=Intermediate")]
    [InlineData("/Catalog/Details/1")]
    [InlineData("/Catalog/Categories")]
    [InlineData("/Catalog/Workshops")]
    [InlineData("/Account/Login")]
    [InlineData("/Account/Register")]
    public async Task PublicPagesRender(string path)
    {
        using var client = Client();
        var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("MotoGarage", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ErrorPagesUseExpectedStatusAndLayout()
    {
        using var client = Client();
        var missing = await client.GetAsync("/Catalog/Details/999");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Contains("404", await missing.Content.ReadAsStringAsync());
        var server = await client.GetAsync("/Error/500");
        Assert.Equal(HttpStatusCode.InternalServerError, server.StatusCode);
        Assert.Contains("500", await server.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ReviewContentIsHtmlEncoded()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDb>();
        var reviewer = new IdentityUser { Id = "reviewer" };
        db.Users.Add(reviewer);
        db.Reviews.Add(new Review { UserId = reviewer.Id, GuideId = 1, Rating = 5, Comment = "<script>alert(1)</script><br />" });
        await db.SaveChangesAsync();
        using var client = Client();
        var body = await client.GetStringAsync("/Catalog/Details/1");
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;&lt;br /&gt;", body);
        Assert.DoesNotContain("<script>alert(1)", body);
    }

    [Fact]
    public async Task ProtectedRoutesRejectAnonymousAccessAndMissingCsrf()
    {
        using var client = Client();
        var admin = await client.GetAsync("/Admin/Guides");
        Assert.Equal(HttpStatusCode.Redirect, admin.StatusCode);
        Assert.StartsWith("/Account/Login", admin.Headers.Location!.PathAndQuery);
        var post = await client.PostAsync("/Account/Register", new FormUrlEncodedContent([]));
        Assert.Equal(HttpStatusCode.BadRequest, post.StatusCode);
    }

    [Fact]
    public async Task UserRegistrationAssignsRoleAndBlocksAdminArea()
    {
        using var client = Client();
        var page = await client.GetStringAsync("/Account/Register");
        var token = Token(page);
        var registration = await client.PostAsync("/Account/Register", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["Email"] = "student@example.test",
                ["Password"] = "studentpass123",
                ["__RequestVerificationToken"] = token
            }));
        Assert.Equal(HttpStatusCode.Redirect, registration.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Maintenance")).StatusCode);
        var admin = await client.GetAsync("/Admin/Guides");
        Assert.Equal(HttpStatusCode.Redirect, admin.StatusCode);
        Assert.StartsWith("/Account/Denied", admin.Headers.Location!.PathAndQuery);
    }

    [Fact]
    public async Task AdministratorCanOpenAreaAndCreateGuide()
    {
        const string email = "test-admin@example.test";
        const string password = "TestAdmin12345!";
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var provisioned = await IdentitySeed.ProvisionAdministratorAsync(scope.ServiceProvider, email, password);
            Assert.True(provisioned.Succeeded);

            var existing = new IdentityUser { Email = "existing-admin-candidate@example.test", UserName = "existing-admin-candidate@example.test" };
            Assert.True((await users.CreateAsync(existing, password)).Succeeded);
            Assert.False((await IdentitySeed.ProvisionAdministratorAsync(
                scope.ServiceProvider, existing.Email, "WrongPassword123")).Succeeded);
            Assert.False(await users.IsInRoleAsync(existing, IdentitySeed.Administrator));
        }

        using var client = Client();
        var login = await client.GetStringAsync("/Account/Login");
        var signIn = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["Email"] = email, ["Password"] = password,
                ["__RequestVerificationToken"] = Token(login)
            }));
        Assert.Equal(HttpStatusCode.Redirect, signIn.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Admin/Guides")).StatusCode);
        var editor = await client.GetStringAsync("/Admin/Guides/Edit");
        var saved = await client.PostAsync("/Admin/Guides/Edit", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["Title"] = "Admin Test Guide", ["Description"] = "Sample description",
                ["Minutes"] = "20", ["Cost"] = "0", ["Level"] = "1",
                ["CategoryId"] = "1", ["WorkshopId"] = "1",
                ["__RequestVerificationToken"] = Token(editor)
            }));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Contains("Admin Test Guide", await client.GetStringAsync("/Catalog?query=Admin+Test+Guide"));
    }

    [Fact]
    public async Task CustomerRequestsDateAndOnlyAdminCanScheduleAndComplete()
    {
        const string customerEmail = "booking-customer@example.test";
        const string adminEmail = "booking-admin@example.test";
        const string password = "bookingtest123";
        string customerId;
        using (var scope = factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var customer = new IdentityUser { Email = customerEmail, UserName = customerEmail };
            var admin = new IdentityUser { Email = adminEmail, UserName = adminEmail };
            Assert.True((await users.CreateAsync(customer, password)).Succeeded);
            Assert.True((await users.AddToRoleAsync(customer, IdentitySeed.User)).Succeeded);
            Assert.True((await users.CreateAsync(admin, password)).Succeeded);
            Assert.True((await users.AddToRoleAsync(admin, IdentitySeed.Administrator)).Succeeded);
            customerId = customer.Id;
        }

        using var customerClient = Client();
        await LoginAsync(customerClient, customerEmail, password);
        var date = DateTime.UtcNow.AddDays(7).ToString("yyyy-MM-dd");
        var requestPath = "/Maintenance/Request/1";
        var bookingForm = await customerClient.GetStringAsync(requestPath);
        var submitted = await customerClient.PostAsync(requestPath, new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["preferredDate"] = date, ["motorcycle"] = "Suzuki RM-Z 450", ["status"] = "Completed",
                ["__RequestVerificationToken"] = Token(bookingForm)
            }));
        Assert.Equal(HttpStatusCode.Redirect, submitted.StatusCode);
        var pending = WebUtility.HtmlDecode(await customerClient.GetStringAsync("/Maintenance"));
        Assert.Contains("Чака потвърждение", pending);
        Assert.Contains("Suzuki RM-Z 450", pending);
        Assert.DoesNotContain("Потвърден час:", pending);

        var edit = $"/Admin/Bookings/Edit/1?userId={customerId}";
        var forbidden = await customerClient.PostAsync(edit, new FormUrlEncodedContent(
            new Dictionary<string, string> { ["__RequestVerificationToken"] = Token(bookingForm), ["Status"] = "Completed" }));
        Assert.Equal(HttpStatusCode.Redirect, forbidden.StatusCode);
        Assert.StartsWith("/Account/Denied", forbidden.Headers.Location!.PathAndQuery);

        using var adminClient = Client();
        await LoginAsync(adminClient, adminEmail, password);
        Assert.Contains(customerEmail, WebUtility.HtmlDecode(await adminClient.GetStringAsync("/Admin/Bookings")));
        foreach (var status in new[] { "Planned", "InProgress", "Completed" })
        {
            var form = await adminClient.GetStringAsync(edit);
            var result = await adminClient.PostAsync(edit, new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Status"] = status, ["ScheduledAt"] = date + "T10:00",
                ["__RequestVerificationToken"] = Token(form)
            }));
            Assert.Equal(HttpStatusCode.Redirect, result.StatusCode);
        }
        var completed = WebUtility.HtmlDecode(await customerClient.GetStringAsync("/Maintenance"));
        Assert.Contains("Завършена", completed);
        Assert.Contains("10:00", completed);
        Assert.Contains("Оцени обслужването", completed);
    }

    private static async Task LoginAsync(HttpClient client, string email, string password)
    {
        var form = await client.GetStringAsync("/Account/Login");
        var response = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = email, ["Password"] = password, ["__RequestVerificationToken"] = Token(form)
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    [Fact]
    public async Task InvalidRegistrationPasswordDisplaysThePolicy()
    {
        using var client = Client();
        var page = await client.GetStringAsync("/Account/Register");
        Assert.DoesNotContain("pattern=", page);
        var response = await client.PostAsync("/Account/Register", new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["Email"] = "invalid@example.test", ["Password"] = "123456789012",
                ["__RequestVerificationToken"] = Token(page)
            }));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("Паролата трябва да е от 12 до 128 знака", html);
    }

    private static string Token(string html)
    {
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        Assert.NotEmpty(token);
        return token;
    }
}
