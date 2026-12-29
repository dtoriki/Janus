using Dtoriki.Data.Core.Context;
using Janus.Budget.Data.Entities;
using Janus.Budget.Data.FluentConfigurations;
using Microsoft.EntityFrameworkCore;

namespace Janus.Budget.Data;

/// <summary>
/// Контекст счетов и операций.
/// </summary>
public sealed class JanusBudgetContext : EfContextBase
{
    /// <summary>
    /// Имя схемы с таблицами бюджета и историей их миграций.
    /// </summary>
    public const string SCHEMA_NAME = "budget";

    /// <summary>
    /// Число значащих цифр в столбцах с суммами.
    /// </summary>
    public const int AMOUNT_PRECISION = 18;

    /// <summary>
    /// Число значащих цифр в столбцах с процентными ставками.
    /// </summary>
    public const int RATE_PRECISION = 5;

    /// <summary>
    /// Число значащих цифр в столбцах с ценами бумаг.
    /// </summary>
    public const int PRICE_PRECISION = 20;

    /// <summary>
    /// Число знаков после запятой в столбцах с ценами бумаг.
    /// </summary>
    public const int PRICE_SCALE = 8;

    /// <summary>
    /// Длина столбцов с видом операции.
    /// </summary>
    public const int OPERATION_KIND_MAX_LENGTH = 16;

    /// <summary>
    /// Возвращает счета.
    /// </summary>
    public DbSet<AccountEntity> Accounts => Set<AccountEntity>();

    /// <summary>
    /// Возвращает данные кредитных счетов.
    /// </summary>
    public DbSet<CreditAccountEntity> CreditAccounts => Set<CreditAccountEntity>();

    /// <summary>
    /// Возвращает признаки брокерских счетов.
    /// </summary>
    public DbSet<BrokerageAccountEntity> BrokerageAccounts => Set<BrokerageAccountEntity>();

    /// <summary>
    /// Возвращает данные накопительных счетов.
    /// </summary>
    public DbSet<SavingsAccountEntity> SavingsAccounts => Set<SavingsAccountEntity>();

    /// <summary>
    /// Возвращает справочник ценных бумаг.
    /// </summary>
    public DbSet<SecurityEntity> Securities => Set<SecurityEntity>();

    /// <summary>
    /// Возвращает цены закрытия.
    /// </summary>
    public DbSet<SecurityPriceEntity> SecurityPrices => Set<SecurityPriceEntity>();

    /// <summary>
    /// Возвращает сделки с ценными бумагами.
    /// </summary>
    public DbSet<TradeEntity> Trades => Set<TradeEntity>();

    /// <summary>
    /// Возвращает категории.
    /// </summary>
    public DbSet<CategoryEntity> Categories => Set<CategoryEntity>();

    /// <summary>
    /// Возвращает справочник MCC.
    /// </summary>
    public DbSet<MccEntity> Mccs => Set<MccEntity>();

    /// <summary>
    /// Возвращает операции.
    /// </summary>
    public DbSet<OperationEntity> Operations => Set<OperationEntity>();

    /// <summary>
    /// Возвращает записи банка о погашениях, которые уже есть среди операций.
    /// </summary>
    public DbSet<RepaymentRecordEntity> RepaymentRecords => Set<RepaymentRecordEntity>();

    /// <summary>
    /// Возвращает строки банковских выписок.
    /// </summary>
    public DbSet<StatementRowEntity> StatementRows => Set<StatementRowEntity>();

    /// <summary>
    /// Возвращает кредитные счета, указанные для договоров.
    /// </summary>
    public DbSet<ContractAccountEntity> ContractAccounts => Set<ContractAccountEntity>();

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="JanusBudgetContext"/>.
    /// </summary>
    /// <param name="options">Параметры контекста.</param>
    public JanusBudgetContext(DbContextOptions<JanusBudgetContext> options)
        : base(options)
    {
    }

    /// <inheritdoc/>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        _ = modelBuilder.HasDefaultSchema(SCHEMA_NAME);
        _ = modelBuilder.ApplyConfiguration(new AccountConfiguration());
        _ = modelBuilder.ApplyConfiguration(new CreditAccountConfiguration());
        _ = modelBuilder.ApplyConfiguration(new BrokerageAccountConfiguration());
        _ = modelBuilder.ApplyConfiguration(new SavingsAccountConfiguration());
        _ = modelBuilder.ApplyConfiguration(new SecurityConfiguration());
        _ = modelBuilder.ApplyConfiguration(new SecurityPriceConfiguration());
        _ = modelBuilder.ApplyConfiguration(new TradeConfiguration());
        _ = modelBuilder.ApplyConfiguration(new CategoryConfiguration());
        _ = modelBuilder.ApplyConfiguration(new MccConfiguration());
        _ = modelBuilder.ApplyConfiguration(new OperationConfiguration());
        _ = modelBuilder.ApplyConfiguration(new RepaymentRecordConfiguration());
        _ = modelBuilder.ApplyConfiguration(new StatementRowConfiguration());
        _ = modelBuilder.ApplyConfiguration(new ContractAccountConfiguration());
    }
}
