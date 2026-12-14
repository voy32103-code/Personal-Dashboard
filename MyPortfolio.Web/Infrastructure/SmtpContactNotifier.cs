using System.Net;
using System.Net.Mail;
using MyPortfolio.Core.Entities;

namespace MyPortfolio.Web.Infrastructure;

public interface IContactNotifier
{
    Task NotifyAsync(ContactMessage message);
}

public sealed class SmtpContactNotifier(IConfiguration configuration) : IContactNotifier
{
    public async Task NotifyAsync(ContactMessage message)
    {
        var settings = configuration.GetSection("Contact:Smtp");
        var host = settings["Host"];
        if (string.IsNullOrWhiteSpace(host)) return; // Chỉ dùng hộp thư trên trang quản trị.

        using var mail = new MailMessage
        {
            From = new MailAddress(settings["From"] ?? throw new InvalidOperationException("Thiếu địa chỉ gửi.")),
            Subject = "MyPortfolio • Lời nhắn mới",
            Body = $"{message.Name} <{message.Email}>\n\n{message.Message}",
            IsBodyHtml = false
        };
        mail.To.Add(new MailAddress(settings["To"] ?? throw new InvalidOperationException("Thiếu địa chỉ nhận.")));
        mail.ReplyToList.Add(new MailAddress(message.Email));

        using var client = new SmtpClient(host, settings.GetValue("Port", 587)) { EnableSsl = true };
        if (!string.IsNullOrWhiteSpace(settings["Username"]))
            client.Credentials = new NetworkCredential(settings["Username"], settings["Password"]);

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        await client.SendMailAsync(mail, timeout.Token);
    }
}
