namespace CalFit.Api.DTOs
{
    public class CreateMealRequest
    {
        public string? AnalysisToken { get; set; }
        public int? FdcId { get; set; }
        public string? ScanId { get; set; }
        public string FoodName { get; set; }  = String.Empty;
        public string MealType { get; set; }  = String.Empty;
        public double WeightGrams { get; set; } 
        public int Calories { get; set; }   
        public double ProteinGrams { get; set; }
        public double CarbsGrams { get; set; }  
        public double FatGrams { get; set; }
    }
}
