// <copyright file="LinkTests.cs" company="WavePoint Co. Ltd.">
// Licensed under the MIT license. See LICENSE file in the samples root for full license information.
// </copyright>

using LeadCMS.Controllers;
using LeadCMS.Helpers;

namespace LeadCMS.Tests;

public class LinkTests : BaseTestAutoLogin
{
    [Fact]
    public async Task CreateAndFollowLinkTest()
    {
        var link = new TestLink();

        var location = await PostTest("/api/links", link);

        location.Should().NotBeNull();

        Logout();
        var response = await GetTest("/go/" + link.Uid, HttpStatusCode.TemporaryRedirect);

        var destination = response.Headers?.Location?.AbsoluteUri ?? string.Empty;

        destination.Should().Be(link.Destination);
        var dbContext = App.GetDbContext()!;

        var linkLog = dbContext!.LinkLogs!.FirstOrDefault();

        linkLog.Should().NotBeNull();
        linkLog!.Destination.Should().Be(link.Destination);
    }

    [Fact]
    public async Task ImportLinksWithoutUid_GeneratesDistinctUids()
    {
        TrackEntityType<Link>();

        var importPayload = new[]
        {
            new { name = "First Link", destination = "https://example.com/first" },
            new { name = "Second Link", destination = "https://example.com/second" },
        };

        var response = await Request(HttpMethod.Post, "/api/links/import", importPayload);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var result = JsonHelper.Deserialize<ImportResult>(await response.Content.ReadAsStringAsync())!;
        result.Added.Should().Be(2);

        var links = App.GetDbContext()!.Links!.ToList();
        links.Should().HaveCount(2);
        links.Should().OnlyContain(l => !string.IsNullOrEmpty(l.Uid));
        links.Select(l => l.Uid).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task ImportLinkWithIdAndWithoutUid_UpdatesExistingLink()
    {
        TrackEntityType<Link>();

        var link = new TestLink();
        var location = await PostTest("/api/links", link);
        var linkId = int.Parse(location.Split('/').Last());

        var importPayload = new[] { new { id = linkId, name = "Renamed Link" } };

        var response = await Request(HttpMethod.Post, "/api/links/import", importPayload);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var result = JsonHelper.Deserialize<ImportResult>(await response.Content.ReadAsStringAsync())!;
        result.Updated.Should().Be(1);
        result.Added.Should().Be(0);

        var links = App.GetDbContext()!.Links!.ToList();
        links.Should().ContainSingle();
        links[0].Id.Should().Be(linkId);
        links[0].Name.Should().Be("Renamed Link");
        links[0].Uid.Should().Be(link.Uid);
    }
}
