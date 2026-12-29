using System.Text;
using ChatZone.Core.Notifications;
using ChatZone.Features.Identity.Authentication.Login;
using ChatZone.Features.QuickMessages.Create;
using ChatZone.Matchmaking;
using ChatZone.Shared.Context;
using ChatZone.Shared.Context.Seed;
using ChatZone.Shared.Hubs;
using ChatZone.Shared.Middlewares;
using ChatZone.Shared.RateLimiting;
using ChatZone.Shared.Security;
using FluentValidation;
using FluentValidation.AspNetCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using Serilog.Events;

var builder = WebApplication.CreateBuilder(args); //zwraca obiekt i sluzy dla konfiguracji webowej
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();

builder.Host.UseSerilog((context, configuration) =>
    configuration
        .WriteTo.Console()
        .WriteTo.File(context.Configuration["LogSettings:FilePath"]!)
        .MinimumLevel.Information()
        .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
);

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAngular", policy =>
    {
        policy
            .WithOrigins(allowedOrigins!)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

var requestLimitSection = builder.Configuration.GetSection(RequestLimitOptions.SectionName);
var requestLimits = requestLimitSection.Get<RequestLimitOptions>() ?? new RequestLimitOptions();
requestLimits.ValidateLimitSettings(); //check rate limit settings before starting

builder.Services.Configure<RequestLimitOptions>(requestLimitSection);
builder.Services.AddSingleton<HubRateLimitFilter>();
builder.Services.AddRateLimiter(options => HttpRateLimiter.Configure(options, requestLimits));

builder.Services.AddHttpContextAccessor();
builder.Services.AddEndpointsApiExplorer(); //to create Swagger
builder.Services.AddSwaggerGen(); //to create Swagger
builder.Services.AddControllersWithViews(); //find all classes derived from ControllerBase which can be used
builder.Services.AddSignalR(options => options.AddFilter<HubRateLimitFilter>());
builder.Services.AddSingleton<ChatGroupManager>();

builder.Services.AddFluentValidationAutoValidation();
builder.Services.AddValidatorsFromAssemblyContaining<LoginValidator>();

builder.Services.AddMediatR(x => x.RegisterServicesFromAssemblies(typeof(CreateQuickMessageHandler).Assembly));

builder.Services.AddScoped<IToken, Token>();
builder.Services.AddScoped<IMatchmakingService, MatchmakingService>();
builder.Services.AddMemoryCache();

builder.Services.Configure<SmtpSettings>(builder.Configuration.GetSection("Gmail"));
builder.Services.AddTransient<EmailSender>();

builder.Services.AddDbContext<ChatZoneDbContext>(opt =>
{
    var connString = builder.Configuration.GetConnectionString("DefaultConnection");
    opt.UseSqlServer(connString);
});

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
}).AddJwtBearer(opt =>
{
    opt.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, //by who
        ValidateAudience = true, //for whom
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromMinutes(2),
        ValidIssuer = builder.Configuration["JWT:Issuer"],
        ValidAudience = builder.Configuration["JWT:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(builder.Configuration["JWT:SecretKey"] ?? throw new InvalidOperationException("JWT:SecretKey is not configured.")))
    };
    
    opt.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            var tokenFromCookie = context.Request.Cookies["AccessToken"];
            if (!string.IsNullOrEmpty(tokenFromCookie)) context.Token = tokenFromCookie;
            return Task.CompletedTask;
        },
        OnAuthenticationFailed = context =>
        {
            if (context.Exception.GetType() == typeof(SecurityTokenExpiredException)) context.Response.Headers["Token-expired"] = "true";
            return Task.CompletedTask;
        }
    };
});

builder.Services.AddAuthorization();

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-XSRF-TOKEN";
    options.Cookie.SameSite = SameSiteMode.None;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<ChatZoneDbContext>();
    await LocationSeeder.SeedAsync(dbContext, app.Logger);
}

app.UseMiddleware<ExceptionHandlerMiddleware>();
app.UseSerilogRequestLogging();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseCors("AllowAngular");
app.UseAuthentication();
app.UseRateLimiter(); //after authentication to count requests per user
app.UseAuthorization();
app.UseAntiforgery();

// validate Origin for WebSocket
var webSocketOptions = new WebSocketOptions();
foreach (var origin in allowedOrigins!) webSocketOptions.AllowedOrigins.Add(origin);
app.UseWebSockets(webSocketOptions);

app.MapHub<ChatZoneHub>("/chat").RequireAuthorization();

app.MapControllers();

app.Run();