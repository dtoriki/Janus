/*
 * Этот файл сгенерирован с помощью Claude Opus 5.6 (claude-opus-5-6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс StatementImport.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Счёт, созданный загрузкой выписки, сразу есть в списке формы.
 */

using System.Net;
using System.Net.Http.Json;
using Janus.Budget.Contracts;
using Janus.Budget.Mud.Components;
using Janus.Web.Pages;
using Janus.Web.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Janus.Web.Tests;

public partial class StatementImportTests
{
    /*
     * Этот тест проверяет, что форма получает созданный счёт без перезагрузки страницы:
     * иначе следующая выписка с этим же счётом создала бы его второй раз.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public async Task ImportAsync_PassesCreatedAccountToForm()
    {
        // Arrange
        AccountDetails created = new(Guid.NewGuid(), "Запасной счёт", 0m, 5000m);
        FormActivator activator = new();
        using BudgetServer server = new(created);
        using HttpClient http = new(server) { BaseAddress = new Uri("https://localhost") };
        await using ServiceProvider provider = CreateServices(activator, new BudgetClient(http));
        await using HtmlRenderer renderer = new(provider, provider.GetRequiredService<ILoggerFactory>());

        // Act
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            await renderer.RenderComponentAsync<StatementImport>();
            await activator.Form.OnImport(new ImportStatementRequest());
        });

        // Assert
        Assert.Equal([created.Id], activator.Form.Accounts.Select(account => account.Id));
    }

    private static ServiceProvider CreateServices(FormActivator activator, BudgetClient client)
    {
        return new ServiceCollection()
            .AddLogging()
            .AddLocalization()
            .AddSingleton(TimeProvider.System)
            .AddSingleton<NavigationManager, FakeNavigation>()
            .AddSingleton<IComponentActivator>(activator)
            .AddSingleton(client)
            .BuildServiceProvider();
    }

    // Выводит только страницу и форму без разметки, остальные компоненты заменяет пустыми.
    private sealed class FormActivator : IComponentActivator
    {
        public FormWithoutMarkup Form { get; } = new();

        public IComponent CreateInstance(Type componentType)
        {
            if (componentType == typeof(StatementImportForm))
            {
                return Form;
            }

            return componentType == typeof(StatementImport) ? new StatementImport() : new EmptyComponent();
        }
    }

    private sealed class FormWithoutMarkup : StatementImportForm
    {
        protected override void BuildRenderTree(RenderTreeBuilder __builder)
        {
        }
    }

    private sealed class EmptyComponent : IComponent
    {
        public void Attach(RenderHandle renderHandle)
        {
        }

        public Task SetParametersAsync(ParameterView parameters)
        {
            return Task.CompletedTask;
        }
    }

    private sealed class FakeNavigation : NavigationManager
    {
        public FakeNavigation()
        {
            Initialize("https://localhost/", "https://localhost/import");
        }
    }

    // Счёт появляется в списке после загрузки выписки.
    private sealed class BudgetServer : HttpMessageHandler
    {
        private readonly AccountDetails _created;
        private bool _isImported;

        public BudgetServer(AccountDetails created)
        {
            _created = created;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Post)
            {
                _isImported = true;

                return Task.FromResult(CreateResponse(new ImportResult(2, 0, 0)));
            }

            AccountDetails[] accounts = _isImported ? [_created] : [];

            return Task.FromResult(CreateResponse(accounts));
        }

        private static HttpResponseMessage CreateResponse<TValue>(TValue value)
        {
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(value) };
        }
    }
}
