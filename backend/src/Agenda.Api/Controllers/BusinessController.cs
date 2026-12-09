using Agenda.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace Agenda.Api.Controllers;

[ApiController]
[Route("api/business")]
public sealed class BusinessController(BusinessProfile business) : ControllerBase
{
    /// <summary>El nombre del negocio, para mostrarlo en la página pública.</summary>
    [HttpGet]
    public BusinessProfile Get() => business;
}
