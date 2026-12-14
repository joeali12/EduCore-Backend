using System.Net;
using EduCore.Application.Abstractions;
using EduCore.Application.Abstractions.Providers;
using EduCore.Application.Abstractions.Services;
using EduCore.Domain.Common;
using EduCore.Infrastructure.Authentication;
using EduCore.Infrastructure.BackgroundJobs;
using EduCore.Infrastructure.CronJobs;
using EduCore.Infrastructure.Options;
using EduCore.Infrastructure.Persistence;
using EduCore.Infrastructure.Providers;
using EduCore.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using FileOptions = EduCore.Infrastructure.Options.FileOptions;

namespace EduCore.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddEduCoreInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AuthOptions>(configuration.GetSection(AuthOptions.SectionName));
        services.Configure<WebAuthnOptions>(configuration.GetSection(WebAuthnOptions.SectionName));
        services.AddWebAuthnFido2();
        services.Configure<PlatformOptions>(configuration.GetSection(PlatformOptions.SectionName));
        services.Configure<ProviderOptions>(configuration.GetSection(ProviderOptions.SectionName));
        services.Configure<AiServiceOptions>(configuration.GetSection(AiServiceOptions.SectionName));
        services.Configure<FileOptions>(configuration.GetSection(FileOptions.SectionName));
        services.Configure<RetentionOptions>(configuration.GetSection(RetentionOptions.SectionName));
        services.AddCronJobs();

        var connectionString = configuration[$"{PlatformOptions.SectionName}:ConnectionString"]
            ?? configuration.GetConnectionString("EduCore")
            ?? throw new InvalidOperationException(
                "No database connection string is configured. Set Platform:ConnectionString or ConnectionStrings:EduCore.");

        services.AddDbContext<EduCoreDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
            {
                npgsql.MigrationsHistoryTable("__ef_migrations_history", "platform");
                // Transaction retries are owned by EfUnitOfWork.ExecuteWithRetryAsync.
                // Installing EF's retrying execution strategy here makes every
                // service-initiated transaction throw: EF refuses to run inside a
                // user transaction when its own strategy owns the retry loop.
            }));

        services.AddScoped<ITenantContextAccessor, TenantContext>();
        services.AddScoped<ICurrentPrincipal>(sp => sp.GetRequiredService<ITenantContextAccessor>());
        services.AddScoped<IUnitOfWork, EfUnitOfWork>();
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<AccountRateLimiter>();
        services.AddSingleton<IPasswordService, PasswordService>();
        services.AddSingleton<IOpaqueTokenService, OpaqueTokenService>();
        services.AddSingleton<JwtAccessTokenService>();
        services.AddSingleton<PasswordPolicy>();
        services.AddScoped<IAuditWriter, AuditWriter>();
        services.AddScoped<IOutboxWriter, OutboxWriter>();
        services.AddScoped<IBackgroundJobQueue, BackgroundJobQueue>();

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<OwnerActAsService>();
        services.AddScoped<ITenantProvisioningService, TenantProvisioningService>();
        services.AddScoped<IStudentService, StudentService>();
        services.AddScoped<IGroupService, GroupService>();
        services.AddScoped<IGroupClassroomService, GroupClassroomService>();
        services.AddScoped<IAttendanceService, AttendanceService>();
        services.AddScoped<IExamService, ExamService>();
        services.AddScoped<IFinanceService, FinanceService>();
        services.AddScoped<IF6CollectService, F6CollectService>();
        services.AddScoped<ISubscriptionService, SubscriptionService>();
        services.AddScoped<IReportingService, ReportingService>();
        services.AddScoped<IAiService, AiService>();
        services.AddScoped<IFileService, FileService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IRetentionService, RetentionService>();
        services.AddScoped<IPlatformService, PlatformService>();
        services.AddScoped<AiQuotaService>();
        services.AddScoped<NumberSequence>();
        services.AddScoped<BackgroundJobProcessor>();
        services.AddScoped<PaymentReconciliationScheduler>();
        services.AddScoped<InvoicePaidAmountRepairScheduler>();
        services.AddScoped<OperationalCleanupScheduler>();
        services.AddScoped<OutboxPublisher>();
        services.AddSingleton<IOutboxTransport, LoggingOutboxTransport>();

        services.AddHttpClient("paymob", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
            client.DefaultRequestHeaders.Add("Accept", "application/json");
        });
        services.AddHttpClient("smsmisr", client => client.Timeout = TimeSpan.FromSeconds(30));
        services.AddHttpClient("whatsapp", client => client.Timeout = TimeSpan.FromSeconds(30));
        services.AddHttpClient("openai", client => client.Timeout = TimeSpan.FromSeconds(120));

        var aiServiceOptions = configuration.GetSection(AiServiceOptions.SectionName).Get<AiServiceOptions>() ?? new AiServiceOptions();
        services.AddHttpClient("ai-service", client =>
        {
            var baseUrl = string.IsNullOrWhiteSpace(aiServiceOptions.BaseUrl)
                ? "http://localhost:8000"
                : aiServiceOptions.BaseUrl.TrimEnd('/') + "/";
            client.BaseAddress = new Uri(baseUrl);
            client.Timeout = TimeSpan.FromSeconds(Math.Clamp(aiServiceOptions.TimeoutSeconds, 10, 300));
            client.DefaultRequestHeaders.Add("Accept", "application/json");
        });

        if (aiServiceOptions.Enabled &&
            !configuration.GetValue<bool>("Hosting:IsDevelopmentOverride") &&
            string.IsNullOrWhiteSpace(aiServiceOptions.InternalApiKey) &&
            !string.Equals(configuration["ASPNETCORE_ENVIRONMENT"], "Development", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(configuration["DOTNET_ENVIRONMENT"], "Development", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "AiService:Enabled is true but AiService:InternalApiKey is empty outside Development.");
        }

        AddProviders(services, configuration);
        return services;
    }

    private static void AddProviders(IServiceCollection services, IConfiguration configuration)
    {
        var providerOptions = configuration.GetSection(ProviderOptions.SectionName).Get<ProviderOptions>() ?? new ProviderOptions();
        var aiServiceOptions = configuration.GetSection(AiServiceOptions.SectionName).Get<AiServiceOptions>() ?? new AiServiceOptions();
        var mode = providerOptions.Mode.Trim().ToLowerInvariant();
        if (mode is not ("disabled" or "sandbox" or "live"))
        {
            throw new InvalidOperationException("Providers:Mode must be 'Disabled', 'Sandbox', or 'Live'.");
        }

        // DEMO 1: Http AI adapter registers without early-return so Paymob/SES/S3 stay available.
        var useHttpAi = aiServiceOptions.Enabled && !string.IsNullOrWhiteSpace(aiServiceOptions.BaseUrl);

        if (mode == "live")
        {
            var missing = new List<string>();
            if (!IsPaymobConfigured(providerOptions.Paymob)) missing.Add("Paymob");
            if (!IsSesConfigured(providerOptions.Ses)) missing.Add("Amazon SES");
            if (!IsSmsConfigured(providerOptions.SmsMisr)) missing.Add("SMS Misr");
            if (!IsWhatsAppConfigured(providerOptions.WhatsApp)) missing.Add("Meta WhatsApp");
            if (!IsS3Configured(providerOptions.S3)) missing.Add("Amazon S3");
            if (!IsOpenAiConfigured(providerOptions.OpenAi)) missing.Add("OpenAI");
            if (missing.Count > 0)
            {
                throw new InvalidOperationException(
                    $"Providers:Mode is Live but these providers are not fully configured: {string.Join(", ", missing)}. " +
                    "No startup was attempted with a live provider marked as configured when it is not.");
            }

            if (providerOptions.Paymob.Sandbox)
            {
                throw new InvalidOperationException(
                    "Providers:Mode is Live but Providers:Paymob:Sandbox is true. " +
                    "Set Sandbox to false only after the live Paymob account and callback configuration are approved.");
            }

            services.AddSingleton<IPaymentProvider, PaymobPaymentProvider>();
            services.AddSingleton<IEmailProvider, SesEmailProvider>();
            services.AddSingleton<ISmsProvider, SmsMisrProvider>();
            services.AddSingleton<IWhatsAppProvider, MetaWhatsAppProvider>();
            services.AddSingleton<IObjectStorage, S3ObjectStorage>();
            RegisterAiProvider(services, useHttpAi, preferOpenAi: true);
            return;
        }

        if (mode == "sandbox")
        {
            if (IsPaymobConfigured(providerOptions.Paymob))
            {
                if (!providerOptions.Paymob.Sandbox)
                {
                    throw new InvalidOperationException(
                        "Providers:Mode is Sandbox but Paymob:Sandbox is false. " +
                        "Refusing to register a live Paymob integration in Sandbox mode.");
                }

                services.AddSingleton<IPaymentProvider, PaymobPaymentProvider>();
            }
            else
            {
                // Sandbox without Paymob credentials uses the in-process fake.
                // It never opens sockets and cannot charge a card.
                services.AddSingleton<IPaymentProvider, FakePaymentProvider>();
            }

            services.AddSingleton<IEmailProvider, SandboxEmailProvider>();
            services.AddSingleton<ISmsProvider, SandboxSmsProvider>();
            services.AddSingleton<IWhatsAppProvider, SandboxWhatsAppProvider>();
            if (!string.IsNullOrWhiteSpace(providerOptions.S3.ServiceUrl) &&
                !string.IsNullOrWhiteSpace(providerOptions.S3.Bucket))
            {
                services.AddSingleton<IObjectStorage, S3ObjectStorage>();
            }
            else
            {
                services.AddSingleton<IObjectStorage, DisabledObjectStorage>();
            }
        }
        else
        {
            services.AddSingleton<IEmailProvider, DisabledEmailProvider>();
            services.AddSingleton<ISmsProvider, DisabledSmsProvider>();
            services.AddSingleton<IWhatsAppProvider, DisabledWhatsAppProvider>();
            services.AddSingleton<IObjectStorage, DisabledObjectStorage>();
        }

        if (mode == "disabled")
        {
            services.AddSingleton<IPaymentProvider, DisabledPaymentProvider>();
        }

        RegisterAiProvider(services, useHttpAi, preferOpenAi: false);
    }

    private static void RegisterAiProvider(IServiceCollection services, bool useHttpAi, bool preferOpenAi)
    {
        if (useHttpAi)
        {
            services.AddSingleton<IAiProvider, HttpAiProvider>();
            return;
        }

        if (preferOpenAi)
        {
            services.AddSingleton<IAiProvider, OpenAiProvider>();
            return;
        }

        services.AddSingleton<IAiProvider, DisabledAiProvider>();
    }

    private static bool IsPaymobConfigured(PaymobOptions options) =>
        !string.IsNullOrWhiteSpace(options.ApiKey) &&
        !string.IsNullOrWhiteSpace(options.SecretKey) &&
        options.PaymentMethodIntegrationIds.Length > 0 &&
        options.PaymentMethodIntegrationIds.All(id => id > 0) &&
        !string.IsNullOrWhiteSpace(options.HmacSecret) &&
        !string.IsNullOrWhiteSpace(options.PublicKey) &&
        IsHttpsUrl(options.BaseUrl) &&
        (string.IsNullOrWhiteSpace(options.RedirectionUrl) || IsHttpsUrl(options.RedirectionUrl)) &&
        IsHttpsUrl(options.NotificationUrl);

    private static bool IsHttpsUrl(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;

    private static bool IsSesConfigured(SesOptions options) => !string.IsNullOrWhiteSpace(options.FromAddress);

    private static bool IsSmsConfigured(SmsMisrOptions options) =>
        !string.IsNullOrWhiteSpace(options.Username) &&
        !string.IsNullOrWhiteSpace(options.Password) &&
        !string.IsNullOrWhiteSpace(options.Sender);

    private static bool IsWhatsAppConfigured(WhatsAppOptions options) =>
        !string.IsNullOrWhiteSpace(options.PhoneNumberId) &&
        !string.IsNullOrWhiteSpace(options.AccessToken);

    private static bool IsS3Configured(S3Options options) => !string.IsNullOrWhiteSpace(options.Bucket);

    private static bool IsOpenAiConfigured(OpenAiOptions options) =>
        !string.IsNullOrWhiteSpace(options.ApiKey) && !string.IsNullOrWhiteSpace(options.Model);

    public static ProviderReadiness DescribeProviders(ProviderOptions options)
    {
        var mode = options.Mode.Trim();
        return new ProviderReadiness(
            mode,
            new Dictionary<string, bool>(StringComparer.Ordinal)
            {
                ["Paymob"] = IsPaymobConfigured(options.Paymob),
                ["Amazon SES"] = IsSesConfigured(options.Ses),
                ["SMS Misr"] = IsSmsConfigured(options.SmsMisr),
                ["Meta WhatsApp"] = IsWhatsAppConfigured(options.WhatsApp),
                ["Amazon S3"] = IsS3Configured(options.S3),
                ["OpenAI"] = IsOpenAiConfigured(options.OpenAi)
            });
    }
}

