using JurayUniversal.Application.Dtos.NotifyDtos;
using JurayUniversal.Application.Services;
using JurayUniversal.Domain.Models;
using JurayUniversal.Persistence.EF.SQL;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System;
using System.Net;
using System.Net.Mail;
using System.Threading.Tasks;

namespace JurayUniversal.Application.Repository.NotifyRegister
{
    public class EmailSendService : IEmailSendService
    {
        private readonly DashboardDbContext _context;
        private readonly LoggerLibrary _logger;
        private readonly UserManager<Profile> _userManager;
        private readonly IZeptoMailService _zeptoMailService;

        public EmailSendService(
            DashboardDbContext context,
            LoggerLibrary logger,
            UserManager<Profile> userManager,
            IZeptoMailService zeptoMailService)
        {
            _context = context;
            _logger = logger;
            _userManager = userManager;
            _zeptoMailService = zeptoMailService;
        }

        public async Task<bool> SendEmailWithResult(string name, string to, string cc, string bcc, string subject, string body)
        {
            return await SendCoreAsync(fromOverride: null, name, to, cc, bcc, subject, body);
        }

        public async Task SendEmail(string name, string to, string cc, string bcc, string subject, string body)
        {
            await SendCoreAsync(fromOverride: null, name, to, cc, bcc, subject, body);
        }

        public async Task SendEmailPostmaster(string name, string to, string cc, string bcc, string subject, string body)
        {
            await SendCoreAsync(fromOverride: null, name, to, cc, bcc, subject, body);
        }

        public async Task<bool> SendEmailPostmasterReturn(string name, string to, string cc, string bcc, string subject, string body)
        {
            return await SendCoreAsync(fromOverride: null, name, to, cc, bcc, subject, body);
        }

        public async Task SendEmailPostmasterAddFrom(string from, string name, string to, string cc, string bcc, string subject, string body)
        {
            await SendCoreAsync(fromOverride: from, name, to, cc, bcc, subject, body);
        }

