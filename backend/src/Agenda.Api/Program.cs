using Agenda.Api.Errors;
using Agenda.Application;
using Agenda.Infrastructure;
using Agenda.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Agenda")
    ?? throw new InvalidOperationException("Falta la cadena de conexión 'Agenda'.");
var timeZoneId = builder.Configuration["Business:TimeZone"]
    ?? throw new InvalidOperationException("Falta la zona horaria del negocio (Business:TimeZone).");

builder.Services.AddApplication(timeZoneId);
builder.Services.AddInfrastructure(connectionString);

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Agenda API"));
    await app.Services.SeedDevelopmentDataAsync();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();

// Para que las pruebas de integración puedan levantar la API con WebApplicationFactory<Program>.
public partial class Program;
