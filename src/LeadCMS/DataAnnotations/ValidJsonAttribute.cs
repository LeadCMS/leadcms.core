// <copyright file="ValidJsonAttribute.cs" company="WavePoint Co. Ltd.">
// Licensed under the MIT license. See LICENSE file in the samples root for full license information.
// </copyright>

using System.ComponentModel.DataAnnotations;
using System.Text.Json;

namespace LeadCMS.DataAnnotations;

/// <summary>
/// Validates that a string value is a valid JSON document. A null value is considered valid.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public class ValidJsonAttribute : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is not string json)
        {
            return ValidationResult.Success;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            return ValidationResult.Success;
        }
        catch (JsonException)
        {
            var memberNames = validationContext.MemberName != null ? new[] { validationContext.MemberName } : null;
            return new ValidationResult(ErrorMessage ?? $"{validationContext.DisplayName} must be valid JSON", memberNames);
        }
    }
}