using ApexPost.Admin.Components;
using ApexPost.Admin.Services;
using ApexPost.Observability;
using Microsoft.AspNetCore.Authentication.Cookies;

// Week 6 Part B: ApexPost Admin. A frontend only: every read and write goes through ApexPost.Api with the signed-in
// admin's JWT. See ADMIN-PANEL.md for the design decisions.
var builder = WebApplication.CreateBuilder(args);

// Same structured logging and tracing as the API, so one trace shows Admin -> API -> SQL.
builder.AddApexPostObservability("ApexPost.Admin");

var apiBaseUrl = builder.Configuration["ApexPostApi:BaseUrl"];
if (!Uri.TryCreate(apiBaseUrl, UriKind.Absolute, out var apiBaseAddress))
{
    throw new InvalidOperationException("Configure ApexPostApi:BaseUrl, for example https://localhost:7301/.");
}

builder.Services.AddRazorComponents().AddInteractiveServerComponents();

// Week 6 A3 (SECURITY-FINDINGS.md, B-16): the antiforgery cookie is only ever sent over HTTPS.
builder.Services.AddAntiforgery(options =>
{
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.HttpOnly = true;
});
builder.Services.AddCascadingAuthenticationState();

// The admin's session is an encrypted, HttpOnly cookie that holds the API token. The cookie ends when the token
// ends (no sliding renewal), so the panel never keeps a session the API would reject.
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/account/login";
        options.LogoutPath = "/account/logout";
        options.AccessDeniedPath = "/account/access-denied";
        options.Cookie.Name = "ApexPost.Admin";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
        options.SlidingExpiration = false;
    });
builder.Services.AddAuthorization();

builder.Services.AddHttpClient(AdminApi.HttpClientName, client =>
{
    client.BaseAddress = apiBaseAddress.AbsoluteUri.EndsWith('/') ? apiBaseAddress : new Uri(apiBaseAddress.AbsoluteUri + "/");
    client.Timeout = TimeSpan.FromSeconds(30);
});
builder.Services.AddScoped<AdminApi>();
builder.Services.AddScoped<AuthApiClient>();

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseApexPostRequestLogging();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseMiddleware<AdminSecurityHeadersMiddleware>();
app.UseAuthentication();
app.UseMiddleware<UserLogContextMiddleware>();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

await app.RunAsync();
