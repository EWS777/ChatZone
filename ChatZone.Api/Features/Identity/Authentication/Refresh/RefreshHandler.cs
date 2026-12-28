using System.IdentityModel.Tokens.Jwt;
using ChatZone.Core.Extensions.Exceptions;
using ChatZone.Shared.Context;
using ChatZone.Shared.DTOs;
using ChatZone.Shared.Security;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ChatZone.Features.Identity.Authentication.Refresh;

public class RefreshHandler(
    ChatZoneDbContext dbContext,
    IToken token,
    IConfiguration configuration) : IRequestHandler<RefreshRequest, Result<RefreshResponse>>
{
    public async Task<Result<RefreshResponse>> Handle(RefreshRequest request, CancellationToken cancellationToken)
    {
        var hashedRefreshToken = SecurityHelper.HashRefreshToken(request.RefreshToken);
        
        var person = await dbContext.Persons.SingleOrDefaultAsync(x => x.RefreshToken == hashedRefreshToken, cancellationToken);
        
        if (person is null) return Result<RefreshResponse>.Failure(new SecurityTokenException("Invalid refresh token!"));

        if (person.RefreshTokenExp < DateTimeOffset.UtcNow) return Result<RefreshResponse>.Failure(new ExpiredTokenException("Refresh token expired"));

        var generatedAccessToken = token.GenerateJwtToken(person.Username, person.Role, person.IdPerson);
        var newRefreshToken = SecurityHelper.GenerateRefreshToken();

        var newHashedRefreshToken = SecurityHelper.HashRefreshToken(newRefreshToken);
        var newExpiration = DateTimeOffset.UtcNow.AddDays(double.Parse(configuration["JWT:RefreshTokenExpDays"]!));
        
        // Set new token, if current token the same as in the database
        var isUpdatedToken = await dbContext.Persons
            .Where(x => x.IdPerson == person.IdPerson && x.RefreshToken == hashedRefreshToken)
            .ExecuteUpdateAsync(x => x
                .SetProperty(p => p.RefreshToken, newHashedRefreshToken)
                .SetProperty(p => p.RefreshTokenExp, newExpiration), cancellationToken);
        if (isUpdatedToken == 0) return Result<RefreshResponse>.Failure(new SecurityTokenException("Invalid refresh token!"));
        
        return Result<RefreshResponse>.Ok(new RefreshResponse
        {
            AccessToken = new JwtSecurityTokenHandler().WriteToken(generatedAccessToken),
            RefreshToken = newRefreshToken
        });
    }
}