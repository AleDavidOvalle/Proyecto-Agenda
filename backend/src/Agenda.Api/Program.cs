using Agenda.Api.Auth;
using Agenda.Api.Errors;
using Agenda.Api.OpenApi;
using Agenda.Api.Realtime;
using Agenda.Application;
using System.Security.Claims;
using Agenda.Application.Abstractions;
using Agenda.Application.Auth;
using Agenda.Application.Common;
using Agenda.Domain.Staff;
using Agenda.Infrastructure;
using Agenda.Infrastructure.Auth;
using Agenda.Infrastructure.Email;
using Agenda.Infrastructure.Jobs;
using Agenda.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Agenda")
    ?? throw new InvalidOperationException("Falta la cadena de conexión 'Agenda'.");
var timeZoneId = builder.Configuration["Business:TimeZone"]
    ?? throw new InvalidOperationException("Falta la zona horaria del negocio (Business:TimeZone).");
var publicUrl = builder.Configuration["App:PublicUrl"]
    ?? throw new InvalidOperationException("Falta la dirección de la página pública (App:PublicUrl).");
var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
var emailOptions = builder.Configuration.GetSection(EmailOptions.SectionName).Get<EmailOptions>() ?? new EmailOptions();
var jobsOptions = builder.Configuration.GetSection(JobsOptions.SectionName).Get<JobsOptions>() ?? new JobsOptions();

var businessName = builder.Configuration["Business:Name"]
    ?? throw new InvalidOperationException("Falta el nombre del negocio (Business:Name).");

builder.Services.AddApplication(timeZoneId, publicUrl, new BusinessProfile(businessName));
builder.Services.AddInfrastructure(connectionString, jwtOptions, emailOptions, jobsOptions);

// El panel manda el token en cada petición; aquí se revisa la firma, el emisor, la audiencia y que no esté vencido.
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = jwtOptions.CreateValidationParameters();

        // Los claims quedan con el nombre que tienen en el token ("sub", "name"), sin traducirlos a los de .NET.
        options.MapInboundClaims = false;

        // El navegador no deja poner el encabezado Authorization al abrir un WebSocket, así que SignalR manda el
        // token en la URL (?access_token=...). Solo se acepta así en /hubs; el resto de la API exige el encabezado.
        options.Events = new JwtBearerEvents
        {
            // D-26: la firma dice quién es, pero no si sigue activo ni qué rol tiene hoy. Se pregunta en cada petición
            // (una búsqueda por clave primaria): un usuario desactivado recibe 401, y el rol que vale es el de la base,
            // no el que se escribió en el token al iniciar sesión. También recibe 401 una sesión abierta con una
            // contraseña anterior, o un token sin versión, de antes de D-28.
            OnTokenValidated = async context =>
            {
                var auth = context.HttpContext.RequestServices.GetRequiredService<AuthService>();
                var role = context.Principal is { } principal
                           && Guid.TryParse(principal.FindFirstValue("sub"), out var id)
                           && int.TryParse(principal.FindFirstValue(PanelClaims.SessionVersion), out var sessionVersion)
                    ? await auth.GetCurrentRoleAsync(id, sessionVersion, context.HttpContext.RequestAborted)
                    : null;
                if (role is null)
                {
                    context.Fail("The session is no longer valid: the user is gone, deactivated or changed password.");
                    return;
                }

                var identity = (ClaimsIdentity)context.Principal!.Identity!;
                foreach (var stale in identity.FindAll(PanelClaims.Role).ToList())
                    identity.RemoveClaim(stale);
                identity.AddClaim(new Claim(PanelClaims.Role, role.Value.ToString()));
            },
            OnMessageReceived = context =>
            {
                var token = context.Request.Query["access_token"];
                if (!string.IsNullOrEmpty(token) && context.Request.Path.StartsWithSegments("/hubs"))
                    context.Token = token;
                return Task.CompletedTask;
            },
        };
    });
// D-25: [Authorize] solo pide la sesión; la configuración del negocio pide además el rol de dueño.
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(PanelPolicies.OwnerOnly, policy => policy.RequireClaim(PanelClaims.Role, nameof(StaffRole.Owner)));

builder.Services.AddControllers();
builder.Services.AddSignalR();
builder.Services.AddSingleton<IAgendaNotifier, SignalRAgendaNotifier>();
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<BearerSecurityTransformer>();
    options.AddOperationTransformer<BearerSecurityTransformer>();
});
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
{
    // Un 401 sin excepción es el de [Authorize] (no hay token, o es inválido o está vencido): también en español.
    if (context.ProblemDetails.Status == StatusCodes.Status401Unauthorized && context.Exception is null)
        context.ProblemDetails.Title = "Necesitas iniciar sesión.";

    // Y el 403 de una política: hay sesión, pero el rol no alcanza (D-25).
    if (context.ProblemDetails.Status == StatusCodes.Status403Forbidden && context.Exception is null)
        context.ProblemDetails.Title = "Tu usuario no tiene permiso para esto. Pídeselo al dueño del negocio.";
});
builder.Services.AddExceptionHandler<ApiExceptionHandler>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages(); // Las respuestas de error sin cuerpo (como el 401 de [Authorize]) salen como ProblemDetails.

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Agenda API"));
    await app.Services.SeedDevelopmentDataAsync();
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<AgendaHub>(AgendaHub.Path);

app.Run();

// Para que las pruebas de integración puedan levantar la API con WebApplicationFactory<Program>.
public partial class Program;
