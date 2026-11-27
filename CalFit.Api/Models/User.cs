
namespace CalFit.Api.Models
{
    public class User
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;

        // Nutrition goals
        public int CalorieGoal { get; set; } = 2000;
        public double ProteinGoal { get; set; } = 120;
        public double CarbsGoal { get; set; } = 250;
        public double FatGoal { get; set; } = 65;

        // Body measurements
        public double? HeightCm { get; set; }
        public double? WeightKg { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public List<Meal> Meals { get; set; } = new();
    }
}
