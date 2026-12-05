namespace Attendance_Payroll
{
    public sealed class BiometricLoginResult
    {
        public bool Success { get; private set; }
        public bool WasCancelled { get; private set; }
        public string Role { get; private set; }
        public string Message { get; private set; }
        public string EmployeeId { get; private set; }
        public decimal MatchConfidence { get; private set; }

        public static BiometricLoginResult Succeeded(string role, string employeeId, decimal confidence)
        {
            return new BiometricLoginResult
            {
                Success = true,
                Role = role,
                EmployeeId = employeeId,
                MatchConfidence = confidence,
                Message = "Fingerprint verified."
            };
        }

        public static BiometricLoginResult Failed(string message)
        {
            return new BiometricLoginResult
            {
                Success = false,
                Message = message ?? "Fingerprint authentication failed."
            };
        }

        public static BiometricLoginResult Cancelled()
        {
            return new BiometricLoginResult
            {
                WasCancelled = true,
                Message = "Scan cancelled."
            };
        }
    }
}
