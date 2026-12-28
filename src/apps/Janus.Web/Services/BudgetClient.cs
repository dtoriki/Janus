using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Janus.Budget.Contracts;

namespace Janus.Web.Services;

// Обращается к API бюджета от имени вошедшего пользователя.
// Методы записи возвращают причину отказа на языке страницы либо null при успехе.
internal sealed class BudgetClient
{
    private const string PROBLEM_MEDIA_TYPE = "application/problem+json";
    private const string DETAIL = "detail";

    private readonly HttpClient _client;

    public BudgetClient(HttpClient client)
    {
        ArgumentNullException.ThrowIfNull(client);

        _client = client;
    }

    public IAsyncEnumerable<AccountDetails> GetAccountsAsync(DateOnly on, CancellationToken cancellationToken)
    {
        return GetManyAsync<AccountDetails>($"api/accounts?on={Format(on)}", cancellationToken);
    }

    public IAsyncEnumerable<CategoryDetails> GetCategoriesAsync(CancellationToken cancellationToken)
    {
        return GetManyAsync<CategoryDetails>("api/categories", cancellationToken);
    }

    public IAsyncEnumerable<MccDetails> GetMccsAsync(CancellationToken cancellationToken)
    {
        return GetManyAsync<MccDetails>("api/mcc", cancellationToken);
    }

    // Возвращает null, если операций с этим кодом и категорией ещё не было.
    public async Task<CategoryDetails?> FindCategoryByMccAsync(OperationKind kind, string mcc, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _client.GetAsync($"api/categories/by-mcc/{mcc}?kind={kind}", cancellationToken);
        response.EnsureSuccessStatusCode();

        return response.StatusCode == HttpStatusCode.NoContent
            ? null
            : await response.Content.ReadFromJsonAsync<CategoryDetails>(cancellationToken);
    }

    // Без счёта возвращает операции всех счетов.
    public IAsyncEnumerable<OperationDetails> GetOperationsAsync(
        DateOnly from,
        DateOnly to,
        bool oldestFirst,
        CancellationToken cancellationToken,
        Guid? accountId = null)
    {
        return GetManyAsync<OperationDetails>(
            $"api/operations?from={Format(from)}&to={Format(to)}&oldestFirst={(oldestFirst ? "true" : "false")}{FormatAccount(accountId)}",
            cancellationToken);
    }

    public Task<OperationSearchResult> SearchOperationsAsync(string text, int skip, int limit, CancellationToken cancellationToken)
    {
        return GetAsync<OperationSearchResult>($"api/operations/search?text={Uri.EscapeDataString(text)}&skip={skip}&limit={limit}", cancellationToken);
    }

    public Task<OperationCard> GetOperationCardAsync(Guid id, CancellationToken cancellationToken)
    {
        return GetAsync<OperationCard>($"api/operations/{id}", cancellationToken);
    }

    // Считает остальные операции с этим названием по категориям, для указанного счёта — только проведённые на нём.
    public IAsyncEnumerable<SameTitleCount> GetSameTitleCountsAsync(
        OperationKind kind,
        string title,
        Guid? exceptId,
        CancellationToken cancellationToken,
        Guid? accountId = null)
    {
        string except = exceptId is null ? string.Empty : $"&exceptId={exceptId}";

        return GetManyAsync<SameTitleCount>(
            $"api/operations/same-title?kind={kind}&title={Uri.EscapeDataString(title)}{except}{FormatAccount(accountId)}",
            cancellationToken);
    }

