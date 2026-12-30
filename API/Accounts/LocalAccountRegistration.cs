using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

internal static class LocalAccountRegistration
{
    public static void AddLocalAccounts(this IServiceCollection services)
    {
        services.AddSingleton<MongoAccountStore>();
        services.AddScoped<IUserStore<LocalUser>>(provider => provider.GetRequiredService<MongoAccountStore>());
        services.AddScoped<LocalAccountService>();
        services.AddSingleton<MongoDataProtectionRepository>();
        services.AddDataProtection().SetApplicationName("PrepperAPI");
        services.AddOptions<KeyManagementOptions>().Configure<MongoDataProtectionRepository>(
            (options, repository) => options.XmlRepository = repository);
        services.AddIdentityCore<LocalUser>(options =>
        {
            options.Password.RequiredLength = 12;
            options.Password.RequireDigit = false;
            options.Password.RequireLowercase = false;
            options.Password.RequireUppercase = false;
            options.Password.RequireNonAlphanumeric = false;
            options.User.AllowedUserNameCharacters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._";
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        }).AddSignInManager().AddClaimsPrincipalFactory<LocalAccountClaimsFactory>();
        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);
        var authentication = services.AddAuthentication("PrepperSession")
            .AddPolicyScheme("PrepperSession", null, options =>
                options.ForwardDefaultSelector = context =>
                    context.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                        ? IdentityConstants.BearerScheme : IdentityConstants.ApplicationScheme)
            .AddBearerToken(IdentityConstants.BearerScheme);
        authentication.AddIdentityCookies();
        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = "Prepper.Session";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.LoginPath = "/Account/Login";
            options.AccessDeniedPath = "/Account/Login";
            options.ExpireTimeSpan = TimeSpan.FromHours(8);
            options.Events.OnRedirectToLogin = context =>
            {
                if (context.Request.Path.StartsWithSegments("/api")) context.Response.StatusCode = 401;
                else context.Response.Redirect(context.RedirectUri);
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = context =>
            {
                if (context.Request.Path.StartsWithSegments("/api")) context.Response.StatusCode = 403;
                else context.Response.Redirect(context.RedirectUri);
                return Task.CompletedTask;
            };
        });
        services.AddScoped<IAuthorizationHandler, CurrentAccountHandler>();
        services.AddAuthorization(options =>
        {
            options.DefaultPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser().AddRequirements(new CurrentAccountRequirement()).Build();
            options.AddPolicy("StockMcp", policy => policy.AddAuthenticationSchemes(IdentityConstants.BearerScheme)
                .RequireAuthenticatedUser().AddRequirements(new CurrentAccountRequirement()));
            options.AddPolicy("ServerAdministrator", policy => policy.RequireAuthenticatedUser()
                .RequireRole("ServerAdministrator").AddRequirements(new CurrentAccountRequirement()));
        });
        services.AddRazorPages(options =>
        {
            options.Conventions.AuthorizeFolder("/Admin", "ServerAdministrator");
            options.Conventions.ConfigureFilter(new Microsoft.AspNetCore.Mvc.ResponseCacheAttribute
            {
                NoStore = true, Location = Microsoft.AspNetCore.Mvc.ResponseCacheLocation.None
            });
        });
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy("accounts", context => HttpMethods.IsGet(context.Request.Method)
                ? RateLimitPartition.GetNoLimiter("read:" + (context.Connection.RemoteIpAddress?.ToString() ?? "unknown"))
                : RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 10, Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0, AutoReplenishment = true
                    }));
        });
    }
}

internal sealed class LocalAccountClaimsFactory(UserManager<LocalUser> users, IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<LocalUser>(users, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(LocalUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        if (user.Id == LocalUser.AdministratorId && user.IsServerAdministrator)
            identity.AddClaim(new Claim(ClaimTypes.Role, "ServerAdministrator"));
        return identity;
    }
}

internal sealed class CurrentAccountRequirement : IAuthorizationRequirement { }
internal sealed class CurrentAccountHandler(UserManager<LocalUser> users) : AuthorizationHandler<CurrentAccountRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, CurrentAccountRequirement requirement)
    {
        var user = await users.GetUserAsync(context.User);
        var stamp = context.User.FindFirstValue(users.Options.ClaimsIdentity.SecurityStampClaimType);
        if (user is not null && stamp is not null && stamp == user.SecurityStamp)
            context.Succeed(requirement);
    }
}


