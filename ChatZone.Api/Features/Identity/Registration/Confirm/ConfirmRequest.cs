using ChatZone.Shared.DTOs;
using MediatR;

namespace ChatZone.Features.Identity.Registration.Confirm;

public class ConfirmRequest : IRequest<Result<bool>>
{
    public required string Token { get; init; }
}