    public Task<FlowReport> GetFlowAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        return GetAsync<FlowReport>($"api/reports/flow?from={Format(from)}&to={Format(to)}", cancellationToken);
    }

    public Task<AccountReport> GetAccountReportAsync(Guid id, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        return GetAsync<AccountReport>($"api/accounts/{id}/report?from={Format(from)}&to={Format(to)}", cancellationToken);
    }

    public IAsyncEnumerable<HoldingDetails> GetHoldingsAsync(Guid accountId, DateOnly on, CancellationToken cancellationToken)
    {
        return GetManyAsync<HoldingDetails>($"api/accounts/{accountId}/holdings?on={Format(on)}", cancellationToken);
    }

    public IAsyncEnumerable<TradeDetails> GetTradesAsync(Guid accountId, CancellationToken cancellationToken)
    {
        return GetManyAsync<TradeDetails>($"api/accounts/{accountId}/trades", cancellationToken);
    }

    // Дней до первой записи счёта в ответе нет, а за долгий период выдаются не все дни.
    public IAsyncEnumerable<AccountValue> GetAccountValuesAsync(Guid accountId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        return GetManyAsync<AccountValue>($"api/accounts/{accountId}/values?from={Format(from)}&to={Format(to)}", cancellationToken);
    }

    public IAsyncEnumerable<SecurityDetails> SearchSecuritiesAsync(string text, CancellationToken cancellationToken)
    {
        return GetManyAsync<SecurityDetails>($"api/securities?text={Uri.EscapeDataString(text)}", cancellationToken);
    }

    public IAsyncEnumerable<SecurityCandle> GetSecurityCandlesAsync(Guid securityId, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        return GetManyAsync<SecurityCandle>($"api/securities/{securityId}/candles?from={Format(from)}&to={Format(to)}", cancellationToken);
    }

    // Без счёта возвращает остаток на всех счетах.
    public IAsyncEnumerable<DailyBalance> GetBalancesAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken, Guid? accountId = null)
    {
        return GetManyAsync<DailyBalance>($"api/reports/balance?from={Format(from)}&to={Format(to)}{FormatAccount(accountId)}", cancellationToken);
    }

    public Task<string?> SaveAccountAsync(Guid? id, SaveAccountRequest request)
    {
        return SaveAsync("api/accounts", id, request);
    }

    public Task<string?> SaveCategoryAsync(Guid? id, SaveCategoryRequest request)
    {
        return SaveAsync("api/categories", id, request);
    }

    public Task<string?> SaveOperationAsync(Guid? id, SaveOperationRequest request)
    {
        return SaveAsync("api/operations", id, request);
    }

    public Task<string?> SaveTradeAsync(Guid? id, SaveTradeRequest request)
    {
        return SaveAsync("api/trades", id, request);
    }

    public Task<(StatementPreview? Result, string? Failure)> PreviewStatementAsync(PreviewStatementRequest request)
    {
        return PostAsync<PreviewStatementRequest, StatementPreview>("api/statements/alfa-bank/preview", request);
    }

    public Task<(ImportResult? Result, string? Failure)> ImportStatementAsync(ImportStatementRequest request)
    {
        return PostAsync<ImportStatementRequest, ImportResult>("api/statements/alfa-bank", request);
    }

    public Task<string?> CloseAccountAsync(Guid id, DateOnly on)
    {
        return SendAsync(HttpMethod.Put, $"api/accounts/{id}/closed?on={Format(on)}", null);
    }

    public Task<string?> ReopenAccountAsync(Guid id)
    {
        return SendAsync(HttpMethod.Delete, $"api/accounts/{id}/closed", null);
    }

    public Task<string?> DeleteAccountAsync(Guid id)
    {
        return SendAsync(HttpMethod.Delete, $"api/accounts/{id}", null);
    }

    public Task<string?> DeleteCategoryAsync(Guid id)
    {
        return SendAsync(HttpMethod.Delete, $"api/categories/{id}", null);
    }

    public Task<string?> DeleteOperationAsync(Guid id)
    {
        return SendAsync(HttpMethod.Delete, $"api/operations/{id}", null);
    }

    public Task<string?> DeleteTradeAsync(Guid id)
    {
        return SendAsync(HttpMethod.Delete, $"api/trades/{id}", null);
    }

    // Элементы выдаются по мере чтения ответа.
    private IAsyncEnumerable<TItem> GetManyAsync<TItem>(string uri, CancellationToken cancellationToken)
        where TItem : class
    {
        return _client.GetFromJsonAsAsyncEnumerable<TItem>(uri, cancellationToken).OfType<TItem>();
    }

    private async Task<TResult> GetAsync<TResult>(string uri, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _client.GetAsync(uri, cancellationToken);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<TResult>(cancellationToken)
            ?? throw new JsonException($"Пустой ответ на запрос {uri}.");
    }

    private Task<string?> SaveAsync<TRequest>(string uri, Guid? id, TRequest request)
    {
        JsonContent content = JsonContent.Create(request);

        return id is null
            ? SendAsync(HttpMethod.Post, uri, content)
            : SendAsync(HttpMethod.Put, $"{uri}/{id}", content);
    }

    // Возвращает ответ API либо причину отказа.
    private async Task<(TResult? Result, string? Failure)> PostAsync<TRequest, TResult>(string uri, TRequest content)
        where TResult : class
    {
        using HttpRequestMessage request = CreateRequest(HttpMethod.Post, uri, JsonContent.Create(content));
        using HttpResponseMessage response = await _client.SendAsync(request);

        if (response.IsSuccessStatusCode)
        {
            TResult result = await response.Content.ReadFromJsonAsync<TResult>()
                ?? throw new JsonException($"Пустой ответ на запрос {uri}.");

            return (result, null);
        }

        return (null, await ReadReasonAsync(response) ?? throw new HttpRequestException(null, null, response.StatusCode));
    }

    private async Task<string?> SendAsync(HttpMethod method, string uri, HttpContent? content)
    {
        using HttpRequestMessage request = CreateRequest(method, uri, content);
        using HttpResponseMessage response = await _client.SendAsync(request);

        // Удалённая в другой вкладке запись уже отсутствует: этого пользователь и хотел.
        if (response.IsSuccessStatusCode || (method == HttpMethod.Delete && response.StatusCode == HttpStatusCode.NotFound))
        {
            return null;
        }

        return await ReadReasonAsync(response) ?? throw new HttpRequestException(null, null, response.StatusCode);
    }

    // Причину отказа API называет на языке страницы.
    private static HttpRequestMessage CreateRequest(HttpMethod method, string uri, HttpContent? content)
    {
        HttpRequestMessage request = new(method, uri) { Content = content };
        request.Headers.AcceptLanguage.ParseAdd(CultureInfo.CurrentUICulture.Name);

        return request;
    }

    private static async Task<string?> ReadReasonAsync(HttpResponseMessage response)
    {
        if (response.Content.Headers.ContentType?.MediaType != PROBLEM_MEDIA_TYPE)
        {
            return null;
        }

        JsonElement problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        return problem.TryGetProperty(DETAIL, out JsonElement detail) ? detail.GetString() : null;
    }

    private static string FormatAccount(Guid? accountId)
    {
        return accountId is null ? string.Empty : $"&accountId={accountId}";
    }

    private static string Format(DateOnly date)
    {
        return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }
}
