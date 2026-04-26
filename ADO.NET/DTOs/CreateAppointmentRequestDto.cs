using System.ComponentModel.DataAnnotations;

namespace RestApi.DTOs;

public class CreateAppointmentRequestDto
{
    [Range(1, int.MaxValue)]
    public int? IdAppointment { get; set; }
    [Range(1, int.MaxValue)]
    public int PatientId { get; set; }
    [Range(1, int.MaxValue)]
    public int DoctorId { get; set; }
    public DateTime AppointmentDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string? InternalNotes { get; set; }
}