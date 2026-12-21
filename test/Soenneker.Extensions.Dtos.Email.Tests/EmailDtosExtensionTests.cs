using System;
using System.Collections.Generic;
using Microsoft.Extensions.Logging.Abstractions;
using Soenneker.Dtos.Email;
using Soenneker.Tests.HostedUnit;
using System.Threading;

namespace Soenneker.Extensions.Dtos.Email.Tests;

[ClassDataSource<Host>(Shared = SharedType.PerTestSession)]
public class EmailDtosExtensionTests : HostedUnitTest
{
    public EmailDtosExtensionTests(Host host) : base(host)
    {

    }

    [Test]
    public void KeepsRecipientOrderAndSkipsBlankAddresses()
    {
        var dto = new EmailDto
        {
            To = ["first@example.org", " ", "second@example.org"],
            Cc = ["cc@example.org", ""],
            Bcc = ["one@example.org", "two@example.org"],
            Name = "Sender",
            Address = "sender@example.org",
            Subject = "Subject",
            Body = "Body"
        };

        using var message = dto.ToMimeMessage(NullLogger.Instance);
        if (message.To.Count != 2 || message.Cc.Count != 1 || message.Bcc.Count != 2 ||
            message.To[0].ToString() != "first@example.org" || message.To[1].ToString() != "second@example.org")
            throw new InvalidOperationException("Unexpected recipient order or count.");
    }

    [Test]
    public async System.Threading.Tasks.ValueTask ToMimeMessage_rejects_a_recipient_list_with_no_usable_addresses(CancellationToken cancellationToken)
    {
        var dto = new EmailDto
        {
            To = new List<string> { " ", "" },
            Name = "Sender",
            Address = "sender@example.com",
            Subject = "Subject",
            Body = "Body"
        };

        await Assert.That(() => dto.ToMimeMessage(NullLogger.Instance)).Throws<InvalidOperationException>();
    }
}
