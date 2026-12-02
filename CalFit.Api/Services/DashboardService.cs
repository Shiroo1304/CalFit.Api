
using CalFit.Api.Models;

namespace CalFit.Api.Services;

public class DashboardService
{
    private readonly MealService _mealService;
    private readonly UserService _userService;

    public DashboardService(
        MealService mealService,
        UserService userService)
    {
        _mealService = mealService;
        _userService = userService;
    }

    public DashboardSummary? GetDateSummary(
        int userId,
        DateOnly date,
        int offsetMinutes)
    {
        var user = _userService.GetById(userId);

        if (user == null)
            return null;

        // Convert the selected local calendar day
        // into a UTC start/end range.
        DateTime localStart = date.ToDateTime(
            TimeOnly.MinValue);

        DateTime utcStart = DateTime.SpecifyKind(
            localStart.AddMinutes(-offsetMinutes),
            DateTimeKind.Utc);

        DateTime utcEnd = utcStart.AddDays(1);

        // GetAll must return meals belonging
        // only to this authenticated user.
        var meals = _mealService.GetByDate(
                    userId,
                    date,
                    offsetMinutes);

        int caloriesConsumed =
            meals.Sum(meal => meal.Calories);

        return new DashboardSummary
        {
            CalorieGoal = user.CalorieGoal,

            CaloriesConsumed = caloriesConsumed,

            CaloriesRemaining =
                user.CalorieGoal - caloriesConsumed,

            ProteinGrams =
                meals.Sum(meal => meal.ProteinGrams),

            CarbsGrams =
                meals.Sum(meal => meal.CarbsGrams),

            FatGrams =
                meals.Sum(meal => meal.FatGrams),

            MissingNutritionMeals = meals.Count(m => m.Nutrition == null || m.Nutrition.Nutrients.Any(n => n.Amount == null)),
            NutrientTotals = NutritionTotals(meals),
            MealCount = meals.Count
        };
    }

    // Retain this method for any existing callers.
    public DashboardSummary? GetTodaySummary(int userId)
    {
        return GetDateSummary(
            userId,
            DateOnly.FromDateTime(
                DateTime.UtcNow.AddHours(8)),
            480);
    }
    public static List<NutrientAmount> NutritionTotals(List<Meal> meals)
    {
        var lists = meals.Select(m => m.Nutrition?.Nutrients ?? new List<NutrientAmount>
        {
            new(1008,"Energy","kcal",null,m.Calories),new(1003,"Protein","g",null,m.ProteinGrams),
            new(1004,"Total fat","g",null,m.FatGrams),new(1005,"Carbohydrate","g",null,m.CarbsGrams)
        }).ToList();
        return lists.SelectMany(x => x).Concat(UsdaFoodService.ExpectedNutrients).GroupBy(n => (n.Id, n.Unit)).Select(group =>
        {
            var known = group.Where(n => n.Amount.HasValue).ToList();
            return new NutrientAmount(group.Key.Id, group.First().Name, group.Key.Unit, null,
                known.Count == 0 ? null : known.Sum(n => n.Amount!.Value), known.Count, meals.Count);
        }).OrderBy(n => n.Id).ToList();
    }
}
