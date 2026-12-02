namespace CalFit.Api.Models
{
    public class DashboardSummary
    {
        public int CalorieGoal { get; set; }

        public int CaloriesConsumed { get; set; }

        public int CaloriesRemaining { get; set; }

        public double ProteinGrams { get; set; }

        public double CarbsGrams { get; set; }

        public double FatGrams { get; set; }

        public int MissingNutritionMeals { get; set; }
        public List<NutrientAmount> NutrientTotals { get; set; } = new();
        public int MealCount { get; set; }
    }
}