// Copyright (c) 2007 - 2021 Microting A/S
// Licensed under the Microting Noncommercial License 1.0.0. Companies and public bodies need a contract.
// See LICENSE and COMMERCIAL-LICENSE.md.

using Microsoft.Extensions.Logging;
using Sentry;

namespace eFormAPI.Web.Services.Mailing.EmailService;

using System;
using System.IO;
using System.Threading.Tasks;
using Hosting.Helpers.DbOptions;
using Microting.eFormApi.BasePn.Infrastructure.Models.Application;
using SendGrid;
using SendGrid.Helpers.Mail;

public class EmailService(IDbOptions<EmailSettings> emailSettings, ILogger<EmailService> logger)
    : IEmailService
{
    public async Task SendAsync(
        string fromEmail,
        string fromName,
        string subject,
        string to,
        string text = null,
        string html = null)
    {
        try
        {
            var client = new SendGridClient(emailSettings.Value.SendGridKey);
            var fromAddress = new EmailAddress(fromEmail.Replace(" ", ""), fromName);
            var toAddress = new EmailAddress(to.Replace(" ", ""));
            var msg = MailHelper.CreateSingleEmail(fromAddress, toAddress, subject, text, html);
            var response = await client.SendEmailAsync(msg);
            if (((int)response.StatusCode < 200) || ((int)response.StatusCode >= 300))
            {
                var responseText = await response.Body.ReadAsStringAsync();
                throw new Exception($"Status: {response.StatusCode}. Response: {responseText}");
            }
        }
        catch (Exception ex)
        {
            throw new Exception("Failed to send email message", ex);
        }
    }

    public async Task SendFileAsync(
        string fromEmail,
        string fromName,
        string subject,
        string to,
        string fileName,
        string text = null, string html = null)
    {
        try
        {
            var client = new SendGridClient(emailSettings.Value.SendGridKey);
            var fromEmailAddress = new EmailAddress(fromEmail.Replace(" ", ""), fromName);
            var toEmail = new EmailAddress(to.Replace(" ", ""));
            var msg = MailHelper.CreateSingleEmail(fromEmailAddress, toEmail, subject, text, html);
            var bytes = File.ReadAllBytes(fileName);
            var file = Convert.ToBase64String(bytes);
            msg.AddAttachment(Path.GetFileName(fileName), file);
            var response = await client.SendEmailAsync(msg);
            if (((int)response.StatusCode < 200) || ((int)response.StatusCode >= 300))
            {
                throw new Exception($"Status: {response.StatusCode}");
            }
        }
        catch (Exception e)
        {
            SentrySdk.CaptureException(e);
            logger.LogError(e.Message);
            logger.LogTrace(e.StackTrace);
            throw new Exception("Failed to send email message", e);
        }
        finally
        {
            File.Delete(fileName);
        }
    }
}