        private async Task<bool> SendCoreAsync(string? fromOverride, string name, string to, string cc, string bcc, string subject, string body)
        {
            if (string.IsNullOrWhiteSpace(to))
            {
                return false;
            }

            var settings = await _context.SuperSettings.AsNoTracking().FirstOrDefaultAsync();
            var normalsettings = await _context.Settings.AsNoTracking().FirstOrDefaultAsync();
            var misSettings = await _context.MisSettings.AsNoTracking().FirstOrDefaultAsync();
            var companyName = settings?.CompanyName ?? "Portal";
            var companyLogo = settings?.CompanyLogoUrl ?? "";
            var companyEmail = normalsettings?.EmailOne ?? "";
            var websiteLink = !string.IsNullOrWhiteSpace(settings?.CompanyWebsiteLink) ? settings.CompanyWebsiteLink : "#";

            string emailTemplate = @"
<!DOCTYPE html>
<html lang=""en"">
<head>
    <meta charset=""UTF-8"">
    <meta name=""viewport"" content=""width=device-width, initial-scale=1.0"">
    <title>//CompanyName//</title>
</head>
<body style=""font-family: Arial, sans-serif; margin: 0; padding: 0;"">
    <table role=""presentation"" cellspacing=""0"" cellpadding=""0"" width=""100%"" style=""border-collapse: collapse;"">
        <tr>
            <td style=""padding: 20px 0; text-align: center;"">
                <img src=""//YOUR_LOGO_URL//"" alt=""//CompanyName//"" width=""200"" style=""display: inline-block;"">
            </td>
        </tr>
        <tr>
            <td style=""background-color: #f4f4f4; padding: 20px;"">
                <h4 style=""color: #333333;"">//Subject//</h4>
                <h2 style=""color: #333333;"">Hello //Recipient_Name//,</h2>
                <p style=""color: #666666;"">
                    //Body//
                </p>
            </td>
        </tr>
        <tr>
            <td style=""background-color: #333333; color: #ffffff; padding: 10px; text-align: center;"">
                <p>&copy; //Date// //CompanyName// | Contact us at: <a href=""mailto://CompanyEmail//"" style=""color: #ffffff; text-decoration: none;"">//CompanyEmail//</a></p>
                <p><a href=""//WebsiteLink//"" style=""color: #ffffff; text-decoration: none;"">//WebsiteLink//</a></p>
            </td>
        </tr>
    </table>
</body>
</html>";

            emailTemplate = emailTemplate
                .Replace("//CompanyName//", companyName)
                .Replace("//YOUR_LOGO_URL//", companyLogo)
                .Replace("//Subject//", subject ?? "")
                .Replace("//Body//", body ?? "")
                .Replace("//CompanyEmail//", companyEmail)
                .Replace("//WebsiteLink//", websiteLink)
                .Replace("//Date//", DateTime.UtcNow.Year.ToString())
                .Replace("//Recipient_Name//", name ?? "");

            // 1. Primary: Tenant ZeptoMail configuration (MisSettings)
            if (misSettings != null && misSettings.EnableZeptoMail && !string.IsNullOrWhiteSpace(misSettings.ZeptoMailApiKey))
            {
                var (isSuccess, errorMessage) = await _zeptoMailService.SendEmailAsync(
                    toEmail: to,
                    toName: name,
                    subject: subject,
                    htmlBody: emailTemplate,
                    cc: cc,
                    bcc: bcc,
                    fromEmailOverride: fromOverride);

                if (isSuccess)
                {
                    return true;
                }

                _logger.Log($"ZeptoMail failed for {companyName} ({to}): {errorMessage}");
            }

            // 2. Fallback: Tenant SMTP configuration (DataConfig)
            var settingconfig = await _context.DataConfigs.AsNoTracking().FirstOrDefaultAsync();
            if (settingconfig == null)
            {
                _logger.Log($"Email send failed for {companyName}: neither ZeptoMail nor DataConfig SMTP is configured.");
                return false;
            }

            try
            {
                string? smtpServer = null;
                int smtpPort = 587;
                string? smtpUsername = null;
                string? smtpPassword = null;
                string? senderEmail = null;
                bool enableSsl = true;
                bool useDefaultCreds = false;

                if (settingconfig.MailSender == Domain.Enum.Enum.MailSender.Outlook)
                {
                    smtpServer = settingconfig.OutlookServer;
                    smtpPort = settingconfig.OutlookPort > 0 ? settingconfig.OutlookPort : 587;
                    smtpUsername = settingconfig.OutlookUsername;
                    smtpPassword = settingconfig.OutlookSecurity;
                    senderEmail = settingconfig.OutlookSenderEmail;
                    enableSsl = settingconfig.OutlookSSLEnable;
                    useDefaultCreds = settingconfig.OutlookUseDefaultCredentials;
                }
                else if (settingconfig.MailSender == Domain.Enum.Enum.MailSender.Google)
                {
                    smtpServer = settingconfig.GoogleServer;
                    smtpPort = settingconfig.GooglePort > 0 ? settingconfig.GooglePort : 587;
                    smtpUsername = settingconfig.GoogleUsername;
                    smtpPassword = settingconfig.GoogleSecurity;
                    senderEmail = settingconfig.GoogleSenderEmail;
                    enableSsl = settingconfig.GoogleSSLEnable;
                    useDefaultCreds = settingconfig.GoogleUseDefaultCredentials;
                }
                else if (settingconfig.MailSender == Domain.Enum.Enum.MailSender.Webmail)
                {
                    smtpServer = settingconfig.WebmailServer;
                    smtpPort = settingconfig.WebmailPort > 0 ? settingconfig.WebmailPort : 587;
                    smtpUsername = settingconfig.WebmailUsername;
                    smtpPassword = settingconfig.WebmailSecurity;
                    senderEmail = settingconfig.WebmailSenderEmail;
                    enableSsl = settingconfig.WebmailSSLEnable;
                    useDefaultCreds = settingconfig.WebmailUseDefaultCredentials;
                }

                if (string.IsNullOrWhiteSpace(smtpServer) || string.IsNullOrWhiteSpace(senderEmail))
                {
                    _logger.Log($"SMTP fallback skipped for {companyName}: SMTP server or sender email is empty.");
                    return false;
                }

                using var client = new SmtpClient(smtpServer, smtpPort);
                client.EnableSsl = enableSsl;
                client.UseDefaultCredentials = useDefaultCreds;
                if (!useDefaultCreds && !string.IsNullOrWhiteSpace(smtpUsername))
                {
                    client.Credentials = new NetworkCredential(smtpUsername, smtpPassword ?? "");
                }

                using var message = new MailMessage();
                var fromAddress = !string.IsNullOrWhiteSpace(fromOverride) ? fromOverride.Trim() : senderEmail.Trim();
                message.From = new MailAddress(fromAddress, settingconfig.DisplayName ?? companyName);
                message.To.Add(new MailAddress(to.Trim()));

                if (!string.IsNullOrWhiteSpace(cc))
                {
                    foreach (var ccEmail in cc.Split(',', StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (!string.IsNullOrWhiteSpace(ccEmail))
                            message.CC.Add(ccEmail.Trim());
                    }
                }

                if (!string.IsNullOrWhiteSpace(bcc))
                {
                    foreach (var bccEmail in bcc.Split(',', StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (!string.IsNullOrWhiteSpace(bccEmail))
                            message.Bcc.Add(bccEmail.Trim());
                    }
                }

                message.Subject = subject ?? "";
                message.Body = emailTemplate;
                message.IsBodyHtml = true;

                await client.SendMailAsync(message);
                return true;
            }
            catch (Exception ex)
            {
                _logger.Log($"SMTP send failed for {companyName} ({to}): {ex}");
                return false;
            }
        }
    }
}
