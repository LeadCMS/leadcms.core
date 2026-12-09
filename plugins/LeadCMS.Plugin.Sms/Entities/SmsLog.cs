// <copyright file="SmsLog.cs" company="WavePoint Co. Ltd.">
// Licensed under the MIT license. See LICENSE file in the samples root for full license information.
// </copyright>

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using LeadCMS.DataAnnotations;
using LeadCMS.Entities;
using Microsoft.EntityFrameworkCore;

namespace LeadCMS.Plugin.Sms.Entities;

[Table("sms_log")]
[Index(nameof(Recipient), nameof(Id))]
[SupportsElastic]
[SupportsChangeLog]
public class SmsLog : BaseCreateByEntity
{
    public enum SmsStatus
    {
        NotSent = 0,
        Sent = 1,
    }

    [Searchable]
    [Required]
    public string Sender { get; set; } = string.Empty;

    [Searchable]
    [Required]
    public string Recipient { get; set; } = string.Empty;

    [Searchable]
    [Required]
    public string Message { get; set; } = string.Empty;

    [Required]
    public SmsStatus Status { get; set; }
}