// <copyright file="LinkDtos.cs" company="WavePoint Co. Ltd.">
// Licensed under the MIT license. See LICENSE file in the samples root for full license information.
// </copyright>

using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using CsvHelper.Configuration.Attributes;
using LeadCMS.Constants;
using LeadCMS.DataAnnotations;
using LeadCMS.Infrastructure;

namespace LeadCMS.DTOs;

public class LinkCreateDto
{
    [MaxLength(LinkLimits.UidMaxLength)]
    public string? Uid { get; set; }

    [Required]
    [MaxLength(LinkLimits.DestinationMaxLength)]
    public string Destination { get; set; } = string.Empty;

    [Required]
    [MaxLength(LinkLimits.NameMaxLength)]
    public string Name { get; set; } = string.Empty;

    [Optional]
    [MaxLength(LinkLimits.SourceMaxLength)]
    public string? Source { get; set; }
}

public class LinkUpdateDto : IPatchDto
{
    [Ignore]
    [JsonIgnore]
    public HashSet<string> NullProperties { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    [MinLength(1)]
    [MaxLength(LinkLimits.UidMaxLength)]
    public string? Uid { get; set; }

    [MinLength(1)]
    [MaxLength(LinkLimits.DestinationMaxLength)]
    public string? Destination { get; set; }

    [MinLength(1)]
    [MaxLength(LinkLimits.NameMaxLength)]
    public string? Name { get; set; }

    [Optional]
    [MaxLength(LinkLimits.SourceMaxLength)]
    public string? Source { get; set; }
}

public class LinkDetailsDto : LinkCreateDto
{
    public int Id { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }
}

public class LinkImportDto : BaseImportDto
{
    [Optional]
    public string? Uid { get; set; }

    [Optional]
    public string? Destination { get; set; }

    [Optional]
    public string? Name { get; set; }
}