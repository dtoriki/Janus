using Dtoriki.Data.Core.FluentConfigurations;
using Janus.Budget.Contracts;
using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Janus.Budget.Data.FluentConfigurations;

/// <summary>
/// Конфигурация таблицы операций.
/// </summary>
/// <exception cref="ArgumentNullException"/>
public sealed class OperationConfiguration : EntityBaseImplConfiguration<OperationEntity, Guid>
{
    private const string TABLE_NAME = "operations";
    internal const int IMPORT_KEY_MAX_LENGTH = 64;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="OperationConfiguration"/>.
    /// </summary>
    public OperationConfiguration() : base()
    {
    }

    /// <inheritdoc/>
    public override void Configure(EntityTypeBuilder<OperationEntity> builder)
    {
        base.Configure(builder);

        // Перевод без второго счёта или категория у перевода исказили бы остатки и отчёты. Номер чужого счёта тоже означает перевод.
        builder.ToTable(TABLE_NAME, table =>
        {
            table.HasCheckConstraint("CK_operations_amount", "amount > 0");
            table.HasCheckConstraint(
                "CK_operations_kind",
                "(kind = 'Transfer' and target_account_id is not null and target_account_id <> account_id and category_id is null and mcc is null and external_account_number is null)"
                + " or (kind <> 'Transfer' and target_account_id is null and (external_account_number is null or (category_id is null and mcc is null)))");
            table.HasCheckConstraint(
                "CK_operations_trade",
                "not is_trade or (kind <> 'Transfer' and category_id is null and mcc is null and external_account_number is null)");

            // Ключ второй строки есть только у перевода, а одна строка выписки не может быть обеими его сторонами.
            table.HasCheckConstraint(
                "CK_operations_target_import_key",
                "(kind = 'Transfer' or (target_import_key is null and target_opening_change is null)) and (import_key is null or target_import_key is null or import_key <> target_import_key)");
        });

        builder.Property(operation => operation.Id).ValueGeneratedNever();
        builder.Property(operation => operation.UserId).HasColumnName("user_id");
        builder.Property(operation => operation.Kind).HasColumnName("kind").HasConversion<string>().HasMaxLength(JanusBudgetContext.OPERATION_KIND_MAX_LENGTH);
        builder.Property(operation => operation.Date).HasColumnName("date");
        builder.Property(operation => operation.Amount)
            .HasColumnName("amount")
            .HasPrecision(JanusBudgetContext.AMOUNT_PRECISION, BudgetLimits.AMOUNT_SCALE);
        builder.Property(operation => operation.AccountId).HasColumnName("account_id");
        builder.Property(operation => operation.TargetAccountId).HasColumnName("target_account_id");
        builder.Property(operation => operation.CategoryId).HasColumnName("category_id");
        builder.Property(operation => operation.Mcc).HasColumnName("mcc").HasMaxLength(MccCode.LENGTH);
        builder.Property(operation => operation.Title).HasColumnName("title").HasMaxLength(BudgetLimits.OPERATION_TITLE_MAX_LENGTH);
        builder.Property(operation => operation.ExternalAccountNumber)
            .HasColumnName("external_account_number")
            .HasMaxLength(BudgetLimits.BANK_ACCOUNT_NUMBER_LENGTH);
        builder.Property(operation => operation.ImportKey).HasColumnName("import_key").HasMaxLength(IMPORT_KEY_MAX_LENGTH);
        builder.Property(operation => operation.TargetImportKey).HasColumnName("target_import_key").HasMaxLength(IMPORT_KEY_MAX_LENGTH);
        builder.Property(operation => operation.IsPending).HasColumnName("is_pending");
        builder.Property(operation => operation.IsTrade).HasColumnName("is_trade");
        builder.Property(operation => operation.IsEdited).HasColumnName("is_edited");
        builder.Property(operation => operation.OpeningChange)
            .HasColumnName("opening_change")
            .HasPrecision(JanusBudgetContext.AMOUNT_PRECISION, BudgetLimits.AMOUNT_SCALE);
        builder.Property(operation => operation.TargetOpeningChange)
            .HasColumnName("target_opening_change")
            .HasPrecision(JanusBudgetContext.AMOUNT_PRECISION, BudgetLimits.AMOUNT_SCALE);

        // Счёт с операциями удалить нельзя: вместе с ним изменилась бы история.
        builder.HasOne<AccountEntity>().WithMany().HasForeignKey(operation => operation.AccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AccountEntity>().WithMany().HasForeignKey(operation => operation.TargetAccountId).OnDelete(DeleteBehavior.Restrict);

        // Удаление категории не трогает суммы и даты: операции остаются без неё.
        builder.HasOne(operation => operation.Category).WithMany().HasForeignKey(operation => operation.CategoryId).OnDelete(DeleteBehavior.SetNull);
    }

    /// <inheritdoc/>
    protected override void ConfigureIndexes(EntityTypeBuilder<OperationEntity> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.HasKey(operation => operation.Id);
        builder.HasIndex(operation => new { operation.UserId, operation.Date });

        // Одна и та же операция из двух выписок не должна попасть в базу дважды.
        builder.HasIndex(operation => new { operation.UserId, operation.ImportKey }).IsUnique();
        builder.HasIndex(operation => new { operation.UserId, operation.TargetImportKey }).IsUnique();
    }
}
