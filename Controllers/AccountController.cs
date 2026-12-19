using FoodRescue.Models;
using FoodRescue.Models.ViewModels;
using FoodRescue.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace FoodRescue.Controllers;

public class AccountController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IEmailService _emailService;
    private readonly ILogger<AccountController> _logger;

    public AccountController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IEmailService emailService,
        ILogger<AccountController> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _emailService = emailService;
        _logger = logger;
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Register(string? role)
    {
        var chosenRole = string.Equals(role, FoodConstants.Roles.Shopkeeper, StringComparison.OrdinalIgnoreCase)
            ? FoodConstants.Roles.Shopkeeper
            : FoodConstants.Roles.Customer;

        return View(new RegisterViewModel { Role = chosenRole });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        // Strictly allow only Customer or Shopkeeper on public registration
        if (model.Role != FoodConstants.Roles.Customer && model.Role != FoodConstants.Roles.Shopkeeper)
        {
            ModelState.AddModelError(nameof(model.Role), "Invalid account role selected.");
        }

        if (model.Role == FoodConstants.Roles.Shopkeeper)
        {
            if (string.IsNullOrWhiteSpace(model.ShopName))
                ModelState.AddModelError(nameof(model.ShopName), "Shop name is required for shopkeeper accounts.");
            if (string.IsNullOrWhiteSpace(model.ShopAddress))
                ModelState.AddModelError(nameof(model.ShopAddress), "Pickup address is required for shopkeeper accounts.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var existingUser = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (existingUser != null)
        {
            ModelState.AddModelError(nameof(model.Email), "An account with this email already exists.");
            return View(model);
        }

        var user = new ApplicationUser
        {
            UserName = model.Email.Trim(),
            Email = model.Email.Trim(),
            FullName = model.FullName.Trim(),
            Role = model.Role,
            ShopName = model.Role == FoodConstants.Roles.Shopkeeper ? model.ShopName?.Trim() : null,
            ShopAddress = model.Role == FoodConstants.Roles.Shopkeeper ? model.ShopAddress?.Trim() : null,
            IsActive = true,
            EmailConfirmed = false,
            CreatedAt = DateTime.UtcNow
        };

        var createResult = await _userManager.CreateAsync(user, model.Password);
        if (!createResult.Succeeded)
        {
            foreach (var err in createResult.Errors)
            {
                ModelState.AddModelError(string.Empty, err.Description);
            }
            return View(model);
        }

        await _userManager.AddToRoleAsync(user, model.Role);

        try
        {
            await _emailService.GenerateAndSendOtpAsync(user, "Registration");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send Gmail registration OTP to {Email}", user.Email);
            await _userManager.DeleteAsync(user);
            ModelState.AddModelError(string.Empty, $"Could not send OTP email: {ex.Message}");
            return View(model);
        }

        TempData["InfoMessage"] = $"A 6-digit verification code was sent to {user.Email}.";
        return RedirectToAction(nameof(VerifyOtp), new { userId = user.Id, purpose = "Registration" });
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (user == null || await _userManager.IsInRoleAsync(user, FoodConstants.Roles.Admin))
        {
            // Do not expose Admin accounts via the public login endpoint
            ModelState.AddModelError(string.Empty, "Invalid email or password.");
            return View(model);
        }

        if (!user.IsActive)
        {
            ModelState.AddModelError(string.Empty, "Your account has been disabled by platform moderation.");
            return View(model);
        }

        var passwordValid = await _userManager.CheckPasswordAsync(user, model.Password);
        if (!passwordValid)
        {
            ModelState.AddModelError(string.Empty, "Invalid email or password.");
            return View(model);
        }

        try
        {
            await _emailService.GenerateAndSendOtpAsync(user, "SignIn");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send Gmail sign-in OTP to {Email}", user.Email);
            ModelState.AddModelError(string.Empty, $"Unable to send verification email: {ex.Message}");
            return View(model);
        }

        TempData["InfoMessage"] = $"We sent a 6-digit sign-in OTP to {user.Email}.";
        return RedirectToAction(nameof(VerifyOtp), new
        {
            userId = user.Id,
            purpose = "SignIn",
            returnUrl = model.ReturnUrl
        });
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> VerifyOtp(string userId, string purpose = "SignIn", string? returnUrl = null)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            return RedirectToAction(nameof(Login));
        }

        return View(new VerifyEmailOtpViewModel
        {
            UserId = user.Id,
            Email = user.Email!,
            Purpose = purpose,
            ReturnUrl = returnUrl
        });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyOtp(VerifyEmailOtpViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.FindByIdAsync(model.UserId);
        if (user == null || !user.IsActive)
        {
            ModelState.AddModelError(string.Empty, "Account unavailable.");
            return View(model);
        }

        bool isValidOtp = await _emailService.ValidateOtpAsync(user.Id, model.OtpCode, model.Purpose);
        if (!isValidOtp)
        {
            ModelState.AddModelError(nameof(model.OtpCode), "Invalid or expired 6-digit OTP. Please try again or resend.");
            return View(model);
        }

        if (!user.EmailConfirmed)
        {
            user.EmailConfirmed = true;
            await _userManager.UpdateAsync(user);
        }

        await _signInManager.SignInAsync(user, isPersistent: false);

        if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
        {
            return Redirect(model.ReturnUrl);
        }

        if (await _userManager.IsInRoleAsync(user, FoodConstants.Roles.Admin))
            return RedirectToAction("Index", "Admin");

        if (await _userManager.IsInRoleAsync(user, FoodConstants.Roles.Shopkeeper))
            return RedirectToAction("Index", "Shopkeeper");

        return RedirectToAction("Index", "Customer");
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResendOtp(string userId, string purpose, string? returnUrl)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            return RedirectToAction(nameof(Login));
        }

        try
        {
            await _emailService.GenerateAndSendOtpAsync(user, purpose);
            TempData["SuccessMessage"] = $"A new 6-digit verification code was sent to {user.Email}.";
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = $"Failed to resend email OTP: {ex.Message}";
        }

        return RedirectToAction(nameof(VerifyOtp), new { userId, purpose, returnUrl });
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccessDenied()
    {
        return View();
    }
}
