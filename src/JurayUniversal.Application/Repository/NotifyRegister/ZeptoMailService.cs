using JurayUniversal.Domain.Models;
using JurayUniversal.Persistence.EF.SQL;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace JurayUniversal.Application.Repository.NotifyRegister
{
    public class ZeptoMailService : IZeptoMailService
    {
        private readonly HttpClient _httpClient;
        private readonly DashboardDbContext _context;

        public ZeptoMailService(HttpClient httpClient, DashboardDbContext context)
        {
            _httpClient = httpClient;
            _context = context;
        }

        public Task<(bool IsSuccess, string ErrorMessage)> SendEmailAsync(string toEmail, string toName, string subject, string htmlBody, string trackingGuid)
        {
            return SendEmailAsync(toEmail, toName, subject, htmlBody, cc: null, bcc: null, fromEmailOverride: null, trackingGuid: trackingGuid);
        }

        public async Task<(bool IsSuccess, string ErrorMessage)> SendEmailAsync(
            string toEmail,
            string toName,
            string subject,
            string htmlBody,
            string? cc = null,
            string? bcc = null,
            string? fromEmailOverride = null,
            string? trackingGuid = null)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(toEmail))
                {
                    return (false, "Recipient email address is required.");
                }

                var settings = await _context.MisSettings.AsNoTracking().FirstOrDefaultAsync();
                if (settings == null || !settings.EnableZeptoMail || string.IsNullOrWhiteSpace(settings.ZeptoMailApiKey))
                {
                    return (false, "ZeptoMail is not enabled or API Key is missing in tenant settings.");
                }

                var superSetting = await _context.SuperSettings.AsNoTracking().FirstOrDefaultAsync();
                var senderEmail = !string.IsNullOrWhiteSpace(fromEmailOverride)
                    ? fromEmailOverride.Trim()
                    : settings.ZeptoMailSenderEmail?.Trim();

                if (string.IsNullOrWhiteSpace(senderEmail))
                {
                    return (false, "ZeptoMail Sender Email is not configured in tenant settings.");
                }

                var senderName = !string.IsNullOrWhiteSpace(settings.ZeptoMailSenderName)
                    ? settings.ZeptoMailSenderName.Trim()
                    : (!string.IsNullOrWhiteSpace(superSetting?.CompanyName) ? superSetting.CompanyName.Trim() : "Portal Notification");

                // Ensure Authorization header has the required Zoho-enczapikey prefix
                var rawKey = settings.ZeptoMailApiKey.Trim();
                var authHeader = rawKey.StartsWith("Zoho-enczapikey ", StringComparison.OrdinalIgnoreCase)
                    ? rawKey
                    : $"Zoho-enczapikey {rawKey}";

                var payload = new Dictionary<string, object>
                {
                    ["from"] = new { address = senderEmail, name = senderName },
                    ["to"] = new[]
                    {
                        new
                        {
                            email_address = new
                            {
                                address = toEmail.Trim(),
                                name = string.IsNullOrWhiteSpace(toName) ? toEmail.Trim() : toName.Trim()
                            }
                        }
                    },
                    ["subject"] = subject ?? string.Empty,
                    ["htmlbody"] = htmlBody ?? string.Empty
                };

                var ccList = ParseRecipients(cc);
                if (ccList.Count > 0)
                {
                    payload["cc"] = ccList;
                }

                var bccList = ParseRecipients(bcc);
                if (bccList.Count > 0)
                {
                    payload["bcc"] = bccList;
                }

                using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.zeptomail.com/v1.1/email");
                request.Headers.TryAddWithoutValidation("Accept", "application/json");
                request.Headers.TryAddWithoutValidation("Authorization", authHeader);
                request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

                using var response = await _httpClient.SendAsync(request);
                var responseBody = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                {
                    return (true, string.Empty);
                }

                string friendlyError = response.StatusCode switch
                {
                    System.Net.HttpStatusCode.Unauthorized => "Invalid or expired ZeptoMail API Key. Please verify it in tenant settings.",
                    System.Net.HttpStatusCode.BadRequest => $"ZeptoMail rejected the request (check verified domain/sender email): {responseBody}",
                    System.Net.HttpStatusCode.PaymentRequired => "ZeptoMail account has run out of email credits.",
                    _ => $"ZeptoMail error ({(int)response.StatusCode}): {responseBody}"
                };

                return (false, friendlyError);
            }
            catch (HttpRequestException ex)
            {
                return (false, $"Unable to connect to ZeptoMail servers: {ex.Message}");
            }
            catch (Exception ex)
            {
                return (false, $"Unexpected error while sending email via ZeptoMail: {ex.Message}");
            }
        }

        private static List<object> ParseRecipients(string? csv)
        {
            var list = new List<object>();
            if (string.IsNullOrWhiteSpace(csv)) return list;

            foreach (var part in csv.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                var addr = part.Trim();
                if (!string.IsNullOrWhiteSpace(addr))
                {
                    list.Add(new { email_address = new { address = addr, name = addr } });
                }
            }
            return list;
        }
    }
}
