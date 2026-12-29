/*
 * Этот файл сгенерирован с помощью Claude Opus (5.6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируются параметры подключения к базе в appsettings всех приложений.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Пулы всех приложений вместе помещаются в предел соединений PostgreSQL в каждой среде.
 */

using Microsoft.Extensions.Configuration;

namespace Janus.AppHost.Tests;

public sealed partial class ConnectionPoolTests
{
    private const string SECTION = "JanusDb";

    // Значения PostgreSQL по умолчанию: max_connections и superuser_reserved_connections.
    private const int MAX_CONNECTIONS = 100;
    private const int RESERVED_CONNECTIONS = 3;

    // Размер пула Npgsql, если он не задан.
    private const int DEFAULT_POOL_SIZE = 100;

    /*
     * Этот тест проверяет, что сумма наибольших размеров пулов меньше числа соединений, которые
     * PostgreSQL даёт обычным пользователям. Новое приложение с секцией JanusDb учитывается само.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("Development")]
    [InlineData("Staging")]
    [InlineData("Production")]
    public void MaxPoolSizes_FitIntoServerLimit(string environment)
    {
        // Arrange
        string[] applications = Directory.GetDirectories(Path.Combine(FindRepositoryRoot(), "src", "apps"));

        // Act
        int total = applications
            .Select(folder => new ConfigurationBuilder()
                .AddJsonFile(Path.Combine(folder, "appsettings.json"), optional: true)
                .AddJsonFile(Path.Combine(folder, $"appsettings.{environment}.json"), optional: true)
                .Build()
                .GetSection(SECTION))
            .Where(section => section.Exists())
            .Sum(section => section.GetValue("MaxPoolSize", DEFAULT_POOL_SIZE));

        // Assert
        Assert.InRange(total, 1, MAX_CONNECTIONS - RESERVED_CONNECTIONS - 1);
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? folder = new(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Janus.slnx")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName ?? throw new InvalidOperationException("Не найдена папка с файлом Janus.slnx.");
    }
}
