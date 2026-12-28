using System.Net;
using System.Text;
using Dtoriki.Testing;
using Janus.Budget.Contracts;
using Janus.Budget.Data;
using Janus.Budget.Data.Entities;
using Janus.Quotes.Worker.Sources;
using Janus.Quotes.Worker.Updates;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Janus.Quotes.Worker.Tests;

/*
 * Службы приложения с базой SQLite в памяти. Биржа и Банк России заменены: ответ выбирается по части адреса.
 * На остальные адреса приходит ошибка 503, как от недоступного сервера.
 */
internal sealed class WorkerFixture : HttpMessageHandler
{
    public const string EMPTY_HISTORY = """{"history":{"columns":[],"data":[]}}""";

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ServiceProvider _provider;

    // Ответы проверяются по порядку. Он отдаётся только первой странице истории, дальше страницы пусты.
    public List<(string AddressPart, string Content)> Answers { get; } = [];

    public List<string> Requests { get; } = [];

    public ManualTimeProvider Time { get; } = new();

    public FakeQuoteStore Store { get; } = new();

    public QuoteUpdateOptions Options { get; } = new()
    {
        ExchangeAddress = new Uri("https://exchange.test/iss/"),
        RatesAddress = new Uri("https://rates.test/scripts/"),
        Boards = [new ExchangeBoard() { Market = "shares", Code = "TQBR" }, new ExchangeBoard() { Market = "bonds", Code = "TQCB" }],
        HistoryBoards = ["TQBR", "TQTF", "TQCB"],
    };

    public ExchangeClient Exchange => new(new HttpClient(this, disposeHandler: false) { BaseAddress = Options.ExchangeAddress });

    public RatesClient Rates => new(new HttpClient(this, disposeHandler: false) { BaseAddress = Options.RatesAddress });

    public WorkerFixture()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        _connection.Open();

        ServiceCollection services = new();
        services.AddDbContext<JanusBudgetContext>(options => options.UseSqlite(_connection));
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(Options));
        services.AddSingleton<TimeProvider>(Time);
        services.AddTransient(_ => Exchange);
        services.AddTransient(_ => Rates);
        services.AddScoped<SecurityDirectory>();
        services.AddScoped<PriceHistory>();
        _provider = services.BuildServiceProvider();

        Execute(context => context.Database.EnsureCreated());
    }

    public QuoteUpdater CreateUpdater()
    {
        return new QuoteUpdater(
            _provider.GetRequiredService<IServiceScopeFactory>(),
            Store,
            _provider.GetRequiredService<IOptions<QuoteUpdateOptions>>(),
            Time,
            NullLogger<QuoteUpdater>.Instance);
    }

    public PriceHistoryUpdater CreateHistoryUpdater()
    {
        return new PriceHistoryUpdater(
            _provider.GetRequiredService<IServiceScopeFactory>(),
            _provider.GetRequiredService<IOptions<QuoteUpdateOptions>>(),
            Time,
            NullLogger<PriceHistoryUpdater>.Instance);
    }

    public T Execute<T>(Func<JanusBudgetContext, T> action)
    {
        using IServiceScope scope = _provider.CreateScope();

        return action(scope.ServiceProvider.GetRequiredService<JanusBudgetContext>());
    }

    // Добавляет бумагу и сделки с ней. Отрицательное количество — продажа.
    public Guid AddTrades(string code, SecurityKind kind, params (string Date, int Quantity)[] trades)
    {
        return Execute(context =>
        {
            SecurityEntity? security = context.Securities.FirstOrDefault(security => security.Code == code);
            if (security is null)
            {
                security = new SecurityEntity() { Id = Guid.NewGuid(), Code = code, Kind = kind, Name = code, FullName = code };
                context.Securities.Add(security);
            }

            AccountEntity account = new() { Id = Guid.NewGuid(), UserId = Guid.NewGuid(), Name = "Брокерский" };
            context.Accounts.Add(account);
            context.BrokerageAccounts.Add(new BrokerageAccountEntity() { Id = account.Id });
            context.Trades.AddRange(trades.Select(trade => new TradeEntity()
            {
                Id = Guid.CreateVersion7(),
                AccountId = account.Id,
                SecurityId = security.Id,
                Date = DateOnly.Parse(trade.Date, System.Globalization.CultureInfo.InvariantCulture),
                Kind = trade.Quantity > 0 ? TradeKind.Buy : TradeKind.Sell,
                Quantity = Math.Abs(trade.Quantity),
                Amount = 1m,
            }));
            context.SaveChanges();

            return security.Id;
        });
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string address = request.RequestUri!.PathAndQuery;
        Requests.Add(address);

        if (address.Contains("&start=") && !address.EndsWith("&start=0", StringComparison.Ordinal))
        {
            return Task.FromResult(CreateResponse(EMPTY_HISTORY));
        }

        string? content = Answers.FirstOrDefault(answer => address.Contains(answer.AddressPart, StringComparison.Ordinal)).Content;

        return Task.FromResult(content is null ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) : CreateResponse(content));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _provider.Dispose();
            _connection.Dispose();
        }

        base.Dispose(disposing);
    }

    private static HttpResponseMessage CreateResponse(string content)
    {
        // Банк России отвечает в windows-1251.
        Encoding encoding = content.StartsWith("<?xml", StringComparison.Ordinal) ? Encoding.GetEncoding(1251) : Encoding.UTF8;

        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(encoding.GetBytes(content)) };
    }
}
