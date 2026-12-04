using CalFit.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace CalFit.Api.Data
{
    public class CalFitDbContext : DbContext
    {
        public CalFitDbContext(DbContextOptions<CalFitDbContext> options) : base(options)
        {
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Meal>().Property(m => m.ScanId).HasMaxLength(200);
            if (Database.IsSqlServer()) modelBuilder.Entity<Meal>().Property(m => m.NutritionJson).HasColumnType("nvarchar(max)");
            modelBuilder.Entity<Meal>().HasIndex(m => m.UserId);
            modelBuilder.Entity<Meal>().HasIndex(m => new { m.UserId, m.ScanId }).IsUnique().HasFilter("[ScanId] IS NOT NULL");
        }
        public DbSet<User> Users { get; set; }
        public DbSet<Meal> Meals { get; set; }
    }
}
