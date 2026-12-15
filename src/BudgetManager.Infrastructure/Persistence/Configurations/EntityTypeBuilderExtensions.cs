using BudgetManager.Domain.Entities.Common;
using BudgetManager.Domain.Entities.Interfaces;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BudgetManager.Infrastructure.Persistence.Configurations;

internal static class EntityTypeBuilderExtensions
{
    public static void ConfigureEntity<TEntity>(this EntityTypeBuilder<TEntity> builder)
        where TEntity : class, IEntity
    {
        builder.Property(x => x.Id)
               .ValueGeneratedNever();
    }

    public static void ConfigureOptimisticConcurrencyToken<TEntity>(this EntityTypeBuilder<TEntity> builder)
        where TEntity : class, IHasOptimisticConcurrencyToken
    {
        builder.Property(x => x.RowVersion)
               .IsRowVersion();
    }
}
