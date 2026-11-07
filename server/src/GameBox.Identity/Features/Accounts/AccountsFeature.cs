using FluentValidation;
using GameBox.Identity.Features.Accounts.Dtos;
using GameBox.Identity.Features.Accounts.Entities;
using GameBox.Identity.Features.Accounts.Services;
using GameBox.Identity.Features.Accounts.Validators;
using GameBox.Identity.Shared.Persistence;
using Microsoft.AspNetCore.Identity;

namespace GameBox.Identity.Features.Accounts;

public static class AccountsFeature
{
    public static IServiceCollection AddAccountsFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<NickPolicy>();
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<IAccountSettingsService, AccountSettingsService>();
        services.AddSingleton<IValidator<ChangeNickRequest>, ChangeNickRequestValidator>();
        services.AddSingleton<IValidator<ChangePasswordRequest>, ChangePasswordRequestValidator>();
        services.AddSingleton<IValidator<RegisterRequest>, RegisterRequestValidator>();
        services.AddSingleton<IValidator<LoginRequest>, LoginRequestValidator>();
        services.AddSingleton<IValidator<ForgotPasswordRequest>, ForgotPasswordRequestValidator>();
        services.AddSingleton<IValidator<ResetPasswordRequest>, ResetPasswordRequestValidator>();
        services.AddSingleton<IValidator<ExternalRegisterRequest>, ExternalRegisterRequestValidator>();
        services.AddSingleton<IValidator<DeleteAccountRequest>, DeleteAccountRequestValidator>();

        services.AddIdentity<ApplicationUser, IdentityRole>(o =>
            {
                // политика пароля (ТЗ 5): от 8 символов, заглавная, строчная, цифра, спецсимвол; не длиннее 128
                o.Password.RequiredLength = 8;
                o.Password.RequireUppercase = true;
                o.Password.RequireLowercase = true;
                o.Password.RequireDigit = true;
                o.Password.RequireNonAlphanumeric = true;
                o.Password.RequiredUniqueChars = 1;
                // защита входа: блокировка после серии неудачных попыток
                o.Lockout.MaxFailedAccessAttempts = 5;
                o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                o.Lockout.AllowedForNewUsers = true;
                o.SignIn.RequireConfirmedEmail = true;
                o.User.RequireUniqueEmail = true;
                // сбросы и подтверждения — одноразовые ссылки с ограниченным сроком
                o.Tokens.PasswordResetTokenProvider = TokenOptions.DefaultProvider;
                o.ClaimsIdentity.UserIdClaimType = OpenIddict.Abstractions.OpenIddictConstants.Claims.Subject;
                o.ClaimsIdentity.UserNameClaimType = OpenIddict.Abstractions.OpenIddictConstants.Claims.Name;
            })
            .AddEntityFrameworkStores<IdentityDb>()
            .AddDefaultTokenProviders()
            .AddErrorDescriber<RussianIdentityErrorDescriber>()
            .AddPasswordValidator<MaxLengthPasswordValidator>();
        services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromHours(2));
        // после сброса пароля или удаления аккаунта cookie входа перестаёт действовать в течение минуты
        services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));
        services.ConfigureApplicationCookie(o =>
        {
            o.LoginPath = "/Account/Login";
            o.LogoutPath = "/Account/Logout";
            o.AccessDeniedPath = "/Account/Login";
            o.Cookie.Name = "gamebox.identity";
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Lax;
            o.ExpireTimeSpan = TimeSpan.FromDays(14);
            o.SlidingExpiration = true;
        });

        var google = configuration.GetSection("Authentication:Google");
        if (!string.IsNullOrEmpty(google["ClientId"]) && !string.IsNullOrEmpty(google["ClientSecret"]))
        {
            services.AddAuthentication().AddGoogle(o =>
            {
                o.ClientId = google["ClientId"]!;
                o.ClientSecret = google["ClientSecret"]!;
                o.SignInScheme = IdentityConstants.ExternalScheme;
            });
        }
        return services;
    }

    /// <summary>Вход через Google включён (заданы ключи).</summary>
    public static bool GoogleEnabled(IConfiguration configuration) =>
        !string.IsNullOrEmpty(configuration["Authentication:Google:ClientId"]) && !string.IsNullOrEmpty(configuration["Authentication:Google:ClientSecret"]);
}
