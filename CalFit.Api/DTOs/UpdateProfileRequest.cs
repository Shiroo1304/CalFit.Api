namespace CalFit.Api.DTOs
{
    public class UpdateProfileRequest
    {
        public string Name { get; set; } = string.Empty;
        public int CalorieGoal { get; set; }
        public double ProteinGoal { get; set; }
        public double CarbsGoal { get; set; }
        public double FatGoal { get; set; }

        public double? HeightCm { get; set; }
        public double? WeightKg { get; set; }
    }
}
