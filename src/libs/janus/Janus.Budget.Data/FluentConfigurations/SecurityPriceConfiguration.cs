using Janus.Budget.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Janus.Budget.Data.FluentConfigurations;

/// <summary>
/// Конфигурация таблицы цен бумаг по дням.
/// </summary>
/// <exception cref="ArgumentNullException"/>
public sealed class SecurityPriceConfiguration : IEntityTypeConfiguration<SecurityPriceEntity>
{
    private const string TABLE_NAME = "security_prices";

    /// <summary>
    /// Инициализирует новый экземпляр класса <see cref="SecurityPriceConfiguration"/>.
    /// </summary>
    public SecurityPriceConfiguration()
    {
    }

    /// <summary>
    /// Задаёт таблицу, столбцы и ключ из бумаги и дня.
    /// </summary>
    /// <param name="builder">Построитель сущности.</param>
    /// <exception cref="ArgumentNullException">Выбрасывается, если <paramref name="builder"/> равен <see langword="null"/>.</exception>
    public void Configure(EntityTypeBuilder<SecurityPriceEntity> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable(TABLE_NAME);
        builder.HasKey(price => new { price.SecurityId, price.Date });
        builder.Property(price => price.SecurityId).HasColumnName("security_id");
        builder.Property(price => price.Date).HasColumnName("date");
        builder.Property(price => price.Price)
            .HasColumnName("price")
            .HasPrecision(JanusBudgetContext.PRICE_PRECISION, JanusBudgetContext.PRICE_SCALE);
        builder.Property(price => price.Open)
            .HasColumnName("open")
            .HasPrecision(JanusBudgetContext.PRICE_PRECISION, JanusBudgetContext.PRICE_SCALE);
        builder.Property(price => price.High)
            .HasColumnName("high")
            .HasPrecision(JanusBudgetContext.PRICE_PRECISION, JanusBudgetContext.PRICE_SCALE);
        builder.Property(price => price.Low)
            .HasColumnName("low")
            .HasPrecision(JanusBudgetContext.PRICE_PRECISION, JanusBudgetContext.PRICE_SCALE);
        builder.Property(price => price.AccruedInterest)
            .HasColumnName("accrued_interest")
            .HasPrecision(JanusBudgetContext.PRICE_PRECISION, JanusBudgetContext.PRICE_SCALE);
        builder.HasOne<SecurityEntity>().WithMany().HasForeignKey(price => price.SecurityId).OnDelete(DeleteBehavior.Cascade);
    }
}
