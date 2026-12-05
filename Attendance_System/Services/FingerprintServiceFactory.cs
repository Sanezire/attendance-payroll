namespace Attendance_System.Services;

public static class FingerprintServiceFactory
{
    public static IFingerprintService Create()
    {
        try
        {
            var readers = DPUruNet.ReaderCollection.GetReaders();
            return readers == null || readers.Count == 0
                ? new SimulatedFingerprintService()
                : new DigitalPersonaFingerprintService();
        }
        catch
        {
            return new SimulatedFingerprintService();
        }
    }
}
