// <copyright file="SmsMessagesTests.cs" company="WavePoint Co. Ltd.">
// Licensed under the MIT license. See LICENSE file in the samples root for full license information.
// </copyright>

using System.Text.Json;
using LeadCMS.Helpers;
using LeadCMS.Plugin.Sms;
using LeadCMS.Plugin.Sms.Controllers;
using LeadCMS.Plugin.Sms.Data;
using LeadCMS.Plugin.Sms.DTOs;
using LeadCMS.Plugin.Sms.Entities;
using LeadCMS.Tests.TestServices;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LeadCMS.Tests;

public class SmsMessagesTests : BaseTest, IClassFixture<SmsMessagesTests.SmsTestHost>
{
    private const string SmsApi = "/api/messages/sms";
    private const string AccessKey = "test-sms-access-key";
    private const string UnsetAccessKey = "$SMSACCESSKEY";
    private const string Recipient = "+447911123456";
    private const string OtherRecipient = "+447911654321";

    private static readonly DateTime BaseTime = new DateTime(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);

    private readonly WebApplicationFactory<Program> smsApp;
    private readonly HttpClient smsClient;

    public SmsMessagesTests(SmsTestHost smsTestHost)
    {
        SmsPlugin.Configuration.SmsAccessKey = AccessKey;
        smsApp = smsTestHost.Factory;
        smsClient = smsApp.CreateClient();

        using var scope = smsApp.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SmsDbContext>();
        dbContext.Database.Migrate();
        dbContext.Database.ExecuteSqlRaw("TRUNCATE TABLE sms_log RESTART IDENTITY;");
    }

