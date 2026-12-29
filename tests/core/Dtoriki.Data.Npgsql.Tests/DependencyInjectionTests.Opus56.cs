/*
 * Этот файл сгенерирован с помощью Claude Opus (5.6).
 * Он содержит модульные тесты, написанные с использованием xUnit.
 *
 * В этом файле тестируется класс DependencyInjection.
 *
 * Тесты покрывают следующие аспекты:
 * 1. Готовая строка подключения дополняется размерами пула и временем ожидания из секции конфигурации.
 * 2. Значения, заданные в самой готовой строке, важнее значений секции.
 * 3. Без секции готовая строка не меняется.
 */

using Dtoriki.Data.Npgsql.DependencyInjection;
using Dtoriki.Data.Npgsql.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Dtoriki.Data.Npgsql.Tests;

public partial class DependencyInjectionTests
{
    private const string SECTION = "TestDb";
    private const string RAW_CONNECTION_STRING = "Host=db.test;Database=unused";

    /*
     * Этот тест проверяет, что параметр из секции попадает в готовую строку подключения,
     * если в самой строке его нет.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("UsePooling", "false", "Pooling", false)]
    [InlineData("MinPoolSize", "3", "Minimum Pool Size", 3)]
    [InlineData("MaxPoolSize", "7", "Maximum Pool Size", 7)]
    [InlineData("Timeout", "21", "Timeout", 21)]
    public void AddNpgsqlConnectionStringOptions_AddsSectionValue_WhenRawStringOmitsIt(
        string setting,
        string value,
        string keyword,
        object expected)
    {
        // Arrange
        Dictionary<string, string?> settings = new()
        {
            [$"ConnectionStrings:{SECTION}"] = RAW_CONNECTION_STRING,
            [$"{SECTION}:{setting}"] = value,
        };

        // Act
        NpgsqlConnectionStringBuilder connectionString = new(GetConnectionString(settings));

        // Assert
        Assert.Equal(expected, connectionString[keyword]);
    }

    /*
     * Этот тест проверяет, что размер пула из готовой строки не заменяется значением секции,
     * как бы параметр ни был записан.
     */
    [Theory(Timeout = TestTimeouts.UNIT)]
    [InlineData("Maximum Pool Size")]
    [InlineData("MaxPoolSize")]
    [InlineData("maxpoolsize")]
    public void AddNpgsqlConnectionStringOptions_KeepsRawValue_WhenSectionDiffers(string keyword)
    {
        // Arrange
        Dictionary<string, string?> settings = new()
        {
            [$"ConnectionStrings:{SECTION}"] = $"{RAW_CONNECTION_STRING};{keyword}=9",
            [$"{SECTION}:MaxPoolSize"] = "7",
        };

        // Act
        NpgsqlConnectionStringBuilder connectionString = new(GetConnectionString(settings));

        // Assert
        Assert.Equal(9, connectionString.MaxPoolSize);
    }

    /*
     * Этот тест проверяет, что без секции конфигурации готовая строка подключения остаётся прежней.
     */
    [Fact(Timeout = TestTimeouts.UNIT)]
    public void AddNpgsqlConnectionStringOptions_KeepsRawString_WhenSectionIsMissing()
    {
        // Arrange
        Dictionary<string, string?> settings = new()
        {
            [$"ConnectionStrings:{SECTION}"] = RAW_CONNECTION_STRING,
        };

        // Act
        string connectionString = GetConnectionString(settings);

        // Assert
        Assert.Equal(RAW_CONNECTION_STRING, connectionString);
    }

    private static string GetConnectionString(Dictionary<string, string?> settings)
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();

        return new ServiceCollection()
            .AddNpgsqlConnectionStringOptions<PostgresContextOptions>(configuration, SECTION)
            .ConnectionString;
    }
}
