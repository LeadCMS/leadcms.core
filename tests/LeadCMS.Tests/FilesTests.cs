// <copyright file="FilesTests.cs" company="WavePoint Co. Ltd.">
// Licensed under the MIT license. See LICENSE file in the samples root for full license information.
// </copyright>

using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace LeadCMS.Tests;

public class FilesTests : BaseTestAutoLogin
{
    [Theory]
    [InlineData("doc-2mb.doc", 1024 * 1024 * 2, false)]
    [InlineData("doc-500kb.doc", 1024 * 512, true)]
    [InlineData("mp4-5mb.mp4", 1024 * 1024 * 5, false)]
    [InlineData("txt-500kb.txt", 1024 * 512, true)]
    [InlineData("zip-1mb.zip", 1024 * 1024, true)]
    [InlineData("zip-5mb.zip", 1024 * 1024 * 5, false)]
    public async Task CreateAndGetFileTest(string fileName, int fileSize, bool shouldBePositive)
    {
        var result = await CreateAndGetFile(fileName, fileSize);
        result.Should().Be(shouldBePositive);
    }

    [Theory]
    [InlineData("HelloWorld-ThisIs---     ...DotNet.txt", "helloworld-thisis----...dotnet.txt", 1024)]
    [InlineData("my_document_file.txt", "my-document-file.txt", 1024)]
    public async Task TransliterationAndSlugifyTest(string fileName, string expectedTransliteratedName, int fileSize)
    {
        var testFile = new TestFile(fileName, fileSize);

        var postResult = await PostTest("/api/files", testFile);
        postResult.Item2.Should().BeTrue();

        var convertedFileName = Regex.Match(postResult.Item1, @"\/api\/files\/\S+\/(\S+.\S+)").Groups[1].Value;
        convertedFileName.Should().Match(expectedTransliteratedName);

        var fileStream = await GetFileTest(postResult.Item1);
        fileStream.Should().NotBeNull();

        CompareStreams(fileStream!, fileStream!).Should().BeTrue();
    }

    [Theory]
    [InlineData("doc-1mb.doc", 1024 * 1024)]
    [InlineData("txt-500kb.txt", 1024 * 512)]
    [InlineData("zip-3mb.zip", 1024 * 1024 * 3)]
    public async Task UpdateFileTest(string fileName, int fileSize)
    {
        await CreateAndGetFile(fileName, fileSize);
        var nonModifiedStream = await GetFileTest($"/api/files/{TestFile.Scope}/{fileName}");

        var testFile = new TestFile(fileName, fileSize);

        var postResult = await PostTest("/api/files", testFile);
        postResult.Item2.Should().BeTrue();

        var fileStream = await GetFileTest(postResult.Item1);
        fileStream.Should().NotBeNull();

        CompareStreams(nonModifiedStream!, fileStream!).Should().BeTrue();
        CompareStreams(testFile.DataBuffer, fileStream!).Should().BeTrue();
    }

    [Fact]
    public async Task CreateFileAnonymousTest()
    {
        var testFile = new TestFile("zip-1mb.zip", 1024 * 1024);

        Logout();
        await PostTest("/api/files", testFile, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task CreateFileWithTruncatedBodyTest()
    {
        // Arrange — build a multipart/form-data body by hand whose File part is present but whose
        // closing boundary is missing, i.e. the upload stream ends mid-part. This is the realistic
        // "truncated upload" case: the client began sending a file but the body stopped early.
        var boundary = "LeadCMSTruncatedBoundary1234567890abcdef";
        var body = new StringBuilder();
        body.Append("--").Append(boundary).Append("\r\n");
        body.Append("Content-Disposition: form-data; name=\"File\"; filename=\"truncated.txt\"\r\n");
        body.Append("Content-Type: text/plain\r\n");
        body.Append("\r\n");
        body.Append("the start of the file content that will be cut off before the closing boundary");

        // Note: the terminating "\r\n--" + boundary + "--\r\n" is deliberately omitted so the body
        // ends while the multipart parser is still inside the File part.
        var bodyBytes = Encoding.UTF8.GetBytes(body.ToString());

        using var content = new ByteArrayContent(bodyBytes);
        content.Headers.TryAddWithoutValidation("Content-Type", $"multipart/form-data; boundary={boundary}");

        var request = new HttpRequestMessage(HttpMethod.Post, "/api/files") { Content = content };
        request.Headers.Authorization = GetAuthenticationHeaderValue();

        // Act
        var response = await client.SendAsync(request);

        // Assert — the truncated stream is rejected during model binding (the multipart reader hits
        // end-of-stream and throws IOException, which surfaces as an invalid model state → 422).
        // It is NOT a 500 and NOT silently accepted: the controller's synchronous
        // Stream.ReadExactly (FilesController.cs:41) never runs.
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task GetFileAnonymousTest()
    {
        var testFile = new TestFile("zip-2mb.zip", 1024 * 1024 * 2);

        var postResult = await PostTest("/api/files", testFile);
        postResult.Item2.Should().BeTrue();

        Logout();
        var fileStream = await GetFileTest(postResult.Item1, HttpStatusCode.OK);
        fileStream.Should().NotBeNull();

        CompareStreams(testFile.DataBuffer, fileStream!).Should().BeTrue();
    }

    public async Task<bool> CreateAndGetFile(string fileName, int fileSize)
    {
        var testFile = new TestFile(fileName, fileSize);

        var postResult = await PostTest("/api/files", testFile);
        if (!postResult.Item2)
        {
            return false;
        }

        var fileStream = await GetFileTest(postResult.Item1);
        if (fileStream == null)
        {
            return false;
        }

        return CompareStreams(testFile.DataBuffer, fileStream!);
    }

    private bool CompareStreams(Stream s1, Stream s2)
    {
        if (s1.Length != s2.Length)
        {
            return false;
        }

        var s1Hash = string.Concat(SHA1.HashData(((MemoryStream)s1).ToArray()).Select(b => b.ToString("x2")));
        var s2Hash = string.Concat(SHA1.HashData(((MemoryStream)s2).ToArray()).Select(b => b.ToString("x2")));

        return string.Equals(s1Hash, s2Hash, StringComparison.Ordinal);
    }

    private async Task<(string, bool)> PostTest(string url, TestFile payload)
    {
        var response = await Request(HttpMethod.Post, url, payload);
        if (response.StatusCode != HttpStatusCode.Created)
        {
            return (string.Empty, false);
        }

        var json = response.Content.ReadAsStringAsync().Result;
        if (json.Contains("location"))
        {
            json = json.Split(':').Last().Replace("}", string.Empty).Replace("\"", string.Empty).Trim();
            return (json, true);
        }

        return (string.Empty, false);
    }

    private Task<HttpResponseMessage> Request(HttpMethod method, string url, TestFile? payload)
    {
        var request = new HttpRequestMessage(method, url);

        if (payload != null)
        {
            var content = new MultipartFormDataContent();
            content.Add(new StreamContent(payload.DataBuffer), "File", payload.File!.Name);
            content.Add(new StringContent(payload.ScopeUid), "ScopeUid");

            request.Content = content;
        }

        request.Headers.Authorization = GetAuthenticationHeaderValue();

        return client.SendAsync(request);
    }

    private async Task<Stream?> GetFileTest(string url, HttpStatusCode expectedCode = HttpStatusCode.OK)
    {
        var response = await GetTest(url, expectedCode);

        if (expectedCode == HttpStatusCode.OK)
        {
            return await response.Content.ReadAsStreamAsync();
        }

        return null;
    }
}