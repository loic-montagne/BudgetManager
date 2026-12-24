using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BudgetManager.Infrastructure.Persistence.Configurations;

internal sealed class DashboardBudgetPreferencesConfiguration : IEntityTypeConfiguration<DashboardBudgetPreferences>
{
    public void Configure(EntityTypeBuilder<DashboardBudgetPreferences> builder)
    {
        builder.HasKey(x => new { x.UserId, x.BudgetId });
        builder.Property(x => x.RowVersion).IsRowVersion();
        builder.HasOne(x => x.Access)
               .WithOne()
               .HasForeignKey<DashboardBudgetPreferences>(x => new { x.UserId, x.BudgetId })
               .OnDelete(DeleteBehavior.Cascade);
    }
}
