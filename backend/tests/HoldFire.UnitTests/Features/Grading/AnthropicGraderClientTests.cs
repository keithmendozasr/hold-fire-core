using System.Net;
using System.Text;
using System.Text.Json;
using HoldFire.Api.Features.Grading;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace HoldFire.UnitTests.Features.Grading;

/// <summary>PRD 0005 T2 and T3: what the Claude adapter sends, and how it reads each ending, over a fake connection.</summary>
[TestFixture]
public class AnthropicGraderClientTests
{
    private static readonly GraderRequest Request = new(
        GraderTask.Grade,
        "INSTRUCTIONS",
        "SCENARIO",
        "ANSWER",
        GraderSchemas.For(GraderTask.Grade));

    private static string Message(
        string stopReason,
        string text = "{}") =>
        JsonSerializer.Serialize(new
        {
            id = "msg_1",
            type = "message",
            role = "assistant",
            model = "claude-sonnet-5-6",
            content = new object[]
            {
                new { type = "thinking", thinking = "", signature = "sig" },
                new { type = "text", text, citations = (object?)null },
            },
            stop_reason = stopReason,
            stop_sequence = (string?)null,
            usage = new
            {
                input_tokens = 120,
                output_tokens = 40,
                cache_read_input_tokens = 900,
                cache_creation_input_tokens = 7,
            },
        });

    private static async Task<(GraderReply Reply, FakeConnection Connection)> SendAsync(
        HttpStatusCode status,
        string body)
    {
        var connection = new FakeConnection(status, body);
        var client = new AnthropicGraderClient(
            AnthropicGraderClient.CreateSdkClient("test-key", new HttpClient(connection)),
            Options.Create(new GraderOptions()),
            NullLogger<AnthropicGraderClient>.Instance);

        return (await client.SendAsync(Request, CancellationToken.None), connection);
    }

    private sealed class FakeConnection(
        HttpStatusCode status,
        string body) : HttpMessageHandler
    {
        public List<JsonElement> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Requests.Add(JsonSerializer.Deserialize<JsonElement>(await request.Content!.ReadAsStringAsync(cancellationToken)));

            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    [Test]
    public async Task TheAnswerIsSentApartFromTheCachedInstructionsAndScenario()
    {
        var (_, connection) = await SendAsync(HttpStatusCode.OK, Message("end_turn"));
        var sent = connection.Requests.Single();
        var system = sent.GetProperty("system")[0];
        var messages = sent.GetProperty("messages");
        var scenario = messages[0].GetProperty("content")[0];

        Assert.That(system.GetProperty("text").GetString(), Is.EqualTo("INSTRUCTIONS"));
        Assert.That(system.TryGetProperty("cache_control", out _), Is.True);
        Assert.That(scenario.GetProperty("text").GetString(), Is.EqualTo("SCENARIO"));
        Assert.That(scenario.TryGetProperty("cache_control", out _), Is.True);
        Assert.That(messages.GetArrayLength(), Is.EqualTo(2));
        Assert.That(messages[1].GetProperty("role").GetString(), Is.EqualTo("user"));
        Assert.That(messages[1].GetProperty("content").GetString(), Is.EqualTo("ANSWER"));
    }

    [Test]
    public async Task TheModelEffortAndSchemaAreSent()
    {
        var (_, connection) = await SendAsync(HttpStatusCode.OK, Message("end_turn"));
        var sent = connection.Requests.Single();
        var output = sent.GetProperty("output_config");

        Assert.That(sent.GetProperty("model").GetString(), Is.EqualTo("claude-sonnet-5-6"));
        Assert.That(output.GetProperty("effort").GetString(), Is.EqualTo("medium"));
        Assert.That(
            JsonElement.DeepEquals(
                output.GetProperty("format").GetProperty("schema"),
                JsonSerializer.Deserialize<JsonElement>(Request.OutputSchema)),
            Is.True);
    }

    [TestCase("end_turn", GraderStop.Completed)]
    [TestCase("refusal", GraderStop.Refused)]
    [TestCase("max_tokens", GraderStop.Incomplete)]
    [TestCase("schema_enforcement_failed", GraderStop.Incomplete)]
    [TestCase("a_reason_added_later", GraderStop.Incomplete)]
    public async Task OnlyANormalEndCountsAsAnAnswer(
        string stopReason,
        GraderStop expected)
    {
        var (reply, _) = await SendAsync(HttpStatusCode.OK, Message(stopReason, "{\"feedback\":\"Text.\"}"));

        Assert.That(reply.Stop, Is.EqualTo(expected));
        Assert.That(reply.Text, Is.EqualTo("{\"feedback\":\"Text.\"}"));
        Assert.That(reply.Usage, Is.EqualTo(new GraderUsage(120, 40, 900, 7)));
    }

    [TestCase(429, GraderStop.RateLimited)]
    [TestCase(400, GraderStop.Unavailable)]
    [TestCase(401, GraderStop.Unavailable)]
    [TestCase(500, GraderStop.Unavailable)]
    [TestCase(529, GraderStop.Unavailable)]
    public async Task AProviderErrorIsReportedAfterASingleRequest(
        int status,
        GraderStop expected)
    {
        var (reply, connection) = await SendAsync(
            (HttpStatusCode)status,
            """{"type":"error","error":{"type":"api_error","message":"No."}}""");

        Assert.That(reply.Stop, Is.EqualTo(expected));
        Assert.That(connection.Requests, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task ABodyThatIsNotAMessageIsReportedAsAnOutage()
    {
        var (reply, _) = await SendAsync(HttpStatusCode.OK, "<html>Bad gateway</html>");

        Assert.That(reply.Stop, Is.EqualTo(GraderStop.Unavailable));
    }
}
