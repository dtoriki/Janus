using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Janus.Quotes.DependencyInjection;

/// <summary>
/// Предоставляет методы расширения для подключения хранилища цен.
/// </summary>
/// <exception cref="ArgumentNullException"/>
/// <exception cref="InvalidOperationException"/>
public static class DependencyInjection
{
    /// <summary>
    /// Имя строки подключения к Redis.
    /// </summary>
    public const string CONNECTION_NAME = "Quotes";

    extension(IServiceCollection services)
    {
        /// <summary>
        /// Регистрирует <see cref="IQuoteStore"/>, который хранит цены в Redis. Подключение создаётся при первом обращении.
        /// </summary>
        /// <param name="configuration">Конфигурация со строкой подключения <see cref="CONNECTION_NAME"/>.</param>
        /// <returns>Ту же коллекцию служб для построения цепочки вызовов.</returns>
        /// <exception cref="ArgumentNullException">Выбрасывается, если <paramref name="configuration"/> равна <see langword="null"/>.</exception>
        /// <exception cref="InvalidOperationException">Выбрасывается, если строка подключения не задана.</exception>
        public IServiceCollection AddJanusQuotes(IConfiguration configuration)
        {
            ArgumentNullException.ThrowIfNull(configuration);

            string? connectionString = configuration.GetConnectionString(CONNECTION_NAME);
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException($"Не задана строка подключения '{CONNECTION_NAME}'.");
            }

            services.TryAddSingleton<IQuoteStore>(_ => new RedisQuoteStore(connectionString));

            return services;
        }
    }
}