public sealed record ProviderReadiness(string Mode, IReadOnlyDictionary<string, bool> Configured);

public sealed class DisabledPaymentProvider : IPaymentProvider
{
    public string Name => "Paymob (disabled)";
    public bool IsConfigured => false;

    public Task<PaymentCheckoutResult> CreateCheckoutAsync(PaymentCheckoutRequest request, CancellationToken cancellationToken) =>
        throw new ProviderNotConfiguredException("Paymob");

    public Task<PaymentWebhookResult> VerifyWebhookAsync(string rawBody, string? signature, CancellationToken cancellationToken) =>
        throw new ProviderNotConfiguredException("Paymob");

    public Task<ProviderPaymentStatus> GetStatusAsync(string providerOrderId, CancellationToken cancellationToken) =>
        throw new ProviderNotConfiguredException("Paymob");
}

public sealed class DisabledEmailProvider : IEmailProvider
{
    public string Name => "Amazon SES (disabled)";
    public bool IsConfigured => false;

    public Task<ProviderSendResult> SendAsync(string to, string subject, string htmlBody, string? textBody, CancellationToken cancellationToken) =>
        throw new ProviderNotConfiguredException("Amazon SES");
}

public sealed class DisabledSmsProvider : ISmsProvider
{
    public string Name => "SMS Misr (disabled)";
    public bool IsConfigured => false;

