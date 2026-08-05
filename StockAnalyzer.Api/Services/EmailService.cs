using System.Net.Mail;
using Microsoft.AspNetCore.Identity;
using MimeKit;
using StockAnalyzer.Api.Data;
using MailKit.Security;

namespace StockAnalyzer.Api.Services;

public class EmailService : IEmailService
{
    private readonly IConfiguration _config;

    public EmailService(IConfiguration config)
    {
        _config = config;
    }

    public async Task SendReportAsync(UpdateReportEntity report)
    {
        var sender = _config["Email:Sender"];
        var senderPassword = _config["Email:Password"];
        var recipient = _config["Email:Recipient"];

        if(string.IsNullOrWhiteSpace(sender) ||
            string.IsNullOrWhiteSpace(senderPassword) ||
            string.IsNullOrWhiteSpace(recipient))
        {
            throw new InvalidOperationException("Email configuration is missing");
        }

        var email = new MimeMessage();

        var senderAddres = MailboxAddress.Parse(sender);
        var recipientAddress = MailboxAddress.Parse(recipient);
        email.From.Add(senderAddres);
        email.To.Add(recipientAddress);
        email.Subject = "Weekly Stock Report";

        var body = new TextPart("plain");
        body.Text = report.Summary;
        email.Body = body;

        using var smtp = new MailKit.Net.Smtp.SmtpClient();

        await smtp.ConnectAsync("smtp.gmail.com", 587, SecureSocketOptions.StartTls);
        await smtp.AuthenticateAsync(sender, senderPassword);
        await smtp.SendAsync(email);
        await smtp.DisconnectAsync(true);
    }
}