    public override void Dispose()
    {
        smsClient.Dispose();
        base.Dispose();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Bearer wrong-key")]
    public async Task GetSms_WithoutTheAccessKey_ReturnsUnauthorized(string? authentication)
    {
        await AddSmsLogs(Recipient, BaseTime);

        var response = await SendGetSms(string.Empty, authentication);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetSms_WhenTheAccessKeyIsStillItsPlaceholder_ReturnsUnauthorized()
    {
        await AddSmsLogs(Recipient, BaseTime);
        SmsPlugin.Configuration.SmsAccessKey = UnsetAccessKey;

        var response = await SendGetSms(string.Empty, "Bearer " + UnsetAccessKey);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetSms_ReturnsItemsInTheAgreedShape()
    {
        var sent = await AddSmsLog(Recipient, BaseTime, SmsLog.SmsStatus.Sent);
        var notSent = await AddSmsLog(OtherRecipient, BaseTime.AddMinutes(1), SmsLog.SmsStatus.NotSent);

        var response = await SendGetSms(string.Empty);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("nextBefore").ValueKind.Should().Be(JsonValueKind.Null);

        var items = json.RootElement.GetProperty("items").EnumerateArray().ToList();
        items.Should().HaveCount(2);
        items[0].GetProperty("id").GetInt32().Should().Be(notSent.Id);
        items[0].GetProperty("status").GetString().Should().Be("not_sent");
        items[1].GetProperty("id").GetInt32().Should().Be(sent.Id);
        items[1].GetProperty("createdAt").GetString().Should().Be("2026-12-08T10:00:00Z");
        items[1].GetProperty("recipient").GetString().Should().Be(Recipient);
        items[1].GetProperty("sender").GetString().Should().Be(TestSmsService.Sender);
        items[1].GetProperty("message").GetString().Should().Be("Test message");
        items[1].GetProperty("status").GetString().Should().Be("sent");
    }

    [Theory]
    [InlineData("+447911123456")]
    [InlineData("+44 7911 123456")]
    [InlineData("447911123456")]
    public async Task GetSms_ByRecipient_AcceptsTheNumberInAnyCommonForm(string recipient)
    {
        var smsLog = await AddSmsLog(Recipient, BaseTime);
        await AddSmsLog(OtherRecipient, BaseTime.AddMinutes(1));

        var page = await GetSmsPage("?recipient=" + Uri.EscapeDataString(recipient));

        page.Items.Select(i => i.Id).Should().Equal(smsLog.Id);
    }

    [Fact]
    public async Task GetSms_ByRecipientWithAnUnencodedPlus_MatchesTheNumber()
    {
        var smsLog = await AddSmsLog(Recipient, BaseTime);

        var page = await GetSmsPage("?recipient=" + Recipient);

        page.Items.Select(i => i.Id).Should().Equal(smsLog.Id);
    }

    [Fact]
    public async Task GetSms_WithAnInvalidRecipient_ReturnsUnprocessableEntity()
    {
        var response = await SendGetSms("?recipient=not-a-phone");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("errors").TryGetProperty(nameof(SmsLogQueryDto.Recipient), out _).Should().BeTrue();
    }

    [Fact]
    public async Task GetSms_FromAndTo_BoundCreatedAtInclusively()
    {
        await AddSmsLog(Recipient, BaseTime.AddHours(-1));
        var atFrom = await AddSmsLog(Recipient, BaseTime);
        var atTo = await AddSmsLog(Recipient, BaseTime.AddHours(1));
        await AddSmsLog(Recipient, BaseTime.AddHours(2));

        var from = Uri.EscapeDataString("2026-12-08T10:00:00Z");
        var to = Uri.EscapeDataString("2026-12-08T14:00:00+03:00");
        var page = await GetSmsPage($"?from={from}&to={to}");

        page.Items.Select(i => i.Id).Should().Equal(atTo.Id, atFrom.Id);
    }

    [Fact]
    public async Task GetSms_PagedWithBefore_ReturnsEveryItemOnceNewestFirst()
    {
        var ids = (await AddSmsLogs(Recipient, BaseTime, 5)).Select(s => s.Id).OrderByDescending(id => id).ToList();

        var first = await GetSmsPage("?limit=2");
        first.Items.Select(i => i.Id).Should().Equal(ids[0], ids[1]);
        first.NextBefore.Should().Be(ids[1]);

        var second = await GetSmsPage($"?limit=2&before={first.NextBefore}");
        second.Items.Select(i => i.Id).Should().Equal(ids[2], ids[3]);
        second.NextBefore.Should().Be(ids[3]);

        var last = await GetSmsPage($"?limit=2&before={second.NextBefore}");
        last.Items.Select(i => i.Id).Should().Equal(ids[4]);
        last.NextBefore.Should().BeNull();
    }

    [Fact]
    public async Task GetSms_WithoutLimit_ReturnsAHundred()
    {
        await AddSmsLogs(Recipient, BaseTime, SmsLogQueryDto.DefaultLimit + 1);

        var page = await GetSmsPage(string.Empty);

        page.Items.Should().HaveCount(SmsLogQueryDto.DefaultLimit);
        page.NextBefore.Should().Be(page.Items[^1].Id);
    }

    [Theory]
    [InlineData("1", HttpStatusCode.OK)]
    [InlineData("1000", HttpStatusCode.OK)]
    [InlineData("0", HttpStatusCode.UnprocessableEntity)]
    [InlineData("1001", HttpStatusCode.UnprocessableEntity)]
    [InlineData("many", HttpStatusCode.UnprocessableEntity)]
    public async Task GetSms_Limit_IsCheckedAgainstItsBounds(string limit, HttpStatusCode expectedStatus)
    {
        var response = await SendGetSms("?limit=" + limit);

        response.StatusCode.Should().Be(expectedStatus);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Bearer wrong-key")]
    public async Task SendSms_WithoutTheAccessKey_ReturnsUnauthorized(string? authentication)
    {
        var response = await SendPostSms("+44 7911 123456", authentication);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await GetSmsPage(string.Empty)).Items.Should().BeEmpty();
    }

    [Fact]
    public async Task SendSms_WhenTheAccessKeyIsStillItsPlaceholder_ReturnsUnauthorized()
    {
        SmsPlugin.Configuration.SmsAccessKey = UnsetAccessKey;

        var response = await SendPostSms(Recipient, "Bearer " + UnsetAccessKey);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        SmsPlugin.Configuration.SmsAccessKey = AccessKey;
        (await GetSmsPage(string.Empty)).Items.Should().BeEmpty();
    }

    [Fact]
    public async Task SendSms_StoresTheRecipientInE164()
    {
        var response = await SendPostSms("+44 7911 123456");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var page = await GetSmsPage(string.Empty);
        page.Items.Should().ContainSingle().Which.Recipient.Should().Be(Recipient);
        page.Items[0].Status.Should().Be("sent");
        ((TestSmsService)smsApp.Services.GetRequiredService<ISmsService>()).LastRecipient.Should().Be(Recipient);
    }

    private async Task<SmsLog> AddSmsLog(string recipient, DateTime createdAt, SmsLog.SmsStatus status = SmsLog.SmsStatus.Sent)
    {
        return (await AddSmsLogs(recipient, createdAt, 1, status))[0];
    }

    private async Task<List<SmsLog>> AddSmsLogs(string recipient, DateTime createdAt, int count = 1, SmsLog.SmsStatus status = SmsLog.SmsStatus.Sent)
    {
        using var scope = smsApp.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SmsDbContext>();

        var smsLogs = Enumerable.Range(0, count).Select(i => new SmsLog
        {
            Sender = TestSmsService.Sender,
            Recipient = recipient,
            Message = "Test message",
            Status = status,
            CreatedAt = createdAt.AddSeconds(i),
        }).ToList();

        dbContext.SmsLogs!.AddRange(smsLogs);
        await dbContext.SaveChangesAsync();

        return smsLogs;
    }

    private Task<HttpResponseMessage> SendGetSms(string query, string? authentication = "Bearer " + AccessKey)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, SmsApi + query);

        if (authentication != null)
        {
            request.Headers.TryAddWithoutValidation("Authentication", authentication);
        }

        return smsClient.SendAsync(request);
    }

    private Task<HttpResponseMessage> SendPostSms(string recipient, string? authentication = "Bearer " + AccessKey)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, SmsApi)
        {
            Content = PayloadToStringContent(new SmsDetailsDto { Recipient = recipient, Message = "Test message" }),
        };

        if (authentication != null)
        {
            request.Headers.TryAddWithoutValidation("Authentication", authentication);
        }

        return smsClient.SendAsync(request);
    }

    private async Task<SmsLogListDto> GetSmsPage(string query)
    {
        var response = await SendGetSms(query);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        return JsonHelper.Deserialize<SmsLogListDto>(await response.Content.ReadAsStringAsync())!;
    }

    // The core test host with the SMS plugin's controller and a fake gateway.
    public sealed class SmsTestHost : IDisposable
    {
        public SmsTestHost()
        {
            Factory = App.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            {
                services.AddControllers().AddApplicationPart(typeof(MessagesController).Assembly);
                services.AddScoped<SmsDbContext>();
                services.AddSingleton<ISmsService, TestSmsService>();
            }));
        }

        public WebApplicationFactory<Program> Factory { get; }

        public void Dispose()
        {
            // Stopping a second host throws from already disposed core services, as in StaticFilesCachePolicyTests.
            try
            {
                Factory.Dispose();
            }
            catch (ObjectDisposedException ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
            }
            catch (AggregateException ex) when (ex.InnerExceptions.All(inner => inner is ObjectDisposedException))
            {
                System.Diagnostics.Debug.WriteLine(ex);
            }
        }
    }
}