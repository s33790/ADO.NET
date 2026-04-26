using System.Data;
using Microsoft.Data.SqlClient;
using RestApi.DTOs;

namespace RestApi.Services;

public class AppointmentsService : IAppointmentsService
{
    private readonly string _connectionString;
    
    public AppointmentsService(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection");
    }

    public async Task<IEnumerable<AppointmentListDto>> GetAllAppointmentsAsync(string? status, string? patientLastName)
    {
        // var query = "SELECT IdAppointment, AppointmentDate, Status, Reason FROM dbo.Appointments WHERE IdAppointment = @IdAppointment;";
        
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand("""
                                                 SELECT 
                                                     a.IdAppointment,
                                                     a.AppointmentDate, 
                                                     a.Status,
                                                     a.Reason,
                                                     p.FirstName + ' ' + p.LastName AS PatientFullName,
                                                     p.Email AS PatientEmail,
                                                     d.FirstName + ' ' + d.LastName AS DoctorFullName,
                                                     a.InternalNotes,
                                                     a.CreatedAt
                                                 FROM dbo.Appointments a
                                                 JOIN dbo.Patients p ON a.IdPatient = p.IdPatient
                                                 JOIN dbo.Doctors d ON a.IdDoctor = d.IdDoctor
                                                 """, connection
                                                 );

        if (!string.IsNullOrWhiteSpace(status))
        {
            command.CommandText += " WHERE a.Status = @Status";
            command.Parameters.Add("@Status", SqlDbType.NVarChar).Value = status;            
        }

        if (!string.IsNullOrWhiteSpace(patientLastName))
        {
            string prefix = command.CommandText.Contains("WHERE") ? " AND" : " WHERE";
            command.CommandText += $"{prefix} p.LastName LIKE @LastName";
            command.Parameters.Add("@LastName", SqlDbType.VarChar).Value = patientLastName;

        }
        
        var reader = await command.ExecuteReaderAsync();

        var appointments = new List<AppointmentListDto>();
        while (await reader.ReadAsync())
        {
            var appointment = new AppointmentListDto()
            {
                IdAppointment = reader.GetInt32(0),
                AppointmentDate = reader.GetDateTime(1),
                Status = reader.GetString(2),
                Reason = reader.GetString(3),
                PatientFullName = reader.GetString(4),
                PatientEmail = reader.GetString(5),
                DoctorFullName = reader.GetString(6),
                InternalNotes = reader.IsDBNull(7)? null : reader.GetString(7),
                CreatedAt = reader.GetDateTime(8)
            };
            appointments.Add(appointment);
        }
        return appointments;
    }

    public async Task<AppointmentDetailsDto?> GetAppointmentByIdAsync(int idAppointment)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand("""
                                                 SELECT 
                                                     a.IdAppointment,
                                                     a.AppointmentDate,
                                                     a.Status,
                                                     a.Reason,
                                                     p.FirstName + ' ' + p.LastName AS PatientFullName,
                                                     p.Email AS PatientEmail,
                                                     d.FirstName + ' ' + d.LastName AS DoctorFullName
                                                 FROM dbo.Appointments a
                                                 JOIN dbo.Patients p ON a.IdPatient = p.IdPatient
                                                 JOIN dbo.Doctors d ON a.IdDoctor = d.IdDoctor
                                                 WHERE a.IdAppointment = @IdAppointment;
                                                 """, connection
        );
        command.Parameters.Add("@IdAppointment", SqlDbType.Int).Value = idAppointment;
        
        var reader = await command.ExecuteReaderAsync();

