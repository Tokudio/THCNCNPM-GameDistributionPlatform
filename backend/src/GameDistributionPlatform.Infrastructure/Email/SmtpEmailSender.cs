using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using GameDistributionPlatform.Application.Email;
using GameDistributionPlatform.Application.Exceptions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GameDistributionPlatform.Infrastructure.Email;

public sealed class SmtpEmailSender(
    IOptions<SmtpOptions> optionsAccessor,
    ILogger<SmtpEmailSender> logger,
    EmailEnvironmentSafety? environmentSafety = null) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        var options = optionsAccessor.Value;
        if (!options.IsConfigured)
        {
            if (options.UseDevelopmentConsoleFallback && environmentSafety?.AllowConsoleFallback == true)
            {
                logger.LogWarning(
                    "[DEV EMAIL FALLBACK] SMTP chưa cấu hình. Người nhận: {ToEmail} | Tiêu đề: {Subject} | Nội dung: {Body}",
                    message.ToEmail,
                    message.Subject,
                    message.PlainTextBody ?? message.HtmlBody);
                return;
            }

            throw new InternalServerException("Dịch vụ gửi email chưa được cấu hình.");
        }

        using var mail = new MailMessage
        {
            From = new MailAddress(options.FromEmail.Trim(), string.IsNullOrWhiteSpace(options.FromName) ? "GameVault" : options.FromName.Trim(), Encoding.UTF8),
            Subject = message.Subject,
            SubjectEncoding = Encoding.UTF8,
            Body = message.HtmlBody,
            BodyEncoding = Encoding.UTF8,
            IsBodyHtml = true,
        };
        mail.To.Add(new MailAddress(message.ToEmail.Trim()));

        if (!string.IsNullOrWhiteSpace(message.PlainTextBody))
        {
            mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(
                message.PlainTextBody, Encoding.UTF8, MediaTypeNames.Text.Plain));
            mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(
                message.HtmlBody, Encoding.UTF8, MediaTypeNames.Text.Html));
        }

        using var client = new SmtpClient(options.Host.Trim(), options.Port)
        {
            EnableSsl = options.EnableSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(options.Username.Trim(), options.Password),
            Timeout = 15_000,
        };

        await client.SendMailAsync(mail, cancellationToken);
    }
}

