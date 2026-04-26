using Microsoft.AspNetCore.Mvc;
using RestApi.DTOs;
using RestApi.Services;

namespace RestApi.Controllers;

[Route("api/[controller]")]
[ApiController]
public class AppointmentsController : ControllerBase
{
    private readonly IAppointmentsService _service;
    
    public AppointmentsController(IAppointmentsService service)
    {
        this._service = service;
    }
    
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] string? status, [FromQuery]string? patientLastName)
    {
        var results = await _service.GetAllAppointmentsAsync(status, patientLastName);
        if (results == null)
        {
            return NotFound();
        }
        return Ok(results);
    }

    [Route("{idAppointment}")]
    [HttpGet]
    public async Task<IActionResult> GetByID([FromRoute] int idAppointment)
    {
        var results = await _service.GetAppointmentByIdAsync(idAppointment);

        if (results == null)
        {
            return NotFound(new ErrorResponseDto 
            { 
                Message = $"Wizyta o ID {idAppointment} nie istnieje.",
                ErrorCode = 404
            });
        }
        return Ok(results);
    }


    [HttpPost]
    public async Task<IActionResult> Post([FromBody] CreateAppointmentRequestDto createAppointmentRequestDto)
    {
        if (createAppointmentRequestDto == null)
        {
            return BadRequest();
        }

        int statusCode = await _service.CreateAppointmentAsync(createAppointmentRequestDto);

        return statusCode switch
        {
            201 => CreatedAtAction(nameof(GetByID), new { idAppointment = createAppointmentRequestDto.IdAppointment},
                createAppointmentRequestDto),
            400 => BadRequest(new ErrorResponseDto { Message = "Błędne dane (data w przeszłości lub za długi opis).", ErrorCode = 400}),
            404 => NotFound(new ErrorResponseDto { Message = "Pacjent lub lekarz nie istnieje/jest nieaktywny.", ErrorCode = 404 }),
            409 => Conflict(new ErrorResponseDto { Message = "Termin jest już zajęty.", ErrorCode = 409 }),
            _ => StatusCode(500, new ErrorResponseDto{ Message = "Błąd serwera.", ErrorCode = 500 })
        };
    }

    [Route("{idAppointment}")]
    [HttpPut]
    public async Task<IActionResult> Put([FromRoute] int idAppointment,
        [FromBody] UpdateAppointmentRequestDto updateAppointmentRequestDto)
    {
        var statusCode = await _service.UpdateAppointmentAsync(idAppointment, updateAppointmentRequestDto);
        return statusCode switch
        {
            200 => Ok(),
            400 => BadRequest(new ErrorResponseDto { Message = "Wprowadzono błędny status wizyty.", ErrorCode = 400 }),
            404 => NotFound(new ErrorResponseDto { Message = "Wizyta nie istnieje.", ErrorCode = 404 }),
            409 => Conflict(new ErrorResponseDto { Message = "Termin jest już zajęty.", ErrorCode = 409 }),
            _ => StatusCode(500, new ErrorResponseDto{ Message = "Błąd serwera.", ErrorCode = 500 })
        };
    }

    [Route("{idAppointment}")]
    [HttpDelete]
    public async Task<IActionResult> Delete([FromRoute] int idAppointment)
    {
        var statusCode = await _service.DeleteAppointmentAsync(idAppointment);

        return statusCode switch
        {
            204 => NoContent(),
            404 => NotFound(new ErrorResponseDto { Message = "Nie znaleziono wizyty do usunięcia.", ErrorCode = 404 }),
            409 => Conflict(new ErrorResponseDto { Message = "Nie można usunąć wizyty o statusie 'Completed'.", ErrorCode = 409 }),
            _ => StatusCode(500, new ErrorResponseDto{ Message = "Błąd serwera.", ErrorCode = 500 })
        };
    }
}