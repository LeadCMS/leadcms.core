// <copyright file="SmsLogQueryDto.cs" company="WavePoint Co. Ltd.">
// Licensed under the MIT license. See LICENSE file in the samples root for full license information.
// </copyright>

using System.ComponentModel.DataAnnotations;

namespace LeadCMS.Plugin.Sms.DTOs;

public class SmsLogQueryDto
{
    public const int DefaultLimit = 100;

    public const int MaxLimit = 1000;

    /// <summary>
    /// Gets or sets the phone number the SMS were sent to, in any common form.
    /// </summary>
    public string? Recipient { get; set; }

    /// <summary>
    /// Gets or sets the earliest creation time to return, inclusive.
    /// </summary>
    public DateTime? From { get; set; }

    /// <summary>
    /// Gets or sets the latest creation time to return, inclusive.
    /// </summary>
    public DateTime? To { get; set; }

    /// <summary>
    /// Gets or sets an id: only SMS with a smaller id are returned.
    /// </summary>
    public int? Before { get; set; }

    [Range(1, MaxLimit)]
    public int Limit { get; set; } = DefaultLimit;
}