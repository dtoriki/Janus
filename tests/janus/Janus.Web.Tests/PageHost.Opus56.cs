/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит вспомогательные типы для модульных тестов, написанных с использованием xUnit.
 *
 * PageHost выводит одну страницу так же, как её выводит Blazor, и позволяет уйти с неё.
 * PageServer отвечает вместо API бюджета, PageStorage — вместо данных сайта в браузере.
 */

using System.Net;
using System.Net.Http.Json;
using Janus.Web.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Web.HtmlRendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Moq;
using MudBlazor;

namespace Janus.Web.Tests;

// Вложенные компоненты страницы заменены пустыми, но их параметры доступны тесту.
internal sealed class PageHost<TPage> : IAsyncDisposable
    where TPage : ComponentBase, new()
{
    private readonly PageActivator _activator = new();
    private readonly HttpClient _http;
    private readonly ServiceProvider _services;
    private readonly HtmlRenderer _renderer;

    public TPage Page => _activator.Page;

    // Завершается вместе с первой загрузкой страницы. Необработанная ошибка страницы видна здесь.
    public Task Loading { get; private set; } = Task.CompletedTask;

    public PageHost(PageServer server, PageStorage? storage = null, TimeSpan? timeout = null)
    {
        _http = new HttpClient(server)
        {
            BaseAddress = new Uri("https://localhost"),
            Timeout = timeout ?? Timeout.InfiniteTimeSpan,
        };
        _services = new ServiceCollection()
            .AddLogging()
            .AddLocalization()
            .AddSingleton(TimeProvider.System)
            .AddSingleton<NavigationManager, PageNavigation>()
            .AddSingleton<IComponentActivator>(_activator)
            .AddSingleton((storage ?? new PageStorage()).Runtime)
            .AddSingleton<HomeViewStorage>()
            .AddSingleton(Mock.Of<IDialogService>())
            .AddSingleton(new BudgetClient(_http))
            .BuildServiceProvider();
        _renderer = new HtmlRenderer(_services, _services.GetRequiredService<ILoggerFactory>());
    }

    public Task OpenAsync()
    {
        return InvokeAsync(() =>
        {
            HtmlRootComponent root = _renderer.BeginRenderingComponent<PageFrame>();
            Loading = root.QuiescenceTask;

            return Task.CompletedTask;
        });
    }

    // Уходит со страницы: Blazor убирает её и вызывает Dispose.
    public Task LeaveAsync()
    {
        return InvokeAsync(_activator.Frame.CloseAsync);
    }

    public Task InvokeAsync(Func<Task> action)
    {
        return _renderer.Dispatcher.InvokeAsync(action);
    }

    public Task<TResult> InvokeAsync<TResult>(Func<Task<TResult>> action)
    {
        return _renderer.Dispatcher.InvokeAsync(action);
    }

    public bool IsShown<TComponent>()
    {
        return _activator.Children.Any(child => child.Type == typeof(TComponent));
    }

    // Возвращает параметр последнего выведенного вложенного компонента.
    public TValue GetParameter<TComponent, TValue>(string name)
    {
        return (TValue)_activator.Children.Last(child => child.Type == typeof(TComponent)).Parameters[name]!;
    }

    public async ValueTask DisposeAsync()
    {
        await _renderer.DisposeAsync();
        await _services.DisposeAsync();
        _http.Dispose();
    }

    private sealed class PageFrame : ComponentBase
    {
        private bool _isClosed;

        public Task CloseAsync()
        {
            _isClosed = true;
            StateHasChanged();

            return Task.CompletedTask;
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            if (!_isClosed)
            {
                builder.OpenComponent<TPage>(0);
                builder.CloseComponent();
            }
        }
    }

    private sealed class PageActivator : IComponentActivator
    {
        public TPage Page { get; } = new();

        public PageFrame Frame { get; } = new();

        public List<PageChild> Children { get; } = [];

        public IComponent CreateInstance(Type componentType)
        {
            if (componentType == typeof(PageFrame))
            {
                return Frame;
            }

            if (componentType == typeof(TPage))
            {
                return Page;
            }

            PageChild child = new(componentType);
            Children.Add(child);

            return child;
        }
    }

    private sealed class PageChild : IComponent
    {
        public Type Type { get; }

        public IReadOnlyDictionary<string, object?> Parameters { get; private set; } = new Dictionary<string, object?>();

        public PageChild(Type type)
        {
            Type = type;
        }

        public void Attach(RenderHandle renderHandle)
        {
        }

        public Task SetParametersAsync(ParameterView parameters)
        {
            Parameters = parameters.ToDictionary()!;

            return Task.CompletedTask;
        }
    }

    private sealed class PageNavigation : NavigationManager
    {
        public PageNavigation()
        {
            Initialize("https://localhost/", "https://localhost/");
        }

        protected override void NavigateToCore(string uri, NavigationOptions options)
        {
        }
    }
}

// На адреса без заданного ответа отвечает пустым списком.
internal sealed class PageServer : HttpMessageHandler
{
    private readonly Dictionary<string, object> _answers = [];

    // Пока true, запросы ждут отмены или истечения времени ожидания.
    public bool IsSilent { get; set; }

    public int RequestCount { get; private set; }

    public PageServer Answer(string path, object answer)
    {
        _answers[path] = answer;

        return this;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        RequestCount++;

        if (IsSilent)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }

        object answer = _answers.GetValueOrDefault(request.RequestUri!.AbsolutePath, Array.Empty<object>());

        return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(answer, answer.GetType()) };
    }
}

// Данных сайта нет. Обращения к ним можно задержать.
internal sealed class PageStorage
{
    private TaskCompletionSource? _delay;

    public IJSRuntime Runtime { get; }

    public PageStorage()
    {
        Runtime = new EmptyRuntime(this);
    }

    public void Hold()
    {
        _delay = new TaskCompletionSource();
    }

    public void Release()
    {
        _delay!.SetResult();
        _delay = null;
    }

    private async ValueTask<TValue> ReadAsync<TValue>()
    {
        if (_delay is not null)
        {
            await _delay.Task;
        }

        return default!;
    }

    private sealed class EmptyRuntime : IJSRuntime
    {
        private readonly PageStorage _storage;

        public EmptyRuntime(PageStorage storage)
        {
            _storage = storage;
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            return _storage.ReadAsync<TValue>();
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            return _storage.ReadAsync<TValue>();
        }
    }
}
