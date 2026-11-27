using CalFit.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace CalFit.Api.Data
{
    public class CalFitDbContext : DbContext
    {
        public CalFitDbContext(DbContextOptions<CalFitDbContext> options) : base(options)
        {
        }

        public DbSet<User> Users { get; set; }
        public DbSet<Meal> Meals { get; set; }
    }
}
