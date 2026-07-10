using System.Text.Json;
using ContextHub.Application;
using ContextHub.Infrastructure;

// ContextHub elevated helper.
//
// Usage:  ContextHub.ElevatedHelper.exe <request.json> <response.json>
//
// Reads a typed ElevatedRequest from <request.json>, validates it against the
// shell-location allowlist, applies the change set with optimistic preconditions,
// and writes an ElevatedResponse to <response.json>. Exit code 0 on success.
//
// The helper never accepts raw command lines or arbitrary registry paths; only
// the reversible disable marker on allowlisted shell keys can be written.

var json = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

if (args.Length < 2)
{
    Console.Error.WriteLine("Usage: ContextHub.ElevatedHelper <request.json> <response.json>");
    return 2;
}

var requestPath = args[0];
var responsePath = args[1];

ElevatedResponse response;
string operationId = "unknown";
try
{
    var requestBytes = await File.ReadAllBytesAsync(requestPath);
    var request = JsonSerializer.Deserialize<ElevatedRequest>(requestBytes, json)
        ?? throw new InvalidOperationException("Request could not be parsed.");
    operationId = request.OperationId;

    var registry = new WindowsRegistryGateway();
    var executor = new GatewayMutationExecutor(registry);
    var processor = new ElevatedRequestProcessor(executor);

    response = await processor.ProcessAsync(request);
}
catch (Exception ex)
{
    response = new ElevatedResponse
    {
        OperationId = operationId,
        Success = false,
        Error = ex.Message
    };
}

var responseBytes = JsonSerializer.SerializeToUtf8Bytes(response, json);
await File.WriteAllBytesAsync(responsePath, responseBytes);

return response.Success ? 0 : 1;
