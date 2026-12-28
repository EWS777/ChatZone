using ChatZone.Core.Extensions.Exceptions;
using ChatZone.Shared.Context;
using ChatZone.Shared.DTOs;
using ChatZone.Shared.Hubs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ChatZone.Features.Identity.Authentication.Logout;

public class LogoutHandler(ChatZoneDbContext dbContext, ChatGroupManager chatGroupManager) : IRequestHandler<LogoutRequest, Result<bool>>
{
    public async Task<Result<bool>> Handle(LogoutRequest request, CancellationToken cancellationToken)
    {
        var person = await dbContext.Persons.SingleOrDefaultAsync(x => x.IdPerson == request.IdPerson, cancellationToken);
        if (person is null) return Result<bool>.Failure(new NotFoundException("The person does not exist!"));

        person.RefreshToken = "";
        person.RefreshTokenExp = DateTimeOffset.UtcNow.AddDays(-1);

        await dbContext.SaveChangesAsync(cancellationToken);
        chatGroupManager.AbortConnections(request.IdPerson);
        
        return Result<bool>.Ok(true);
    }
}