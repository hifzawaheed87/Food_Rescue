using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using FoodRescue.Data;
using FoodRescue.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FoodRescue.Services;

public class SmtpSettings
{
    public string Host { get; set; } = "smtp.gmail.com";
    public int Port { get; set; } = 587;
    public bool EnableSsl { get; set; } = true;
    public string SenderEmail { get; set; } = string.Empty;
    public string SenderName { get; set; } = "FoodRescue";
    public string AppPassword { get; set; } = string.Empty;
}

public interface IEmailService
{
    Task<string> GenerateAndSendOtpAsync(ApplicationUser user, string purpose);
    Task<bool> ValidateOtpAsync(string userId, string otpCode, string purpose);
    Task SendEmailAsync(string toEmail, string subject, string htmlBody);
}

public class GmailOtpService : IEmailService
{
    private readonly ApplicationDbContext _db;
    private readonly SmtpSettings _smtp;
    private readonly ILogger<GmailOtpService> _logger;

    public GmailOtpService(
        ApplicationDbContext db,
        IOptions<SmtpSettings> smtpOptions,
        ILogger<GmailOtpService> logger)
    {
        _db = db;
        _smtp = smtpOptions.Value;
        _logger = logger;
    }

    public async Task<string> GenerateAndSendOtpAsync(ApplicationUser user, string purpose)
    {
        // Invalidate any previous unused OTPs for this user and purpose
        var staleRecords = await _db.EmailOtpRecords
            .Where(o => o.UserId == user.Id && o.Purpose == purpose && !o.IsUsed)
            .ToListAsync();

        foreach (var stale in staleRecords)
        {
            stale.IsUsed = true;
        }

        // Cryptographically secure 6-digit numeric OTP
        int codeInt = RandomNumberGenerator.GetInt32(100000, 1000000);
        string otpCode = codeInt.ToString("D6");

        var record = new EmailOtpRecord
        {
            UserId = user.Id,
            Email = user.Email!,
            OtpCode = otpCode,
            Purpose = purpose,
            ExpiresAt = DateTime.UtcNow.AddMinutes(10),
            IsUsed = false,
            CreatedAt = DateTime.UtcNow
        };

        _db.EmailOtpRecords.Add(record);
        await _db.SaveChangesAsync();

        string actionLabel = purpose == "Registration" ? "complete your registration" : "sign in to your account";
        string subject = $"FoodRescue Verification Code: {otpCode}";
        string htmlBody = $@"
            <div style='font-family:Arial,sans-serif;max-width:520px;margin:0 auto;padding:24px;border:1px solid #e2e8f0;border-radius:12px;'>
                <h2 style='color:#16A34A;margin:0 0 12px;'>FoodRescue Email Verification</h2>
                <p style='color:#334155;font-size:15px;line-height:1.5;'>
                    Hello {System.Net.WebUtility.HtmlEncode(user.FullName)},<br/>
                    Use the 6-digit verification code below to {actionLabel}:
                </p>
                <div style='margin:20px 0;padding:16px;background:#F0FDF4;border:1.5px dashed #16A34A;border-radius:10px;text-align:center;'>
                    <span style='font-size:28px;font-weight:800;letter-spacing:8px;color:#166534;font-family:monospace;'>{otpCode}</span>
                </div>
                <p style='color:#64748B;font-size:13px;'>
                    This code expires in <strong>10 minutes</strong>. Never share this OTP with anyone.
                </p>
            </div>";

        await SendEmailAsync(user.Email!, subject, htmlBody);
        return otpCode;
    }

    public async Task<bool> ValidateOtpAsync(string userId, string otpCode, string purpose)
    {
        var now = DateTime.UtcNow;
        var record = await _db.EmailOtpRecords
            .Where(o => o.UserId == userId
                     && o.Purpose == purpose
                     && !o.IsUsed
                     && o.ExpiresAt > now)
            .OrderByDescending(o => o.CreatedAt)
            .FirstOrDefaultAsync();

        if (record == null || !string.Equals(record.OtpCode, otpCode.Trim(), StringComparison.Ordinal))
        {
            return false;
        }

        record.IsUsed = true;
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task SendEmailAsync(string toEmail, string subject, string htmlBody)
    {
        if (string.IsNullOrWhiteSpace(_smtp.SenderEmail) ||
            _smtp.SenderEmail.Contains("YOUR_GMAIL_ADDRESS", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(_smtp.AppPassword) ||
            _smtp.AppPassword.Contains("YOUR_16_CHAR_GMAIL_APP_PASSWORD", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Gmail SMTP credentials are not configured in appsettings.json (SmtpSettings:SenderEmail and SmtpSettings:AppPassword).");
        }

        using var client = new SmtpClient(_smtp.Host, _smtp.Port)
        {
            EnableSsl = _smtp.EnableSsl,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(_smtp.SenderEmail, _smtp.AppPassword),
            DeliveryMethod = SmtpDeliveryMethod.Network
        };

        using var message = new MailMessage
        {
            From = new MailAddress(_smtp.SenderEmail, _smtp.SenderName),
            Subject = subject,
            Body = htmlBody,
            IsBodyHtml = true
        };
        message.To.Add(toEmail);

        _logger.LogInformation("Sending Gmail SMTP OTP email to {Email}", toEmail);
        await client.SendMailAsync(message);
    }
}
