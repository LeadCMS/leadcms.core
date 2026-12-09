// <copyright file="LinkLimits.cs" company="WavePoint Co. Ltd.">
// Licensed under the MIT license. See LICENSE file in the samples root for full license information.
// </copyright>

namespace LeadCMS.Constants;

/// <summary>
/// Maximum lengths of the text fields of a link, enforced by the create and update DTOs.
/// The admin reads them from the swagger schema, so they are defined here once.
/// </summary>
public static class LinkLimits
{
    public const int UidMaxLength = 255;

    public const int NameMaxLength = 255;

    public const int SourceMaxLength = 255;

    public const int DestinationMaxLength = 2048;
}