    public Task<ProviderSendResult> SendAsync(string to, string message, CancellationToken cancellationToken) =>
        throw new ProviderNotConfiguredException("SMS Misr");
}

public sealed class DisabledWhatsAppProvider : IWhatsAppProvider
{
    public string Name => "Meta WhatsApp (disabled)";
    public bool IsConfigured => false;

    public Task<ProviderSendResult> SendAsync(string to, string template, IReadOnlyDictionary<string, string> parameters, CancellationToken cancellationToken) =>
        throw new ProviderNotConfiguredException("Meta WhatsApp");
}

public sealed class DisabledObjectStorage : IObjectStorage
{
    public string Name => "Amazon S3 (disabled)";
    public bool IsConfigured => false;

    public Task<ObjectUploadTicket> CreateUploadUrlAsync(string objectKey, string contentType, TimeSpan lifetime, CancellationToken cancellationToken) =>
        throw new ProviderNotConfiguredException("Amazon S3");

    public Task<string> CreateDownloadUrlAsync(string objectKey, TimeSpan lifetime, CancellationToken cancellationToken) =>
        throw new ProviderNotConfiguredException("Amazon S3");

    public Task<ObjectMetadata?> GetMetadataAsync(string objectKey, CancellationToken cancellationToken) =>
        throw new ProviderNotConfiguredException("Amazon S3");

    public Task<ObjectMetadata> PutObjectAsync(string objectKey, string contentType, Stream content, CancellationToken cancellationToken) =>
        throw new ProviderNotConfiguredException("Amazon S3");

    public Task DeleteAsync(string objectKey, CancellationToken cancellationToken) =>
        throw new ProviderNotConfiguredException("Amazon S3");
}

public sealed class DisabledAiProvider : IAiProvider
{
    public string Name => "OpenAI (disabled)";
    public bool IsConfigured => false;

    public Task<AiExamResult> GenerateExamAsync(AiExamRequest request, CancellationToken cancellationToken) =>
        throw new ProviderNotConfiguredException("OpenAI");

    public Task<AiAskResult> AskAsync(AiAskRequest request, CancellationToken cancellationToken) =>
        throw new ProviderNotConfiguredException("OpenAI");
}
