// CHANGED: email transport contract — returns whether the message was actually handed to SMTP.
namespace BLL.Interfaces;

public interface IEmailSender
{
    Task<bool> SendAsync(string toAddress, string toName, string subject,
                         string htmlBody, string textBody,
                         CancellationToken cancellationToken = default);
}
