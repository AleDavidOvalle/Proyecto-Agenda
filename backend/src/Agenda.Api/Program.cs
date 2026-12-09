using Agenda.Api.Errors;
using Agenda.Api.OpenApi;
using Agenda.Application;
using Agenda.Infrastructure;
using Agenda.Infrastructure.Auth;
using Agenda.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Agenda")
    ?? throw new InvalidOperationException("Falta la cadena de conexión 'Agenda'.");
var timeZoneId = builder.Configuration["Business:TimeZone"]
    ?? throw new InvalidOperationException("Falta la zona horaria del negocio (Business:TimeZone).");
var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();

builder.Services.AddApplication(timeZoneId);
builder.Services.AddInfrastructure(connectionString, jwtOptions);

// El panel manda el token en cada petición; aquí se revisa la firma, el emisor, la audiencia y que no esté vencido.
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options => options.TokenValidationParameters = jwtOptions.CreateValidationParameters());
builder.Services.AddAuthorization();

builder.Services.AddControllers();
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

app.Run();

// Para que las pruebas de integración puedan levantar la API con WebApplicationFactory<Program>.
public partial class Program;
