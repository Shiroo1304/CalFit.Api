namespace CalFit.Api.Models
{
    public class Meal
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string FoodName { get; set; } = String.Empty; 
        public string MealType { get; set; } = String.Empty;   
        public double WeightGrams { get; set; }
        public int Calories { get; set; }
        public double ProteinGrams { get; set; }
        public double CarbsGrams { get; set; }
        public double FatGrams { get; set; }
        public string? ImageUrl { get; set; } 
        public double? AiConfidence { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("createAT")]
        public DateTime CreateAT { get; set; } = DateTime.UtcNow;

        public User User { get; set; } = null!;
    }
}
