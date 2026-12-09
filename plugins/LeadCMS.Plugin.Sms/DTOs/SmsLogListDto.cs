// <copyright file="SmsLogListDto.cs" company="WavePoint Co. Ltd.">
// Licensed under the MIT license. See LICENSE file in the samples root for full license information.
// </copyright>

namespace LeadCMS.Plugin.Sms.DTOs;

public class SmsLogListDto
{
    public List<SmsLogDetailsDto> Items { get; set; } = new List<SmsLogDetailsDto>();

    /// <summary>
    /// Gets or sets the last item's id when the page is full, to pass as "before" for the next page; otherwise null.
    /// </summary>
    public int? NextBefore { get; set; }
}