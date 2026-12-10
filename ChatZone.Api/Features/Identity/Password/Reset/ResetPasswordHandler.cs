using ChatZone.Core.Extensions.Exceptions;
using ChatZone.Core.Notifications;
using ChatZone.Shared.Context;
using ChatZone.Shared.DTOs;
using ChatZone.Shared.Security;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ChatZone.Features.Identity.Password.Reset;

public class ResetPasswordHandler(
    ChatZoneDbContext dbContext,
    IConfiguration configuration,
    EmailSender emailSender) : IRequestHandler<ResetPasswordRequest, Result<bool>>
{
    public async Task<Result<bool>> Handle(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        var person = await dbContext.Persons.SingleOrDefaultAsync(x => x.Email == request.Email, cancellationToken);
        // the same response as for existing email, to prevent to guess which email really exist
        if (person is null) return Result<bool>.Ok(true);

        var passwordResetToken = SecurityHelper.GenerateRefreshToken();
        person.PasswordResetToken = SecurityHelper.HashRefreshToken(passwordResetToken);
        person.PasswordResetTokenExp = DateTimeOffset.UtcNow.AddMinutes(double.Parse(configuration["JWT:ResetPasswordTokenExpMinutes"]!));
        
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            
            await emailSender.ResetPassword(person.Email, passwordResetToken, cancellationToken);
            
            await transaction.CommitAsync(cancellationToken);
            
            return Result<bool>.Ok(true);
        }
        catch (Exception)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Result<bool>.Failure(new BackendException());
        }
    }
}