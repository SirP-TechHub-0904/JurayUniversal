using JurayUniversal.Application.Repository.NotifyRegister;
using JurayUniversal.Application.Services.AWS;
using JurayUniversal.Domain.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace JurayUniversal.Website.Areas.Content.Pages.WebSetting
{
    [Microsoft.AspNetCore.Authorization.Authorize(Roles = "mSuperAdmin,SubAdmin")]
    public class DesignSettingsModel : PageModel
    {
        private readonly JurayUniversal.Persistence.EF.SQL.DashboardDbContext _context;
        private readonly IConfiguration _config;
        private readonly IStorageService _storageService;
        private readonly IZeptoMailService _zeptoMailService;

        public DesignSettingsModel(
            JurayUniversal.Persistence.EF.SQL.DashboardDbContext context,
            IConfiguration config,
            IStorageService storageService,
            IZeptoMailService zeptoMailService)
        {
            _context = context;
            _config = config;
            _storageService = storageService;
            _zeptoMailService = zeptoMailService;
        }

        [BindProperty]
        public Setting Setting { get; set; }
        [BindProperty]
        public DataConfig DataConfig { get; set; }
        [BindProperty]
        public MisSetting MisSetting { get; set; } = new MisSetting();
        [BindProperty]
        public string? TestRecipientEmail { get; set; }

        public async Task<IActionResult> OnGetAsync()
        {
            Setting = await _context.Settings.FirstOrDefaultAsync();
            if (Setting == null)
            {
                return NotFound();
            }

            DataConfig = await _context.DataConfigs.FirstOrDefaultAsync();
            if (DataConfig == null)
            {
                return NotFound();
            }

            MisSetting = await _context.MisSettings.FirstOrDefaultAsync() ?? new MisSetting();
            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            var superupdate = await _context.DataConfigs.FirstOrDefaultAsync();
            if (superupdate == null)
            {
                return NotFound();
            }

            superupdate.DashboardCSS = DataConfig.DashboardCSS;
            superupdate.LayoutCSS = DataConfig.LayoutCSS;
            superupdate.LoginCSS = DataConfig.LoginCSS;
            superupdate.Configuration = DataConfig.Configuration;
            superupdate.RedirectTohttpswww = DataConfig.RedirectTohttpswww;
            superupdate.RedirectTohttps = DataConfig.RedirectTohttps;
            superupdate.LiveConfiguration = DataConfig.LiveConfiguration;
            superupdate.LayoutJavaScript = DataConfig.LayoutJavaScript;

            if (User.IsInRole("mSuperAdmin"))
            {
                superupdate.MailSender = DataConfig.MailSender;
                superupdate.OutlookServer = DataConfig.OutlookServer;
                superupdate.OutlookPort = DataConfig.OutlookPort;
                superupdate.OutlookUsername = DataConfig.OutlookUsername;
                superupdate.OutlookSecurity = DataConfig.OutlookSecurity;
                superupdate.OutlookSenderEmail = DataConfig.OutlookSenderEmail;
                superupdate.OutlookSSLEnable = DataConfig.OutlookSSLEnable;
                superupdate.OutlookUseDefaultCredentials = DataConfig.OutlookUseDefaultCredentials;

                superupdate.GoogleServer = DataConfig.GoogleServer;
                superupdate.GooglePort = DataConfig.GooglePort;
                superupdate.GoogleUsername = DataConfig.GoogleUsername;
                superupdate.GoogleSecurity = DataConfig.GoogleSecurity;
                superupdate.GoogleSenderEmail = DataConfig.GoogleSenderEmail;
                superupdate.GoogleSSLEnable = DataConfig.GoogleSSLEnable;
                superupdate.GoogleUseDefaultCredentials = DataConfig.GoogleUseDefaultCredentials;

                superupdate.WebmailServer = DataConfig.WebmailServer;
                superupdate.WebmailPort = DataConfig.WebmailPort;
                superupdate.WebmailUsername = DataConfig.WebmailUsername;
                superupdate.WebmailSecurity = DataConfig.WebmailSecurity;
                superupdate.WebmailSenderEmail = DataConfig.WebmailSenderEmail;
                superupdate.WebmailSSLEnable = DataConfig.WebmailSSLEnable;
                superupdate.WebmailUseDefaultCredentials = DataConfig.WebmailUseDefaultCredentials;

                superupdate.CCmails = DataConfig.CCmails;
                superupdate.BBmails = DataConfig.BBmails;

                // Save per-tenant ZeptoMail configuration (shared with new MIS settings)
                var misUpdate = await _context.MisSettings.FirstOrDefaultAsync();
                if (misUpdate == null)
                {
                    misUpdate = new MisSetting
                    {
                        EnableZeptoMail = MisSetting.EnableZeptoMail,
                        ZeptoMailApiKey = MisSetting.ZeptoMailApiKey?.Trim(),
                        ZeptoMailSenderEmail = MisSetting.ZeptoMailSenderEmail?.Trim(),
                        ZeptoMailSenderName = MisSetting.ZeptoMailSenderName?.Trim()
                    };
                    _context.MisSettings.Add(misUpdate);
                }
                else
                {
                    misUpdate.EnableZeptoMail = MisSetting.EnableZeptoMail;
                    misUpdate.ZeptoMailApiKey = MisSetting.ZeptoMailApiKey?.Trim();
                    misUpdate.ZeptoMailSenderEmail = MisSetting.ZeptoMailSenderEmail?.Trim();
                    misUpdate.ZeptoMailSenderName = MisSetting.ZeptoMailSenderName?.Trim();
                }
            }

            try
            {
                _context.Attach(superupdate).State = EntityState.Modified;
                await _context.SaveChangesAsync();
                TempData["success"] = "Configuration and ZeptoMail settings saved successfully.";
            }
            catch (Exception ex)
            {
                TempData["error"] = $"Failed to save settings: {ex.Message}";
            }

            return RedirectToPage("./DesignSettings");
        }

        public async Task<IActionResult> OnPostTestZeptoMailAsync()
        {
            if (string.IsNullOrWhiteSpace(TestRecipientEmail))
            {
                TempData["error"] = "Please enter a recipient email address to send a test email.";
                return RedirectToPage("./DesignSettings");
            }

            var (isSuccess, errorMessage) = await _zeptoMailService.SendEmailAsync(
                toEmail: TestRecipientEmail.Trim(),
                toName: "Test Recipient",
                subject: "ZeptoMail Configuration Test",
                htmlBody: "<h3>ZeptoMail is Working!</h3><p>Your tenant ZeptoMail configuration successfully delivered this test message.</p>");

            if (isSuccess)
            {
                TempData["success"] = $"Test email sent successfully to {TestRecipientEmail.Trim()} via ZeptoMail!";
            }
            else
            {
                TempData["error"] = $"Test email failed: {errorMessage}";
            }

            return RedirectToPage("./DesignSettings");
        }
    }
}
