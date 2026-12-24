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
}
