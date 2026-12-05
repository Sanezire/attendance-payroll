namespace Attendance_System.Models;

public sealed class AttendanceEmployeeItem
{
    public string EmployeeId { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Position { get; set; } = "";
    public bool HasTemplate { get; set; }

    public string DisplayLabel => $"{EmployeeId} - {FullName}";
    public string FingerprintBadge => HasTemplate ? "Enrolled" : "Not enrolled";

    public override string ToString() => DisplayLabel;
}
