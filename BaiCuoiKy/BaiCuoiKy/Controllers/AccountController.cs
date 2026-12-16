using BaiCuoiKy.Models;
using BaiCuoiKy.Models.ViewModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Net.Mail;
using System.Net;
using BaiCuoiKy.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BaiCuoiKy.Controllers
{
    public class AccountController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly SecurityAnomalyDetector _securityDetector;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ILogger<AccountController> _logger;

        public AccountController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            RoleManager<IdentityRole> roleManager,
            SecurityAnomalyDetector securityDetector,
            IHttpContextAccessor httpContextAccessor,
            ILogger<AccountController> logger)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _roleManager = roleManager;
            _securityDetector = securityDetector;
            _httpContextAccessor = httpContextAccessor;
            _logger = logger;
        }

        // =========================
        // REGISTER, LOGIN, LOGOUT
        // =========================
        [HttpGet]
        public IActionResult Register()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            model.SelectedRole = "User";
            ModelState.Remove("SelectedRole");
            if (!ModelState.IsValid) return View(model);

            var user = new ApplicationUser
            {
                UserName = model.Email,
                Email = model.Email,
                FullName = model.FullName,
                PhoneNumber = model.PhoneNumber,
                Address = model.Address ?? string.Empty
            };

            var result = await _userManager.CreateAsync(user, model.Password);

            if (result.Succeeded)
            {
                if (!await _roleManager.RoleExistsAsync("User"))
                    await _roleManager.CreateAsync(new IdentityRole("User"));

                await _userManager.AddToRoleAsync(user, "User");
                await _signInManager.SignInAsync(user, isPersistent: false);
                return RedirectToAction("Index", "Home");
            }

            foreach (var error in result.Errors) ModelState.AddModelError("", error.Description);
            return View(model);
        }

        [HttpGet]
        public IActionResult Login() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var accountBeforeLogin = await _userManager.FindByEmailAsync(model.Email);
            var wasAlreadyLockedOut = accountBeforeLogin?.LockoutEnd is DateTimeOffset lockoutEndBeforeLogin &&
                lockoutEndBeforeLogin > DateTimeOffset.UtcNow;

            var result = await _signInManager.PasswordSignInAsync(
                model.Email,
                model.Password,
                model.RememberMe,
                false // The application applies its day/night policy from the security log.
            );

            var ip = _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            try
            {
                await _securityDetector.RecordLoginAsync(model.Email, ip, result.Succeeded, "/Account/Login", wasAlreadyLockedOut);
            }
            catch (Exception exception) when (
                exception is InvalidOperationException or DbUpdateException or NpgsqlException or ArgumentException)
            {
                _logger.LogError(exception, "Could not record the login security event for account {Account}.",
                    SecurityAnomalyDetector.MaskAccount(model.Email));
                if (!result.Succeeded)
                    ModelState.AddModelError("", "Không thể hoàn tất kiểm tra bảo mật. Vui lòng thử lại sau.");
            }

            if (result.Succeeded)
            {
                var user = await _userManager.FindByEmailAsync(model.Email);

                // Xóa lý do phạt cũ đi khi đã đăng nhập thành công
                if (user is not null)
                {
                    var claims = await _userManager.GetClaimsAsync(user);
                    var reasonClaim = claims.FirstOrDefault(c => c.Type == "ai:security:lockout_reason");
                    if (reasonClaim is not null)
                    {
                        var claimResult = await _userManager.RemoveClaimAsync(user, reasonClaim);
                        if (!claimResult.Succeeded)
                            _logger.LogWarning("Could not clear the previous lockout reason for account {UserId}: {Errors}",
                                user.Id, string.Join("; ", claimResult.Errors.Select(error => error.Code)));
                    }
                }

                if (user != null && await _userManager.IsInRoleAsync(user, "Admin"))
                {
                    return RedirectToAction("Dashboard", "Admin", new { section = "overview" });
                }

                if (user != null && await _userManager.IsInRoleAsync(user, "Khachthue"))
                {
                    return RedirectToAction("Dashboard", "Khachthue");
                }

                return RedirectToAction("Index", "Home");
            }

            var userForLockout = await _userManager.FindByEmailAsync(model.Email);
            var lockoutEnd = userForLockout?.LockoutEnd ?? accountBeforeLogin?.LockoutEnd;
            if (result.IsLockedOut ||
                (lockoutEnd.HasValue && lockoutEnd.Value > DateTimeOffset.UtcNow))
            {
                System.Collections.Generic.IList<System.Security.Claims.Claim> claims = userForLockout is null
                    ? Array.Empty<System.Security.Claims.Claim>()
                    : await _userManager.GetClaimsAsync(userForLockout);
                var reasonText = claims.FirstOrDefault(c => c.Type == "ai:security:lockout_reason")?.Value;
                var message = lockoutEnd.HasValue && lockoutEnd.Value > DateTimeOffset.UtcNow
                    ? $"Tài khoản đang tạm khóa đến {lockoutEnd.Value.ToLocalTime():dd/MM/yyyy HH:mm}."
                    : "Tài khoản đang tạm khóa. Vui lòng thử lại sau.";

                if (!string.IsNullOrEmpty(reasonText))
                {
                    message = $"{reasonText} {message}";
                }

                ModelState.AddModelError("", message);
            }
            else
            {
                ModelState.AddModelError("", "Email hoặc mật khẩu không đúng");
            }
            return View(model);
        }

        [HttpPost]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            return RedirectToAction("Login");
        }

        // =========================
        // PROFILE
        // =========================
        [Authorize]
        public async Task<IActionResult> Profile()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login");
            var roles = await _userManager.GetRolesAsync(user);
            var model = new UserProfileViewModel
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email,
                Address = user.Address,
                PhoneNumber = user.PhoneNumber,
                RoleName = roles.FirstOrDefault() ?? "Thành viên"
            };
            return View(model);
        }

        [HttpPost]
        [Authorize]
        public async Task<IActionResult> UpdateProfile(UserProfileViewModel model)
        {
            var user = await _userManager.FindByIdAsync(model.Id);
            if (user == null) return NotFound();
            user.FullName = model.FullName;
            user.Address = model.Address;
            user.PhoneNumber = model.PhoneNumber;
            var result = await _userManager.UpdateAsync(user);
            if (result.Succeeded)
            {
                TempData["Message"] = "Cập nhật thông tin thành công!";
                return RedirectToAction("Profile");
            }
            return View("Profile", model);
        }

        // =========================
        // FORGOT PASSWORD
        // =========================
        [HttpGet]
        public IActionResult ForgotPassword() => View();

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
        {
            if (ModelState.IsValid)
            {
                var user = await _userManager.FindByEmailAsync(model.Email);
                if (user != null)
                {
                    var token = await _userManager.GeneratePasswordResetTokenAsync(user);
                    var callbackUrl = Url.Action("ResetPassword", "Account", new { token, email = model.Email }, Request.Scheme);

                    try
                    {
                        var fromAddress = new MailAddress("hoangnam01645994528@gmail.com", "House88 Hỗ trợ");
                        var toAddress = new MailAddress(model.Email);
                        string fromPassword = "sslu ezce txez krua";

                        var smtp = new SmtpClient
                        {
                            Host = "smtp.gmail.com",
                            Port = 587,
                            EnableSsl = true,
                            DeliveryMethod = SmtpDeliveryMethod.Network,
                            UseDefaultCredentials = false,
                            Credentials = new NetworkCredential(fromAddress.Address, fromPassword)
                        };

                        using (var message = new MailMessage(fromAddress, toAddress)
                        {
                            Subject = "Đặt lại mật khẩu - House88",
                            Body = $"Chào bạn, vui lòng nhấn vào link sau để đổi mật khẩu: <a href='{callbackUrl}'>Nhấn vào đây</a>",
                            IsBodyHtml = true
                        })
                        {
                            await smtp.SendMailAsync(message);
                        }
                    }
                    catch (Exception ex)
                    {
                        ModelState.AddModelError("", "Lỗi gửi mail: " + ex.Message);
                        return View(model);
                    }
                }
                return RedirectToAction("ForgotPasswordConfirmation");
            }
            return View(model);
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult ForgotPasswordConfirmation() => View();

        // =========================
        // RESET PASSWORD
        // =========================
        [HttpGet]
        [AllowAnonymous]
        public IActionResult ResetPassword(string token, string email)
        {
            if (token == null || email == null) return RedirectToAction("Login");
            return View(new ResetPasswordViewModel { Token = token, Email = email });
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var user = await _userManager.FindByEmailAsync(model.Email);
            if (user == null) return RedirectToAction("Login");

            var result = await _userManager.ResetPasswordAsync(user, model.Token, model.Password);
            if (result.Succeeded)
            {
                TempData["Message"] = "Đổi mật khẩu thành công!";
                return RedirectToAction("Login");
            }

            foreach (var error in result.Errors) ModelState.AddModelError("", error.Description);
            return View(model);
        }

        // =========================
        // CHANGE PASSWORD
        // =========================
        [HttpGet]
        [Authorize]
        public IActionResult ChangePassword()
        {
            return View();
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login");

            var result = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);

            if (result.Succeeded)
            {
                await _signInManager.RefreshSignInAsync(user);
                TempData["Message"] = "Đổi mật khẩu thành công!";
                return RedirectToAction("Profile");
            }

            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
            return View(model);
        }
    }
}
