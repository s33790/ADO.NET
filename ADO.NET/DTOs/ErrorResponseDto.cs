namespace RestApi.DTOs;

public class ErrorResponseDto
{
    public string Message { get; set; } = string.Empty;
    public int ErrorCode { get; set; }
}