using Dtoriki.Data.Core.FluentConfigurations;
using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Janus.Budget.Data.FluentConfigurations;

/// <summary>
/// Конфигурация таблицы справочника ценных бумаг.
/// </summary>
/// <exception cref="ArgumentNullException"/>
public sealed class SecurityConfiguration : EntityBaseImplConfiguration<SecurityEntity, Guid>
{
    private const string TABLE_NAME = "securities";
    private const int KIND_MAX_LENGTH = 16;

    /// <summary>
    /// Наибольшая длина кода на бирже.
    /// </summary>
    public const int CODE_MAX_LENGTH = 51;

    /// <summary>
    /// Наибольшая длина краткого и полного названий.
    /// </summary>
    public const int NAME_MAX_LENGTH = 200;

    /// <summary>
    /// Наибольшая длина кода ISIN.
    /// </summary>
    public const int ISIN_MAX_LENGTH = 12;

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="SecurityConfiguration"/>.
    /// </summary>
    public SecurityConfiguration() : base()
    {
    }

    /// <inheritdoc/>
    public override void Configure(EntityTypeBuilder<SecurityEntity> builder)
    {
        base.Configure(builder);

        builder.ToTable(TABLE_NAME);

        builder.Property(security => security.Id).ValueGeneratedNever();
        builder.Property(security => security.Code).HasColumnName("code").HasMaxLength(CODE_MAX_LENGTH);
        builder.Property(security => security.Kind).HasColumnName("kind").HasConversion<string>().HasMaxLength(KIND_MAX_LENGTH);
        builder.Property(security => security.Name).HasColumnName("name").HasMaxLength(NAME_MAX_LENGTH);
        builder.Property(security => security.FullName).HasColumnName("full_name").HasMaxLength(NAME_MAX_LENGTH);
        builder.Property(security => security.Isin).HasColumnName("isin").HasMaxLength(ISIN_MAX_LENGTH);
        builder.Property(security => security.HistoryFrom).HasColumnName("history_from");
        builder.Property(security => security.HistoryTill).HasColumnName("history_till");
    }

    /// <inheritdoc/>
    protected override void ConfigureIndexes(EntityTypeBuilder<SecurityEntity> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.HasKey(security => security.Id);
        builder.HasIndex(security => security.Code).IsUnique();
    }
}
