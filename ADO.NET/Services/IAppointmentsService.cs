using RestApi.DTOs;

namespace RestApi.Services;

public interface IAppointmentsService
{
    Task<IEnumerable<AppointmentListDto>> GetAllAppointmentsAsync(string? status, string? patientLastName);

    Task<AppointmentDetailsDto?> GetAppointmentByIdAsync(int idAppointment);
    
    Task<int> CreateAppointmentAsync(CreateAppointmentRequestDto dto);
    
    Task<int> UpdateAppointmentAsync(int idAppointment, UpdateAppointmentRequestDto dto);
    
    Task<int> DeleteAppointmentAsync(int idAppointment);
}