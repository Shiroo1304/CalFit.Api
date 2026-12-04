
using CalFit.Api.Models;
using CalFit.Api.DTOs;
using CalFit.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace CalFit.Api.Services;

public class MealService
{
    private readonly CalFitDbContext _context;
    private readonly UsdaFoodService _usda;
    private readonly NutritionEstimateProtector _estimates;

    public MealService(CalFitDbContext context, UsdaFoodService usda, NutritionEstimateProtector estimates)
    {
        _context = context; _usda = usda; _estimates = estimates;
    }

    // All meals for one user.
    public List<Meal> GetAll(int userId)
    {
        return _context.Meals
            .AsNoTracking()
            .Where(m => m.UserId == userId)
            .OrderByDescending(m => m.CreateAT)
            .ToList();
    }

    // Meals for a selected local calendar date.
    public List<Meal> GetByDate(
        int userId,
        DateOnly date,
        int offsetMinutes)
    {
        DateTime localStart = date.ToDateTime(
            TimeOnly.MinValue);

        DateTime utcStart = DateTime.SpecifyKind(
            localStart.AddMinutes(-offsetMinutes),
            DateTimeKind.Utc);

        DateTime utcEnd = utcStart.AddDays(1);

        return _context.Meals
            .AsNoTracking()
            .Where(m =>
                m.UserId == userId &&
                m.CreateAT >= utcStart &&
                m.CreateAT < utcEnd)
            .OrderByDescending(m => m.CreateAT)
            .ToList();
    }

    // Retained for compatibility with older code.
    public List<Meal> GetToday(int userId)
    {
        const int philippinesOffsetMinutes = 480;

        DateOnly today = DateOnly.FromDateTime(
            DateTime.UtcNow.AddMinutes(
                philippinesOffsetMinutes));

        return GetByDate(
            userId,
            today,
            philippinesOffsetMinutes);
    }

    // Save a meal.
    public async Task<Meal> AddAsync(CreateMealRequest request, int userId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.FoodName)) throw new ArgumentException("Food name cannot be empty.");
        if (!double.IsFinite(request.WeightGrams) || request.WeightGrams < 0 || request.WeightGrams > 10000)
            throw new ArgumentException("Invalid food weight.");
        if (request.ScanId != null && (string.IsNullOrWhiteSpace(request.ScanId) || request.ScanId.Length > 200 || request.ScanId.Any(char.IsControl)))
            throw new ArgumentException("Invalid robot scan ID.");
        if (request.ScanId != null)
        {
            var prior = await _context.Meals.AsNoTracking().FirstOrDefaultAsync(m => m.UserId == userId && m.ScanId == request.ScanId, ct);
            if (prior != null) return SameSubmission(prior, request, userId);
        }
        NutritionSnapshot? nutrition = null;
        if (!string.IsNullOrWhiteSpace(request.AnalysisToken))
            nutrition = _estimates.Read(request.AnalysisToken, userId.ToString(), true).Scale(request.WeightGrams);
        else if (request.FdcId.HasValue)
        {
            // Never trust client-supplied nutrient totals or reference values.
            nutrition = (await _usda.GetAsync(request.FdcId.Value, ct)).Scale(request.WeightGrams);
        }
        else
        {
            if (request.ScanId != null) throw new ArgumentException("Analyze this robot scan before saving.");
            if (request.Calories <= 0 || new[] { request.ProteinGrams, request.CarbsGrams, request.FatGrams }.Any(x => !double.IsFinite(x) || x < 0))
                throw new ArgumentException("Enter positive calories and valid nonnegative macros.");
        }
        var meal = new Meal
        {
            UserId = userId, ScanId = request.ScanId, FoodName = request.FoodName.Trim(), MealType = request.MealType,
            WeightGrams = request.WeightGrams, Nutrition = nutrition,
            Calories = nutrition == null ? request.Calories : (int)Math.Round(nutrition.Value(1008, "kcal") ?? 0),
            ProteinGrams = nutrition == null ? request.ProteinGrams : nutrition.Value(1003, "g") ?? 0,
            CarbsGrams = nutrition == null ? request.CarbsGrams : nutrition.Value(1005, "g") ?? 0,
            FatGrams = nutrition == null ? request.FatGrams : nutrition.Value(1004, "g") ?? 0,
            CreateAT = DateTime.UtcNow
        };
        _context.Meals.Add(meal);
        try { await _context.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (request.ScanId != null && ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
        {
            _context.Entry(meal).State = EntityState.Detached;
            var existing = await _context.Meals.AsNoTracking().SingleAsync(m => m.UserId == userId && m.ScanId == request.ScanId, ct);
            return SameSubmission(existing, request, userId);
        }
        return meal;
    }
    private Meal SameSubmission(Meal prior, CreateMealRequest request, int userId)
    {
        bool sameReference = request.AnalysisToken != null
            ? prior.Nutrition?.EstimateId == _estimates.Read(request.AnalysisToken, userId.ToString(), false).EstimateId
            : prior.Nutrition?.FdcId == request.FdcId;
        if (prior.WeightGrams != request.WeightGrams || !sameReference
            || prior.FoodName != request.FoodName.Trim() || prior.MealType != request.MealType)
            throw new ScanConflictException("This scan was already saved with different meal details.");
        return prior;
    }

    // Delete a meal belonging to the current user.
    public bool Delete(int mealId, int userId)
    {
        var meal = _context.Meals.FirstOrDefault(
            m => m.Id == mealId &&
                 m.UserId == userId);

        if (meal == null)
            return false;

        _context.Meals.Remove(meal);
        _context.SaveChanges();

        return true;
    }
}

public sealed class ScanConflictException(string message) : Exception(message);
