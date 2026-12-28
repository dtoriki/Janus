using System.Net;
using System.Text;
using Janus.Budget.Data.DependencyInjection;
using Janus.Quotes.DependencyInjection;
using Janus.Quotes.Worker.Sources;
using Janus.Quotes.Worker.Updates;
using Janus.ServiceDefaults;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Janus.Quotes.Worker;

/// <summary>
/// Настраивает службы приложения, которое узнаёт цены бумаг. По HTTP доступны только проверки состояния.
/// </summary>
/// <exception cref="ArgumentNullException"/>
/// <exception cref="InvalidOperationException"/>
public sealed class AppStartup
{
    private const string UPDATER_CHECK_NAME = "quote-updater";

    private readonly IConfiguration _configuration;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="AppStartup"/>.
    /// </summary>
    /// <param name="configuration">Конфигурация приложения.</param>
    /// <exception cref="ArgumentNullException">Выбрасывается, если <paramref name="configuration"/> равна <see langword="null"/>.</exception>
    public AppStartup(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        _configuration = configuration;
    }

    /// <summary>
    /// Регистрирует службы приложения в DI-контейнере.
    /// </summary>
    /// <param name="services">Коллекция служб.</param>
    /// <exception cref="ArgumentNullException">Выбрасывается, если <paramref name="services"/> равна <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">Выбрасывается, если отсутствуют параметры подключения к базе или к хранилищу цен.</exception>
    public void ConfigureServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        // Банк России отвечает в кодировке windows-1251, без этого .NET её не знает.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        services.TryAddSingleton(TimeProvider.System);
        services.AddJanusBudgetData(_configuration);
        services.AddJanusQuotes(_configuration);

        services
            .AddOptions<QuoteUpdateOptions>()
            .Bind(_configuration.GetSection(QuoteUpdateOptions.SECTION_NAME))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<QuoteUpdateOptions>, QuoteUpdateOptionsValidator>();

        ConfigureClient(services.AddHttpClient<ExchangeClient>(), options => options.ExchangeAddress);
        ConfigureClient(services.AddHttpClient<RatesClient>(), options => options.RatesAddress);

        services.AddScoped<SecurityDirectory>();
        services.AddScoped<PriceHistory>();
        services.AddSingleton<QuoteUpdater>();
        services.AddHostedService(provider => provider.GetRequiredService<QuoteUpdater>());
        services.AddHostedService<PriceHistoryUpdater>();

        services.AddDefaultServices(_configuration);
        services.AddHealthChecks().AddCheck<QuoteUpdaterHealthCheck>(UPDATER_CHECK_NAME);
    }

    /// <summary>
    /// Настраивает конвейер обработки запросов.
    /// </summary>
    /// <param name="application">Построитель конвейера приложения.</param>
    /// <exception cref="ArgumentNullException">Выбрасывается, если <paramref name="application"/> равен <see langword="null"/>.</exception>
    public void Configure(IApplicationBuilder application)
    {
        ArgumentNullException.ThrowIfNull(application);

        application.UseRouting();
        application.UseEndpoints(endpoints => endpoints.MapDefaultEndpoints());
    }

    private static void ConfigureClient(IHttpClientBuilder builder, Func<QuoteUpdateOptions, Uri?> getAddress)
    {
        builder
            .ConfigureHttpClient((provider, client) =>
            {
                QuoteUpdateOptions options = provider.GetRequiredService<IOptions<QuoteUpdateOptions>>().Value;
                client.BaseAddress = getAddress(options);
                client.Timeout = options.RequestTimeout;
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler() { AutomaticDecompression = DecompressionMethods.All });
    }
}
