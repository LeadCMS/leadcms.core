// <copyright file="TestSmsService.cs" company="WavePoint Co. Ltd.">
// Licensed under the MIT license. See LICENSE file in the samples root for full license information.
// </copyright>

namespace LeadCMS.Tests.TestServices;

public class TestSmsService : ISmsService
{
    public const string Sender = "TestSender";

    public string? LastRecipient { get; private set; }

    public string GetSender(string recipient)
    {
        return Sender;
    }

    public Task SendAsync(string recipient, string message)
    {
        LastRecipient = recipient;

        return Task.CompletedTask;
    }
}