using System.Net;
using System.Net.Mail;

namespace KonserSetlist.Backend;

/// <summary>Optional SMTP delivery. SMTP credentials remain in server environment variables.</summary>
internal static class MailGonderimServisi
{
    private sealed record SmtpAyar(string Host, int Port, string From, string? User, string? Password);

    public static bool Ayarlandi => AyarlariOku() is not null;

    public static async Task<bool> GrupDavetiniGonderAsync(string email, string groupName, string temporaryPassword,
        CancellationToken cancellationToken = default)
    {
        var settings = AyarlariOku();
        if (settings is null) return false;

        try
        {
            using var message = new MailMessage
            {
                From = new MailAddress(settings.From, "Çal Bakalım"),
                Subject = "Çal Bakalım grup hesabın hazır",
                Body = $"Merhaba {groupName},\r\n\r\nGrup hesabın oluşturuldu. İlk girişte bu geçici parolayla giriş yap ve yeni bir parola belirle.\r\n\r\nE-posta: {email}\r\nGeçici parola: {temporaryPassword}\r\n\r\nBu ileti otomatik gönderilmiştir. Parolanı başka kimseyle paylaşma.",
                IsBodyHtml = false
            };
            message.To.Add(new MailAddress(email));

            using var client = new SmtpClient(settings.Host, settings.Port)
            {
                EnableSsl = true,
                DeliveryMethod = SmtpDeliveryMethod.Network,
                UseDefaultCredentials = false,
                Credentials = settings.User is null ? null : new NetworkCredential(settings.User, settings.Password),
                Timeout = 30_000
            };
            await client.SendMailAsync(message, cancellationToken);
            return true;
        }
        catch (Exception ex) when (ex is SmtpException or InvalidOperationException or OperationCanceledException)
        {
            // Never include SMTP credentials, recipient, or message body in logs.
            System.Diagnostics.Trace.TraceWarning($"Grup davet e-postası gönderilemedi ({ex.GetType().Name}).");
            return false;
        }
    }

    private static SmtpAyar? AyarlariOku()
    {
        var host = Environment.GetEnvironmentVariable("KONSERSETLIST_SMTP_HOST")?.Trim();
        var from = Environment.GetEnvironmentVariable("KONSERSETLIST_SMTP_FROM")?.Trim();
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(from) || !MailAddress.TryCreate(from, out _)) return null;

        var portText = Environment.GetEnvironmentVariable("KONSERSETLIST_SMTP_PORT");
        var port = 587;
        if (!string.IsNullOrWhiteSpace(portText) && (!int.TryParse(portText, out port) || port is < 1 or > 65535)) return null;
        var user = Environment.GetEnvironmentVariable("KONSERSETLIST_SMTP_USER")?.Trim();
        var password = Environment.GetEnvironmentVariable("KONSERSETLIST_SMTP_PASSWORD");
        if (!string.IsNullOrEmpty(user) && string.IsNullOrEmpty(password) || string.IsNullOrEmpty(user) && !string.IsNullOrEmpty(password)) return null;
        return new SmtpAyar(host, port, from, string.IsNullOrWhiteSpace(user) ? null : user, password);
    }
}
