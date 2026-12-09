// <copyright file="MessagesController.cs" company="WavePoint Co. Ltd.">
// Licensed under the MIT license. See LICENSE file in the samples root for full license information.
// </copyright>

using System.Security.Cryptography;
using System.Text;
using LeadCMS.Exceptions;
using LeadCMS.Plugin.Sms.Data;
using LeadCMS.Plugin.Sms.DTOs;
using LeadCMS.Plugin.Sms.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PhoneNumbers;
using Serilog;

namespace LeadCMS.Plugin.Sms.Controllers;

[Route("api/messages")]
public class MessagesController : Controller
{
    private readonly ISmsService smsService;
    private readonly PhoneNumberUtil phoneNumberUtil = PhoneNumberUtil.GetInstance();
    private readonly SmsDbContext dbContext;

    public MessagesController(SmsDbContext dbContext, ISmsService smsService)
    {
        this.dbContext = dbContext;
        this.smsService = smsService;
    }

    [HttpPost]
    [Route("sms")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult> SendSms(
        [FromBody] SmsDetailsDto smsDetails,
        [FromHeader(Name = "Authentication")] string? accessToken)
    {
        try
        {
            if (!IsAuthorized(accessToken))
            {
                return new UnauthorizedResult();
            }

            var recipient = string.Empty;

            try
            {
                var phoneNumber = phoneNumberUtil.Parse(smsDetails.Recipient, string.Empty);

                recipient = phoneNumberUtil.Format(phoneNumber, PhoneNumberFormat.E164);
            }
            catch (NumberParseException npex)
            {
                ModelState.AddModelError(npex.ErrorType.ToString(), npex.Message);
            }

            if (!ModelState.IsValid)
            {
                throw new InvalidModelStateException(ModelState);
            }

            var smsLog = new SmsLog
            {
                Sender = smsService.GetSender(recipient),
                Recipient = recipient,
                Message = smsDetails.Message,
                Status = SmsLog.SmsStatus.NotSent,
            };

            dbContext.SmsLogs!.Add(smsLog);
            await dbContext.SaveChangesAsync();

            await smsService.SendAsync(recipient, smsDetails.Message);

            smsLog.Status = SmsLog.SmsStatus.Sent;

            return Ok();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to send SMS message to {0}: {1}", smsDetails.Recipient, smsDetails.Message);

            throw;
        }
        finally
        {
            await dbContext.SaveChangesAsync();
        }
    }

    /// <summary>
    /// Returns the SMS sent through this gateway, newest first, paged by id.
    /// </summary>
    [HttpGet]
    [Route("sms")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(SmsLogListDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<SmsLogListDto>> GetSms(
        [FromQuery] SmsLogQueryDto query,
        [FromHeader(Name = "Authentication")] string? accessToken)
    {
        if (!IsAuthorized(accessToken))
        {
            return new UnauthorizedResult();
        }

        var smsLogs = dbContext.SmsLogs!.AsNoTracking();

        if (query.Recipient != null)
        {
            var e164 = ToE164(query.Recipient);

            if (e164 == null)
            {
                ModelState.AddModelError(nameof(query.Recipient), "The recipient is not a valid phone number.");
                throw new InvalidModelStateException(ModelState);
            }

            smsLogs = smsLogs.Where(s => s.Recipient == e164);
        }

        if (query.From.HasValue)
        {
            var from = ToUtc(query.From.Value);
            smsLogs = smsLogs.Where(s => s.CreatedAt >= from);
        }

        if (query.To.HasValue)
        {
            var to = ToUtc(query.To.Value);
            smsLogs = smsLogs.Where(s => s.CreatedAt <= to);
        }

        if (query.Before.HasValue)
        {
            var before = query.Before.Value;
            smsLogs = smsLogs.Where(s => s.Id < before);
        }

        var page = await smsLogs.OrderByDescending(s => s.Id).Take(query.Limit).ToListAsync();

        return Ok(new SmsLogListDto
        {
            Items = page.Select(SmsLogDetailsDto.FromEntity).ToList(),
            NextBefore = page.Count == query.Limit ? page[^1].Id : null,
        });
    }

    // Checks the "Bearer <key>" header against the configured SMS access key.
    // A key that is empty or still the "$SMSACCESSKEY" placeholder from pluginsettings.json lets no one in.
    private static bool IsAuthorized(string? accessToken)
    {
        var accessKey = SmsPlugin.Configuration.SmsAccessKey;

        if (string.IsNullOrEmpty(accessKey) || accessKey.StartsWith('$') || accessToken == null)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(accessToken.Replace("Bearer ", string.Empty)),
            Encoding.UTF8.GetBytes(accessKey));
    }

    // Reads a time without an offset as UTC.
    private static DateTime ToUtc(DateTime value)
    {
        return value.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(value, DateTimeKind.Utc) : value.ToUniversalTime();
    }

    // Parses a phone number to E.164, reading one without a plus as international.
    private string? ToE164(string phone)
    {
        var international = phone.Contains('+') ? phone : "+" + phone.Trim();

        try
        {
            return phoneNumberUtil.Format(phoneNumberUtil.Parse(international, string.Empty), PhoneNumberFormat.E164);
        }
        catch (NumberParseException)
        {
            return null;
        }
    }
}