        if (await reader.ReadAsync())
        {
            return new AppointmentDetailsDto()
            {
                IdAppointment = reader.GetInt32(0),
                AppointmentDate = reader.GetDateTime(1),
                Status = reader.GetString(2),
                Reason = reader.GetString(3),
                PatientFullName = reader.GetString(4), 
                PatientEmail = reader.GetString(5),
                DoctorFullName = reader.GetString(6),
            };
        }
        return null;
    }

    public async Task<int> CreateAppointmentAsync(CreateAppointmentRequestDto dto)
    {
        if (dto.AppointmentDate <= DateTime.Now)
        {
            return 400;
        }

        if (string.IsNullOrWhiteSpace(dto.Reason) || dto.Reason.Length > 250)
        {
            return 400;
        }
        
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        
        await using var queryActivePatient = new SqlCommand("SELECT COUNT(*) FROM dbo.Patients WHERE IdPatient = @IdPatient AND IsActive = 1;", connection);
        queryActivePatient.Parameters.Add("@IdPatient", SqlDbType.Int).Value = dto.PatientId;
        if ((int)await  queryActivePatient.ExecuteScalarAsync() == 0 )
        {
            return 404;
        }

        await using var queryActiveDoctor = new SqlCommand(
            "SELECT COUNT(*) FROM dbo.Doctors WHERE IdDoctor = @IdDoctor AND IsActive = 1;",
            connection
        );
        queryActiveDoctor.Parameters.Add("@IdDoctor", SqlDbType.Int).Value = dto.DoctorId;
        if ((int)await queryActiveDoctor.ExecuteScalarAsync() == 0)
        {
            return 404;
        }

        await using var queryConflict = new SqlCommand(
            "SELECT COUNT(*) FROM dbo.Appointments WHERE IdDoctor = @IdDoctor  AND Status != 'Cancelled' AND DATEADD(MINUTE, DATEDIFF(MINUTE, 0, AppointmentDate), 0)= DATEADD(MINUTE, DATEDIFF(MINUTE, 0, @date), 0)",
            connection
        );
        queryConflict.Parameters.Add("@IdDoctor", SqlDbType.Int).Value = dto.DoctorId;
        queryConflict.Parameters.Add("@date", SqlDbType.DateTime).Value = dto.AppointmentDate;
        if ((int) await queryConflict.ExecuteScalarAsync() > 0)
        {
            return 409;
        }

        await using var command = new SqlCommand("""
                                                 INSERT INTO dbo.Appointments (IdPatient, IdDoctor, AppointmentDate, Status, Reason, InternalNotes, CreatedAt) 
                                                 OUTPUT INSERTED.IdAppointment
                                                 VALUES (@PatientId, @DoctorId, @AppointmentDate, @Status, @Reason, @InternalNotes, @CreatedAt); 
                                                 """, connection
        );
        command.Parameters.Add("@PatientId", SqlDbType.Int).Value = dto.PatientId;
        command.Parameters.Add("@DoctorId", SqlDbType.Int).Value = dto.DoctorId;
        command.Parameters.Add("@AppointmentDate", SqlDbType.DateTime).Value = dto.AppointmentDate;
        command.Parameters.Add("@Status", SqlDbType.NVarChar).Value = "Scheduled";
        command.Parameters.Add("@Reason", SqlDbType.NVarChar).Value = dto.Reason;
        command.Parameters.Add("@InternalNotes", SqlDbType.NVarChar).Value = (object)dto.InternalNotes ?? DBNull.Value;
        command.Parameters.Add("@CreatedAt", SqlDbType.DateTime).Value = DateTime.Now;
        
        var result =  await command.ExecuteScalarAsync();

        if (result != null)
        {
            dto.IdAppointment = (int)(result);
        }
        
        return 201;
    }

    public async Task<int> UpdateAppointmentAsync(int idAppointment, UpdateAppointmentRequestDto dto)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        
        await using var queryCheckIfExist = new SqlCommand("""SELECT COUNT(*) FROM dbo.Appointments WHERE IdAppointment = @idAppointment""", connection);
        queryCheckIfExist.Parameters.Add("@idAppointment", SqlDbType.Int).Value = idAppointment;

        if ((int)await queryCheckIfExist.ExecuteScalarAsync() == 0)
        {
            return 404;
        }

        var statusAllowed = new[] { "Scheduled", "Cancelled", "Completed" };
        if (!statusAllowed.Contains(dto.Status))
        {
            return 400;
        }
        
        await using var queryActivePatient = new SqlCommand("SELECT COUNT(*) FROM dbo.Patients WHERE IdPatient = @IdPatient AND IsActive = 1;", connection);
        queryActivePatient.Parameters.Add("@IdPatient", SqlDbType.Int).Value = dto.PatientId;
        if ((int)await  queryActivePatient.ExecuteScalarAsync() == 0 )
        {
            return 404;
        }

        await using var queryActiveDoctor = new SqlCommand(
            "SELECT COUNT(*) FROM dbo.Doctors WHERE IdDoctor = @IdDoctor AND IsActive = 1;",
            connection
        );
        queryActiveDoctor.Parameters.Add("@IdDoctor", SqlDbType.Int).Value = dto.DoctorId;
        if ((int)await queryActiveDoctor.ExecuteScalarAsync() == 0)
        {
            return 404;
        }
        
        await using var queryStatusCheck = new SqlCommand(
            """SELECT STATUS, AppointmentDate FROM dbo.Appointments WHERE IdAppointment = @idAppointment """, connection);
        queryStatusCheck.Parameters.Add("@idAppointment", SqlDbType.Int).Value = idAppointment;

        
        await using var reader = await queryStatusCheck.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
        {
            return 404;
        }
        
        var status = reader.GetString(0);
        var date = reader.GetDateTime(1);
        await reader.CloseAsync();
        
        if (status == "Completed" && date != dto.AppointmentDate)
        {
            return 409;
        }

        if (date != dto.AppointmentDate)
        {
            await using var queryConflict = new SqlCommand(
                "SELECT COUNT(*) FROM dbo.Appointments WHERE IdDoctor = @IdDoctor AND AppointmentDate = @date AND Status != 'Cancelled' AND IdAppointment != @IdAppointment",
                connection
            );
            queryConflict.Parameters.Add("@IdDoctor", SqlDbType.Int).Value = dto.DoctorId;
            queryConflict.Parameters.Add("@date", SqlDbType.DateTime).Value = dto.AppointmentDate;
            queryConflict.Parameters.Add("@IdAppointment", SqlDbType.Int).Value = idAppointment;

            if ((int)await queryConflict.ExecuteScalarAsync() > 0)
            {
                return 409;
            }
        }
        
        await using var command = new SqlCommand("""
                                                 UPDATE dbo.Appointments 
                                                 SET 
                                                     IdPatient = @PatientId, 
                                                     IdDoctor = @DoctorId, 
                                                     AppointmentDate = @AppointmentDate, 
                                                     Status = @Status, 
                                                     Reason = @Reason, 
                                                     InternalNotes = @InternalNotes
                                                 WHERE IdAppointment = @IdAppointment;
                                                 """, connection
        );
        command.Parameters.Add("@PatientId", SqlDbType.Int).Value = dto.PatientId;
        command.Parameters.Add("@DoctorId", SqlDbType.Int).Value = dto.DoctorId;
        command.Parameters.Add("@AppointmentDate", SqlDbType.DateTime).Value = dto.AppointmentDate;
        command.Parameters.Add("@Status", SqlDbType.NVarChar).Value = dto.Status;
        command.Parameters.Add("@Reason", SqlDbType.NVarChar).Value = dto.Reason;
        command.Parameters.Add("@InternalNotes", SqlDbType.NVarChar).Value = (object)dto.InternalNotes ?? DBNull.Value;
        command.Parameters.Add("@IdAppointment", SqlDbType.Int).Value = idAppointment;
        
        await command.ExecuteNonQueryAsync();

        return 200;
    }

    public async Task<int> DeleteAppointmentAsync(int idAppointment)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();

        await using var command = new SqlCommand("""
                                                 SELECT Status FROM dbo.Appointments WHERE IdAppointment = @IdAppointment;
                                                 """, connection
        );

        command.Parameters.Add("@IdAppointment", SqlDbType.Int).Value = idAppointment;

        var resultStatus = await command.ExecuteScalarAsync();

        if (resultStatus == null)
        {
            return 404;
        }

        if (resultStatus.ToString() == "Completed")
        {
            return 409;
        }
        
        await using var deleteCommand = new SqlCommand("""
                                                 DELETE FROM  dbo.Appointments WHERE IdAppointment = @IdAppointment;
                                                 """, connection
        );
        deleteCommand.Parameters.Add("@IdAppointment", SqlDbType.Int).Value = idAppointment;

        await deleteCommand.ExecuteNonQueryAsync();
        return 204;
    }

}