using JurayUniversal.Application.Repository.NotifyRegister;
using Microsoft.AspNetCore.Identity.UI.Services;
using System.Threading.Tasks;

namespace JurayUniversal.Website.Services
{
    /// <summary>
    /// Bridges ASP.NET Core Identity's IEmailSender to the unified per-tenant IEmailSendService
    /// (ZeptoMail primary via MisSettings, with DataConfig SMTP fallback).
    /// </summary>
    public class IdentityEmailSenderAdapter : IEmailSender
    {
        private readonly IEmailSendService _emailSendService;

        public IdentityEmailSenderAdapter(IEmailSendService emailSendService)
        {
            _emailSendService = emailSendService;
        }

        public async Task SendEmailAsync(string email, string subject, string htmlMessage)
        {
            await _emailSendService.SendEmailWithResult(
                name: email,
                to: email,
                cc: string.Empty,
                bcc: string.Empty,
                subject: subject,
                body: htmlMessage);
        }
    }
}
