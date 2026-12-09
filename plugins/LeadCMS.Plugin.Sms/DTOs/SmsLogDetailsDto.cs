// <copyright file="SmsLogDetailsDto.cs" company="WavePoint Co. Ltd.">
// Licensed under the MIT license. See LICENSE file in the samples root for full license information.
// </copyright>

using LeadCMS.Plugin.Sms.Entities;

namespace LeadCMS.Plugin.Sms.DTOs;

public class SmsLogDetailsDto
{
    public const string SentStatus = "sent";

    public const string NotSentStatus = "not_sent";

    public int Id { get; set; }

    public DateTime CreatedAt { get; set; }

    public string Recipient { get; set; } = string.Empty;

    public string Sender { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets "sent" or "not_sent".
    /// </summary>
    public string Status { get; set; } = string.Empty;

    public static SmsLogDetailsDto FromEntity(SmsLog smsLog)
    {
        return new SmsLogDetailsDto
        {
            Id = smsLog.Id,
            CreatedAt = smsLog.CreatedAt,
            Recipient = smsLog.Recipient,
            Sender = smsLog.Sender,
            Message = smsLog.Message,
            Status = smsLog.Status == SmsLog.SmsStatus.Sent ? SentStatus : NotSentStatus,
        };
    }
}