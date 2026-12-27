// קובץ זה מנהל את לוגיקת ההתחברות של Identity (שליחה ל-SignInManager) עם הודעות ולידציה ושגיאה בעברית בלי לשנות את מנגנון ההרשאות
#nullable disable

using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace OriyaCakes.Areas.Identity.Pages.Account
{
    public class LoginModel : PageModel
    {
        private readonly SignInManager<IdentityUser> _signInManager;
        private readonly ILogger<LoginModel> _logger;

        public LoginModel(SignInManager<IdentityUser> signInManager, ILogger<LoginModel> logger)
        {
            _signInManager = signInManager;
            _logger = logger;
        }

        [BindProperty]
        public InputModel Input { get; set; }

        public IList<AuthenticationScheme> ExternalLogins { get; set; }

        public string ReturnUrl { get; set; }

        [TempData]
        public string ErrorMessage { get; set; }

        public class InputModel
        {
            [Required(ErrorMessage = "יש להזין כתובת אימייל.")]
            [EmailAddress(ErrorMessage = "כתובת האימייל אינה תקינה.")]
            [Display(Name = "אימייל")]
            public string Email { get; set; }

            [Required(ErrorMessage = "יש להזין סיסמה.")]
            [DataType(DataType.Password)]
            [Display(Name = "סיסמה")]
            public string Password { get; set; }

            [Display(Name = "זכור אותי")]
            public bool RememberMe { get; set; }
        }

        public async Task OnGetAsync(string returnUrl = null)
        {
            if (!string.IsNullOrEmpty(ErrorMessage))
            {
                ModelState.AddModelError(string.Empty, ErrorMessage);
            }

            returnUrl ??= Url.Content("~/");

            // ניקוי עוגיית התחברות חיצונית קודמת לשמירה על תהליך התחברות נקי
            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);

            ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();

            ReturnUrl = returnUrl;
        }

        public async Task<IActionResult> OnPostAsync(string returnUrl = null)
        {
            returnUrl ??= Url.Content("~/");

            ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();

            if (ModelState.IsValid)
            {
                var result = await _signInManager.PasswordSignInAsync(Input.Email, Input.Password, Input.RememberMe, lockoutOnFailure: false);
                if (result.Succeeded)
                {
                    _logger.LogInformation("User logged in.");
                    return LocalRedirect(returnUrl);
                }
                if (result.RequiresTwoFactor)
                {
                    return RedirectToPage("./LoginWith2fa", new { ReturnUrl = returnUrl, RememberMe = Input.RememberMe });
                }
                if (result.IsLockedOut)
                {
                    _logger.LogWarning("User account locked out.");
                    ModelState.AddModelError(string.Empty, "החשבון נחסם זמנית עקב ריבוי ניסיונות. נסו שוב מאוחר יותר.");
                    return Page();
                }

                ModelState.AddModelError(string.Empty, "פרטי ההתחברות שגויים. בדקו את האימייל והסיסמה ונסו שוב.");
            }

            return Page();
        }
    }
}
