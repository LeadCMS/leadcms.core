// <copyright file="LinkTests.cs" company="WavePoint Co. Ltd.">
// Licensed under the MIT license. See LICENSE file in the samples root for full license information.
// </copyright>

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

    [Theory]
    [InlineData("uid")]
    [InlineData("destination")]
    [InlineData("name")]
    public async Task UpdateLinkWithEmptyRequiredFieldIsRejectedTest(string field)
    {
        var link = new TestLink { Uid = $"empty_{field}_link" };
        var location = await PostTest("/api/links", link);

        await PatchTest(location, new Dictionary<string, object?> { [field] = string.Empty }, HttpStatusCode.UnprocessableEntity);

        var stored = await GetTest<LinkDetailsDto>(location);
        stored!.Uid.Should().Be(link.Uid);
        stored.Destination.Should().Be("https://google.com/");
        stored.Name.Should().Be("Google Link");
    }

    [Theory]
    [InlineData("uid", 255)]
    [InlineData("name", 255)]
    [InlineData("source", 255)]
    [InlineData("destination", 2048)]
    public async Task CreateLinkWithOverLimitFieldIsRejectedTest(string field, int maxLength)
    {
        var payload = new Dictionary<string, object?>
        {
            ["uid"] = $"limit_{field}_link",
            ["destination"] = "https://google.com/",
            ["name"] = "Limit Link",
            [field] = new string('x', maxLength + 1),
        };

        await PostTest("/api/links", payload, HttpStatusCode.UnprocessableEntity);
    }

    [Theory]
    [InlineData("uid", 255)]
    [InlineData("name", 255)]
    [InlineData("source", 255)]
    [InlineData("destination", 2048)]
    public async Task UpdateLinkWithOverLimitFieldIsRejectedTest(string field, int maxLength)
    {
        var location = await PostTest("/api/links", new TestLink { Uid = $"over_{field}_link" });

        await PatchTest(location, new Dictionary<string, object?> { [field] = new string('x', maxLength + 1) }, HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task CreateLinkWithFieldsAtTheLimitIsAcceptedTest()
    {
        var payload = new Dictionary<string, object?>
        {
            ["uid"] = new string('u', 255),
            ["destination"] = "https://google.com/" + new string('d', 2048 - 19),
            ["name"] = new string('n', 255),
            ["source"] = new string('s', 255),
        };

        await PostTest("/api/links", payload);
    }
}