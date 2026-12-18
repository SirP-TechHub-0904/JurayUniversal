using System.Threading.Tasks;

namespace JurayUniversal.Application.Repository.NotifyRegister
{
    public interface IZeptoMailService
    {
        Task<(bool IsSuccess, string ErrorMessage)> SendEmailAsync(string toEmail, string toName, string subject, string htmlBody, string trackingGuid);
        Task<(bool IsSuccess, string ErrorMessage)> SendEmailAsync(string toEmail, string toName, string subject, string htmlBody, string? cc = null, string? bcc = null, string? fromEmailOverride = null, string? trackingGuid = null);
    }
}
