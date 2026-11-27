
using CalFit.Api.Models;
using CalFit.Api.DTOs;
using CalFit.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace CalFit.Api.Services;

public class MealService
{
    private readonly CalFitDbContext _context;

    public MealService(CalFitDbContext context)
    {
        _context = context;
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
    public Meal Add(
        CreateMealRequest request,
        int userId)
    {
        if (string.IsNullOrWhiteSpace(request.FoodName))
            throw new ArgumentException(
                "Food name cannot be empty.");

        if (!double.IsFinite(request.WeightGrams) ||
    request.WeightGrams < 0)
        {
            throw new ArgumentException("Weight must be greater than 0");
        }

        if (request.Calories <= 0)
            throw new ArgumentException(
                "Calories must be greater than 0.");

        var meal = new Meal
        {
            UserId = userId,
            FoodName = request.FoodName.Trim(),
            MealType = request.MealType,
            WeightGrams = request.WeightGrams,
            Calories = request.Calories,
            ProteinGrams = request.ProteinGrams,
            CarbsGrams = request.CarbsGrams,
            FatGrams = request.FatGrams,
            CreateAT = DateTime.UtcNow
        };

        _context.Meals.Add(meal);
        _context.SaveChanges();

        return meal;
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
