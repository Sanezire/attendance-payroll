namespace Attendance_System.Models;

public sealed class BiometricTemplate
{
    public string EmployeeId { get; set; } = "";
    public byte[] Template { get; set; } = [];
}
