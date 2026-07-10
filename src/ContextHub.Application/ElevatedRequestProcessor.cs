using ContextHub.Domain;

namespace ContextHub.Application;

/// <summary>
/// Executes a privileged mutation request with defense in depth. Regardless of what
/// the caller sends, the processor:
///  1. Rejects any change set that is not fully allowlisted (see <see cref="RegistryKeyAllowlist"/>).
///  2. Applies changes through <see cref="GatewayMutationExecutor"/>, which enforces
///     optimistic preconditions so stale/tampered requests cannot clobber live values.
///
/// This runs inside the elevated helper process. It is pure with respect to IO so it
/// can be unit tested against an in-memory registry without elevation.
/// </summary>
public sealed class ElevatedRequestProcessor
{
    private readonly IRegistryMutationExecutor _executor;

    public ElevatedRequestProcessor(IRegistryMutationExecutor executor) => _executor = executor;

    public async Task<ElevatedResponse> ProcessAsync(
        ElevatedRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!RegistryKeyAllowlist.IsAllowedChangeSet(request.Changes))
        {
            return new ElevatedResponse
            {
                OperationId = request.OperationId,
                Success = false,
                Error = "Request rejected: one or more changes are outside the allowlisted shell locations."
            };
        }

        try
        {
            await _executor.ApplyAsync(request.Changes, cancellationToken);
            return new ElevatedResponse { OperationId = request.OperationId, Success = true };
        }
        catch (PreconditionFailedException ex)
        {
            return new ElevatedResponse
            {
                OperationId = request.OperationId,
                Success = false,
                Error = $"Precondition failed: {ex.Message}"
            };
        }
        catch (Exception ex)
        {
            return new ElevatedResponse
            {
                OperationId = request.OperationId,
                Success = false,
                Error = ex.Message
            };
        }
    }
}
