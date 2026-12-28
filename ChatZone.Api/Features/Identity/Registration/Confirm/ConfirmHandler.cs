using ChatZone.Core.Extensions.Exceptions;
using ChatZone.Core.Models.Enums;
using ChatZone.Shared.Context;
using ChatZone.Shared.DTOs;
using ChatZone.Shared.Security;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ChatZone.Features.Identity.Registration.Confirm;

public class ConfirmHandler(ChatZoneDbContext dbContext) : IRequestHandler<ConfirmRequest, Result<bool>>
{
    public async Task<Result<bool>> Handle(ConfirmRequest request, CancellationToken cancellationToken)
    {
        var currentHashedEmailConfirmToken = SecurityHelper.HashRefreshToken(request.Token);
        var person = await dbContext.Persons.SingleOrDefaultAsync(x => x.EmailConfirmToken == currentHashedEmailConfirmToken, cancellationToken);
        
        if (person is null || person.EmailConfirmTokenExp < DateTimeOffset.UtcNow) return Result<bool>.Failure(new ExpiredTokenException("The activation link is not correct or time activate is expired! Please confirm your email again."));
        
        person.Role = PersonRole.User;
        person.EmailConfirmToken = null;
        person.EmailConfirmTokenExp = null;
        
        await dbContext.SaveChangesAsync(cancellationToken);

        return Result<bool>.Ok(true);
    }
}