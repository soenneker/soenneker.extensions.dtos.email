using System;
using System.IO;
using System.Collections.Generic;
using Microsoft.Extensions.Logging;
using MimeKit;
using Soenneker.Dtos.Email;
using Soenneker.Dtos.Email.Attachment;
using Soenneker.Extensions.Enumerable;
using Soenneker.Extensions.String;

namespace Soenneker.Extensions.Dtos.Email;

/// <summary>
/// A collection of helpful EmailDto extension methods
/// </summary>
public static class EmailDtoExtension
{
    /// <summary>
    /// Converts an <see cref="EmailDto"/> to a <see cref="MimeMessage"/> using the provided logger for diagnostics.
    /// </summary>
    /// <param name="emailDto">The email DTO containing message details like recipients, subject, body, and attachments.</param>
    /// <param name="logger">An <see cref="ILogger"/> used for logging malformed or empty recipient fields.</param>
    /// <returns>A fully constructed <see cref="MimeMessage"/> object.</returns>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="emailDto"/> is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the subject, body, sender address, or a usable recipient is missing.</exception>
    public static MimeMessage ToMimeMessage(this EmailDto emailDto, ILogger logger)
    {
        if (emailDto == null)
            throw new ArgumentNullException(nameof(emailDto));

        if (emailDto.Subject.IsNullOrWhiteSpace())
            throw new InvalidOperationException("Missing subject for email");

        if (emailDto.Body.IsNullOrWhiteSpace())
            throw new InvalidOperationException("Missing body for email");

        if (emailDto.To is null || emailDto.To.Count == 0)
            throw new InvalidOperationException("Missing recipients for email");

        if (emailDto.Address.IsNullOrWhiteSpace())
            throw new InvalidOperationException("Missing sender address for email");

        var message = new MimeMessage();

        AddRecipients(message.To, emailDto.To, logger, "A recipient address was null or whitespace and was skipped");
        if (message.To.Count == 0)
            throw new InvalidOperationException("Missing usable recipients for email");

        if (emailDto.Cc is { Count: > 0 } cc)
            AddRecipients(message.Cc, cc, logger, "A Cc address was null or whitespace and was skipped");

        if (emailDto.Bcc is { Count: > 0 } bcc)
            AddRecipients(message.Bcc, bcc, logger, "A Bcc address was null or whitespace and was skipped");

        if (!emailDto.ReplyTo.IsNullOrWhiteSpace())
        {
            message.ReplyTo.Add(new MailboxAddress("", emailDto.ReplyTo));
        }

        message.From.Add(new MailboxAddress(emailDto.Name, emailDto.Address));
        message.Subject = emailDto.Subject;

        // Handle attachments and body formatting
        if (emailDto.Attachments.Populated())
        {
            var multipart = new Multipart("mixed");

            TextPart bodyPart = emailDto.Format == Enums.Email.Format.EmailFormat.Plaintext
                ? new TextPart("plain") { Text = emailDto.Body }
                : new TextPart("html") { Text = emailDto.Body };

            multipart.Add(bodyPart);

            foreach (EmailAttachmentDto attachment in emailDto.Attachments!)
            {
                var mimePart = new MimePart(attachment.MimeType)
                {
                    Content = new MimeContent(new MemoryStream(attachment.Data)),
                    ContentDisposition = new ContentDisposition(ContentDisposition.Attachment),
                    ContentTransferEncoding = ContentEncoding.Base64,
                    FileName = attachment.FileName
                };

                multipart.Add(mimePart);
            }

            message.Body = multipart;
        }
        else
        {
            message.Body = emailDto.Format == Enums.Email.Format.EmailFormat.Plaintext
                ? new TextPart("plain") { Text = emailDto.Body }
                : new TextPart("html") { Text = emailDto.Body };
        }

        // Set priority headers
        switch (emailDto.Priority)
        {
            case nameof(Enums.Email.Priority.EmailPriority.High):
                message.Headers.Add("X-Priority", "1");
                message.Headers.Add("Priority", "urgent");
                message.Headers.Add("Importance", "high");
                break;

            case nameof(Enums.Email.Priority.EmailPriority.Low):
                message.Headers.Add("X-Priority", "5");
                message.Headers.Add("Priority", "non-urgent");
                message.Headers.Add("Importance", "low");
                break;
        }

        return message;
    }

    private static void AddRecipients(InternetAddressList target, List<string> recipients, ILogger logger, string warning)
    {
        // Adding a range updates the MIME header once for the entire list.
        if (recipients.Count == 1)
        {
            string address = recipients[0];
            if (address.IsNullOrWhiteSpace())
                logger.LogError(warning);
            else
                target.Add(new MailboxAddress(string.Empty, address));

            return;
        }

        target.AddRange(GetAddresses(recipients, logger, warning));
    }

    private static IEnumerable<InternetAddress> GetAddresses(List<string> recipients, ILogger logger, string warning)
    {
        foreach (string address in recipients)
        {
            if (address.IsNullOrWhiteSpace())
                logger.LogError(warning);
            else
                yield return new MailboxAddress(string.Empty, address);
        }
    }
}
