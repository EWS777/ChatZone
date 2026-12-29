using ChatZone.Features.Identity.Registration.Confirm;
using ChatZone.Features.Identity.Registration.Reconfirm;
using ChatZone.Features.Identity.Registration.Register;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ChatZone.Shared.RateLimiting;

namespace ChatZone.Features.Identity.Registration;

[ApiController]
[Route("[controller]")]
public class RegistrationController(IMediator mediator) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost]
    [Route("register")]
    [EnableRateLimiting(HttpRateLimiter.Email)]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(request, cancellationToken);
        return result.Match<IActionResult>(_ => Ok(new { message = "Completed!" }), x => throw x);
    }
    
    [AllowAnonymous]
    [HttpPost]
    [Route("confirm")]
    [EnableRateLimiting(HttpRateLimiter.Auth)]
    public async Task<IActionResult> Confirm([FromQuery] string token, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new ConfirmRequest { Token = token }, cancellationToken);
        
        return result.Match<IActionResult>(_ => Ok(new { message = "Email has been confirmed!" }), x => throw x);
    }

    [AllowAnonymous]
    [HttpPost]
    [Route("reconfirm")]
    [EnableRateLimiting(HttpRateLimiter.Email)]
    public async Task<IActionResult> Reconfirm([FromQuery] string email, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new ReconfirmRequest { Email = email }, cancellationToken);
        return result.Match<IActionResult>(_ => Ok(new { message = "Link was sent!" }), x => throw x);
    }
}