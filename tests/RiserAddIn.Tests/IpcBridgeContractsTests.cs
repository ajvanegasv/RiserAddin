using System.IO;
using System.Text.Json;
using RiserAddIn.Contracts;
using Xunit;

namespace RiserAddIn.Tests;

/// <summary>
///     Unit tests verifying IPC contracts, message serialization, and NDJSON streaming framing.
/// </summary>
public sealed class IpcBridgeContractsTests
{
    [Fact]
    public async Task BridgeMessageFraming_ShouldWriteAndReadRequest_ViaNdjsonStream()
    {
        using var stream = new MemoryStream();

        var originalRequest = new BridgeRequest
        {
            Id = "req-001",
            Command = BridgeConstants.Commands.InspectProject,
            PayloadJson = null
        };

        await BridgeMessageFraming.WriteMessageAsync(stream, originalRequest);

        // Reset stream position to read
        stream.Position = 0;

        var deserializedRequest = await BridgeMessageFraming.ReadMessageAsync<BridgeRequest>(stream);

        Assert.NotNull(deserializedRequest);
        Assert.Equal(originalRequest.Id, deserializedRequest.Id);
        Assert.Equal(originalRequest.Command, deserializedRequest.Command);
        Assert.Null(deserializedRequest.PayloadJson);
    }

    [Fact]
    public async Task BridgeMessageFraming_ShouldWriteAndReadResponse_ViaNdjsonStream()
    {
        using var stream = new MemoryStream();

        var originalResponse = BridgeResponse.Ok("res-001", """{"levels":[]}""");

        await BridgeMessageFraming.WriteMessageAsync(stream, originalResponse);

        stream.Position = 0;

        var deserializedResponse = await BridgeMessageFraming.ReadMessageAsync<BridgeResponse>(stream);

        Assert.NotNull(deserializedResponse);
        Assert.Equal("res-001", deserializedResponse.Id);
        Assert.True(deserializedResponse.Success);
        Assert.Equal(BridgeErrorCode.None, deserializedResponse.ErrorCode);
        Assert.Equal("""{"levels":[]}""", deserializedResponse.DataJson);
    }

    [Fact]
    public async Task BridgeMessageFraming_ShouldReadMultipleConsecutiveMessages_InSameStream()
    {
        using var stream = new MemoryStream();

        var req1 = BridgeRequest.Create(BridgeConstants.Commands.InspectProject);
        var req2 = BridgeRequest.Create(BridgeConstants.Commands.GetSystemTopology, "AFS-01");
        var req3 = BridgeRequest.Create(BridgeConstants.Commands.GenerateRiser, "{}");

        await BridgeMessageFraming.WriteMessageAsync(stream, req1);
        await BridgeMessageFraming.WriteMessageAsync(stream, req2);
        await BridgeMessageFraming.WriteMessageAsync(stream, req3);

        stream.Position = 0;

        var read1 = await BridgeMessageFraming.ReadMessageAsync<BridgeRequest>(stream);
        var read2 = await BridgeMessageFraming.ReadMessageAsync<BridgeRequest>(stream);
        var read3 = await BridgeMessageFraming.ReadMessageAsync<BridgeRequest>(stream);
        var readEof = await BridgeMessageFraming.ReadMessageAsync<BridgeRequest>(stream);

        Assert.NotNull(read1);
        Assert.Equal(req1.Id, read1.Id);
        Assert.NotNull(read2);
        Assert.Equal(req2.Id, read2.Id);
        Assert.NotNull(read3);
        Assert.Equal(req3.Id, read3.Id);
        Assert.Null(readEof);
    }

    [Theory]
    [InlineData(BridgeErrorCode.None)]
    [InlineData(BridgeErrorCode.NoDocument)]
    [InlineData(BridgeErrorCode.ReadOnlyDocument)]
    [InlineData(BridgeErrorCode.SystemNotFound)]
    [InlineData(BridgeErrorCode.InvalidPayload)]
    [InlineData(BridgeErrorCode.TransactionFailed)]
    [InlineData(BridgeErrorCode.ExecutionTimeout)]
    [InlineData(BridgeErrorCode.InternalError)]
    public void BridgeResponse_ShouldRoundtripErrorCodeSerialization(BridgeErrorCode errorCode)
    {
        var response = BridgeResponse.Error("err-test", errorCode, "Detailed test error message.");

        var json = JsonSerializer.Serialize(response);
        var deserialized = JsonSerializer.Deserialize<BridgeResponse>(json);

        Assert.NotNull(deserialized);
        Assert.Equal("err-test", deserialized.Id);
        Assert.False(deserialized.Success);
        Assert.Equal(errorCode, deserialized.ErrorCode);
        Assert.Equal("Detailed test error message.", deserialized.ErrorMessage);
    }
}
