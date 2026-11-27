using CalFit.Api.Data;
using CalFit.Api.DTOs;
using CalFit.Api.Models;
using Microsoft.AspNetCore.Identity;
using System.Net.Mail;

namespace CalFit.Api.Services
{
    public class UserService
    {
        private readonly CalFitDbContext _context;
        private readonly PasswordHasher<User> _passwordHasher = new();

        public UserService(CalFitDbContext context)
        {
            _context = context;
        }

        // Register a new user
        public User Register(RegisterRequest request)
        {

            if (request.Name.Trim().Length > 100)
            {
                throw new ArgumentException(
                    "Name cannot exceed 100 characters.");
            }

            if (string.IsNullOrWhiteSpace(request.Name))
            {
                throw new ArgumentException("Name is required.");
            }

            if (!IsValidEmail(request.Email))
            {
                throw new ArgumentException("Invalid email format.");
            }

            if (string.IsNullOrEmpty(request.Password) ||
                request.Password.Length < 8)
            {
                throw new ArgumentException(
                    "Password must be at least 8 characters long.");
            }

            string normalizedEmail =
                request.Email.Trim().ToLowerInvariant();

            bool emailExists = _context.Users.Any(user =>
                user.Email == normalizedEmail);

            if (emailExists)
            {
                throw new ArgumentException(
                    "An account with this email already exists.");
            }

            var user = new User
            {
                Name = request.Name.Trim(),
                Email = normalizedEmail,
                CreatedAt = DateTime.UtcNow
            };

            user.PasswordHash =
                _passwordHasher.HashPassword(
                    user,
                    request.Password);

            _context.Users.Add(user);
            _context.SaveChanges();

            return user;
        }

        // Login
        public User? Login(LoginRequest request)
        {
            if (request == null ||
                string.IsNullOrWhiteSpace(request.Email) ||
                string.IsNullOrEmpty(request.Password))
            {
                return null;
            }

            string normalizedEmail =
                request.Email.Trim().ToLowerInvariant();

            var user = _context.Users.FirstOrDefault(user =>
                user.Email == normalizedEmail);

            if (user == null)
            {
                return null;
            }

            var result =
                _passwordHasher.VerifyHashedPassword(
                    user,
                    user.PasswordHash,
                    request.Password);

            if (result == PasswordVerificationResult.Failed)
            {
                return null;
            }

            return user;
        }

        // Get user by ID
        public User? GetById(int id)
        {
            return _context.Users.FirstOrDefault(user =>
                user.Id == id);
        }

        // Update profile

        // Update profile information and nutrition goals
        public User? UpdateProfile(
            int id,
            UpdateProfileRequest request)
        {
            var user = GetById(id);

            if (user == null)
            {
                return null;
            }

            // Validate name
            if (string.IsNullOrWhiteSpace(request.Name))
            {
                throw new ArgumentException(
                    "Name is required.");
            }

            if (request.Name.Trim().Length > 100)
            {
                throw new ArgumentException(
                    "Name cannot exceed 100 characters.");
            }

            // Validate calorie goal
            if (request.CalorieGoal <= 0)
            {
                throw new ArgumentException(
                    "Calorie goal must be greater than 0.");
            }

            // Validate macro goals
            if (!double.IsFinite(request.ProteinGoal) ||
                !double.IsFinite(request.CarbsGoal) ||
                !double.IsFinite(request.FatGoal) ||
                request.ProteinGoal < 0 ||
                request.CarbsGoal < 0 ||
                request.FatGoal < 0)
            {
                throw new ArgumentException(
                    "Macro goals must be valid non-negative numbers.");
            }

            // Validate height (centimeters)
            if (request.HeightCm.HasValue)
            {
                if (!double.IsFinite(request.HeightCm.Value) ||
                    request.HeightCm.Value < 50 ||
                    request.HeightCm.Value > 250)
                {
                    throw new ArgumentException(
                        "Height must be between 50 and 250 cm.");
                }
            }

            // Validate weight (kilograms)
            if (request.WeightKg.HasValue)
            {
                if (!double.IsFinite(request.WeightKg.Value) ||
                    request.WeightKg.Value < 10 ||
                    request.WeightKg.Value > 500)
                {
                    throw new ArgumentException(
                        "Weight must be between 10 and 500 kg.");
                }
            }

            // Save profile information
            user.Name = request.Name.Trim();

            user.HeightCm = request.HeightCm;
            user.WeightKg = request.WeightKg;

            // Preserve nutrition goals from the request
            user.CalorieGoal = request.CalorieGoal;
            user.ProteinGoal = request.ProteinGoal;
            user.CarbsGoal = request.CarbsGoal;
            user.FatGoal = request.FatGoal;

            _context.SaveChanges();

            return user;
        }


        // Email validation
        private bool IsValidEmail(string email)
        {
            try
            {
                var address = new MailAddress(email);

                return address.Address ==
                       email.Trim();
            }
            catch
            {
                return false;
            }
        }
    }
}