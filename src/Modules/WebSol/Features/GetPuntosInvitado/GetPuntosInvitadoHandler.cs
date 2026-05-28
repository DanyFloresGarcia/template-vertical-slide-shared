using Shared.Abstractions.Interfaces;
using Shared.Abstractions.Models;
using WebSol.Infrastructure.External;
using WebSol.Infrastructure.External.PuntosInvitado;

namespace WebSol.Features.GetPuntosInvitado;

public sealed class GetPuntosInvitadoHandler : IHandler<GetPuntosInvitadoQuery, Result<PuntosInvitadoResponse>>
{
    private readonly IPuntosInvitadoClient _client;

    public GetPuntosInvitadoHandler(IPuntosInvitadoClient client)
    {
        _client = client;
    }

    public async Task<Result<PuntosInvitadoResponse>> HandleAsync(
        GetPuntosInvitadoQuery request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _client.GetPuntosAsync(request.IdJugador, request.StartDate, request.EndDate, cancellationToken);
            return Result<PuntosInvitadoResponse>.Success(response);
        }
        catch (TaskCanceledException ex) when (cancellationToken.IsCancellationRequested)
        {
            return Result<PuntosInvitadoResponse>.Failure(ex.Message, ErrorKind.Cancelled);
        }
        catch (TaskCanceledException ex)
        {
            return Result<PuntosInvitadoResponse>.Failure(ex.Message, ErrorKind.Upstream);
        }
        catch (HttpRequestException ex)
        {
            return Result<PuntosInvitadoResponse>.Failure(ex.Message, ErrorKind.Upstream);
        }
        catch (UpstreamResponseException ex)
        {
            return Result<PuntosInvitadoResponse>.Failure(ex.Message, ErrorKind.Upstream);
        }
        catch (Exception ex)
        {
            return Result<PuntosInvitadoResponse>.Failure(ex.Message, ErrorKind.Unknown);
        }
    }
}
