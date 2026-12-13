// ─────────────────────────────────────────────────────────────────────────────
//  FingerprintService.cs
//
//  Public surface (IFingerprintService, FingerprintCapturedEventArgs,
//  FingerprintServiceFactory, SimulatedFingerprintService) is 100% unchanged
//  so no callers in MainWindow.xaml.cs or elsewhere need modification.
//
//  Refactoring summary (DigitalPersonaFingerprintService only)
//  ────────────────────────────────────────────────────────────
//  • `private Reader _reader` replaced by `private fingerprint_functions _fp`.
//    All direct DPUruNet Reader interactions are now delegated to _fp,
//    reusing the verified logic from fingerprint_functions.cs.
//
//  • InitializeAsync()
//      Before : called ReaderCollection.GetReaders() + reader.Open() inline.
//      After  : instantiates fingerprint_functions (auto-selects reader in ctor),
//               then calls _fp.OpenReader(Exclusive) — same net behaviour,
//               hardware logic now lives in one place.
//
//  • CaptureTemplateAsync()
//      Before : called reader.Capture() directly.
//      After  : calls _fp.CaptureSyncPoll(-1).
//               timeout=-1 → blocks until finger is detected (identical to original).
//
//  • StartIdentificationAsync()  (poll loop)
//      Before : called reader.Capture(…, CapturePollTimeoutMs, …) directly.
//      After  : calls _fp.CaptureSyncPoll(CapturePollTimeoutMs).
//               _fp.GetStatus() is called inside CaptureSyncPoll before each
//               hardware Capture(), reusing the status/calibration logic.
//
//  • Dispose()
//      Before : called reader.CancelCapture() + reader.Dispose() inline.
//      After  : calls _fp.CloseReader() — same operations, same safety catch blocks.
//
//  • Feature extraction (FeatureExtraction.CreateFmd), template comparison
//    (Comparison.Compare), and enrollment (Enrollment.CreateEnrollmentFmd) remain
//    in the service — they are SDK business-logic calls, not hardware operations.
//
//  • SimulatedFingerprintService and FingerprintServiceFactory are untouched.
// ─────────────────────────────────────────────────────────────────────────────

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using DPUruNet;

namespace Attendance.Shared
{
    // ─────────────────────────────────────────────────────────────────────────
    //  Event data for a fingerprint capture / identification event
    // ─────────────────────────────────────────────────────────────────────────
    public class FingerprintCapturedEventArgs : EventArgs
    {
        public byte[] TemplateData { get; set; }
        public int QualityScore { get; set; }
        public string MatchedEmployeeId { get; set; }
        public string MatchedEmployeeName { get; set; }
        public decimal MatchConfidence { get; set; }

        // ── Live-scan image for UI display ───────────────────────────────────
        // Raw 8-bit grayscale pixel data captured by the reader at scan time.
        // Null when hardware image extraction is unavailable.
        public byte[] RawImageBytes { get; set; }
        public int ImageWidth { get; set; }
        public int ImageHeight { get; set; }
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  IFingerprintService  — UNCHANGED
    // ─────────────────────────────────────────────────────────────────────────
    public interface IFingerprintService : IDisposable
    {
        bool IsDeviceConnected { get; }

        event EventHandler<FingerprintCapturedEventArgs> FingerprintCaptured;
        event EventHandler<string> StatusChanged;
        event EventHandler<string> ErrorOccurred;

        Task<bool> InitializeAsync();
        Task<byte[]> CaptureTemplateAsync(CancellationToken ct);
        Task StartIdentificationAsync(
                         List<(string EmployeeId, byte[] Template)> enrolledTemplates,
                         CancellationToken ct);
        void StopCapturing();
    }

    // ═════════════════════════════════════════════════════════════════════════
    //  DigitalPersonaFingerprintService
    //
    //  Implements IFingerprintService against real DigitalPersona hardware
    //  using DPUruNet.  All low-level Reader interactions are delegated to the
    //  fingerprint_functions helper (see fingerprint_functions.cs).
    //
    //  DPUruNet API notes (preserved for future maintainers)
    //  ──────────────────────────────────────────────────────
    //  reader.Open(Constants.CapturePriority)      — enum arg is mandatory
    //  reader.Capture(Formats.Fid, CaptureProcessing, int timeoutMs, int dpi)
    //  Fid.Views                                   — IList<Fid.Fiv>  (.Count)
    //  FeatureExtraction.CreateFmd(Fid, Fid.Fiv, string versionString)
    //  Importer.ImportFmd(byte[], srcFmt, dstFmt)  — correct way to reconstruct FMDs from bytes
    //  Enrollment                                  — STATIC class (never new)
    //  Enrollment.CreateEnrollmentFmd(Formats.Fmd, IList<Fmd>) → DataResult<Fmd>
    //  CompareResult.Score < VerifyThreshold       → successful match
    //  reader.Dispose()                            — no Close() method
    //  FAR 1/100,000 threshold hardcoded as 21474 (Constants.Thresholds absent)
    // ═════════════════════════════════════════════════════════════════════════
    public sealed class DigitalPersonaFingerprintService : IFingerprintService
    {
        // ── Low-level reader helper (replaces the raw `Reader _reader` field) ──
        // All DPUruNet hardware calls go through _fp; this class owns FMD logic.
        private fingerprint_functions _fp;

        private CancellationTokenSource _cts;
        private int _loopRunning = 0;

        // Short poll timeout so CancellationToken checks happen frequently.
        private const int CapturePollTimeoutMs = 1_500;

        // FAR 1/100,000 — match when CompareResult.Score < VerifyThreshold.
        private const int VerifyThreshold = 21_474;

        public bool IsDeviceConnected { get; private set; }

        public event EventHandler<FingerprintCapturedEventArgs> FingerprintCaptured;
        public event EventHandler<string> StatusChanged;
        public event EventHandler<string> ErrorOccurred;

        private void RaiseStatus(string msg) => StatusChanged?.Invoke(this, msg);
        private void RaiseError(string msg) => ErrorOccurred?.Invoke(this, msg);
        private void RaiseCapture(FingerprintCapturedEventArgs a)
            => FingerprintCaptured?.Invoke(this, a);

        // ── Device initialization ─────────────────────────────────────────────
        public async Task<bool> InitializeAsync()
        {
            try
            {
                RaiseStatus("Searching for DigitalPersona reader…");

                // ── Step 1: enumerate readers on the CALLING (STA/UI) thread ──
                // ReaderCollection.GetReaders() is COM-based. It only enumerates
                // connected devices correctly when called from an STA thread.
                // Task.Run() uses MTA thread-pool threads — calling GetReaders()
                // there always returns zero readers even when a device is attached.
                _fp = new fingerprint_functions();
                _fp.AutoSelectReader();   // STA thread — COM enumeration works here

                // ── Step 2: open (blocking I/O) on a background thread ──
                // reader.Open() does USB I/O and may block briefly; keep the UI
                // responsive by running it off the UI thread.
                string readerName = await Task.Run(() =>
                {
                    _fp.OpenReader(Constants.CapturePriority.DP_PRIORITY_COOPERATIVE);
                    return _fp.CurrentReader.Description.Name;
                });

                IsDeviceConnected = true;
                RaiseStatus($"✅  DigitalPersona reader ready: {readerName}");
                return true;
            }
            catch (Exception ex)
            {
                RaiseError($"Reader initialization failed: {ex.Message}");
                _fp = null;
                return false;
            }
        }

        public byte[] LastRawImage { get; private set; }
        public int LastImageWidth { get; private set; }
        public int LastImageHeight { get; private set; }

        // ── Single capture for enrolment ──────────────────────────────────────
        public async Task<byte[]> CaptureTemplateAsync(CancellationToken ct)
        {
            if (!IsDeviceConnected || _fp?.CurrentReader == null)
                throw new InvalidOperationException("Reader is not initialized.");

            RaiseStatus("Place finger on scanner…");

            return await Task.Run(() =>
            {
                ct.ThrowIfCancellationRequested();

                CaptureResult capture = null;
                while (true)
                {
                    ct.ThrowIfCancellationRequested();
                    capture = _fp.CaptureSyncPoll(CapturePollTimeoutMs);
                    ct.ThrowIfCancellationRequested();
                    if (capture != null && capture.Data != null && capture.Data.Views.Count > 0)
                        break;
                }

                if (capture.ResultCode != Constants.ResultCode.DP_SUCCESS)
                    throw new Exception(
                        $"Capture failed ({capture.ResultCode}). " +
                        "Ensure the finger is placed firmly on the sensor.");

                // Views is IList<Fid.Fiv>; use .Count (not .Length).
                if (capture.Data == null || capture.Data.Views.Count == 0)
                    throw new Exception("Capture produced no image data. Please try again.");

                // The DPUruNet SDK exposes no reliable public quality integer on
                // CaptureResult or Fid.Fiv. Quality gating is handled internally by
                // CreateFmdFromFid — if the image is unusable it returns a non-success
                // ResultCode. Attempting to read a quality score here always produces
                // wrong values and causes false rejections.
                RaiseStatus("Processing fingerprint…");

                // Correct DPUruNet API: FeatureExtraction.CreateFmdFromFid(Fid, Constants.Formats.Fmd)
                DataResult<Fmd> fmdResult = FeatureExtraction.CreateFmdFromFid(
                    capture.Data,
                    Constants.Formats.Fmd.ANSI);

                if (fmdResult.ResultCode != Constants.ResultCode.DP_SUCCESS)
                    throw new Exception(
                        $"Feature extraction failed ({fmdResult.ResultCode}).");

                try
                {
                    var fiv = capture.Data.Views[0];
                    LastRawImage = fiv.RawImage;
                    LastImageWidth = fiv.Width;
                    LastImageHeight = fiv.Height;
                }
                catch
                {
                    LastRawImage = null;
                    LastImageWidth = 0;
                    LastImageHeight = 0;
                }

                RaiseStatus("Scan captured.");
                return fmdResult.Data.Bytes;

            }, ct);
        }

        // ── Continuous identification loop ────────────────────────────────────
        public async Task StartIdentificationAsync(
            List<(string EmployeeId, byte[] Template)> enrolledTemplates,
            CancellationToken ct)
        {
            if (Interlocked.CompareExchange(ref _loopRunning, 1, 0) != 0)
            {
                RaiseError("Identification loop is already running.");
                return;
            }

            if (!IsDeviceConnected || _fp?.CurrentReader == null)
            {
                RaiseError("Reader not initialized. Call InitializeAsync() first.");
                Interlocked.Exchange(ref _loopRunning, 0);
                return;
            }

            _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

            int count = enrolledTemplates?.Count ?? 0;
            RaiseStatus(count == 0
                ? "⚠  No fingerprint templates registered. Enrol employees first."
                : $"✅  Scanning active — {count} template(s) loaded. Place finger on scanner…");

            try
            {
                while (!_cts.Token.IsCancellationRequested)
                {
                    try
                    {
                        // Short-timeout synchronous poll delegated to fingerprint_functions.
                        // GetStatus() is called inside CaptureSyncPoll before each Capture(),
                        // reusing the calibration / busy-wait logic from the helper.
                        // Null or empty Data → poll window expired with no finger; loop again.
                        CaptureResult capture =
                            _fp.CaptureSyncPoll(CapturePollTimeoutMs);

                        if (_cts.Token.IsCancellationRequested) break;

                        if (capture == null
                            || capture.Data == null
                            || capture.Data.Views.Count == 0)
                            continue;

                        if (capture.ResultCode != Constants.ResultCode.DP_SUCCESS)
                        {
                            RaiseStatus($"⚠  Capture issue ({capture.ResultCode}) — try again…");
                            continue;
                        }

                        if (enrolledTemplates == null || enrolledTemplates.Count == 0)
                        {
                            RaiseStatus("⚠  No templates loaded — scan ignored.");
                            continue;
                        }

                        RaiseStatus("🖐  Fingerprint detected — matching…");

                        // Quality gating removed — the SDK has no reliable public
                        // quality integer. CreateFmdFromFid returns non-success if the
                        // capture is unusable; that is handled below.

                        // ── Feature extraction for the live scan ──────────────
                        // Correct DPUruNet API: FeatureExtraction.CreateFmdFromFid(Fid, Constants.Formats.Fmd)
                        DataResult<Fmd> liveFmdResult = FeatureExtraction.CreateFmdFromFid(
                            capture.Data,
                            Constants.Formats.Fmd.ANSI);

                        if (liveFmdResult.ResultCode != Constants.ResultCode.DP_SUCCESS)
                        {
                            RaiseStatus("⚠  Could not process fingerprint — try again.");
                            continue;
                        }

                        Fmd liveFmd = liveFmdResult.Data;

                        // ── Match against all stored templates ────────────────
                        string matchedId = null;
                        decimal matchConfidence = 0m;

                        foreach (var (empId, templateBytes) in enrolledTemplates)
                        {
                            if (_cts.Token.IsCancellationRequested) break;
                            try
                            {
                                // Use Importer.ImportFmd — the SDK's own API for reconstructing
                                // an Fmd from stored bytes. Avoids the Fmd(byte[], int, string)
                                // constructor entirely, where the int is byte COUNT (not an offset)
                                // and the string is the SDK wrapper version (not the format name).
                                DataResult<Fmd> importResult = Importer.ImportFmd(
                                    templateBytes,
                                    Constants.Formats.Fmd.ANSI,
                                    Constants.Formats.Fmd.ANSI);

                                if (importResult.ResultCode != Constants.ResultCode.DP_SUCCESS)
                                    continue; // skip corrupted stored template

                                Fmd storedFmd = importResult.Data;

                                // Comparison.Compare returns CompareResult.
                                // Score < VerifyThreshold → successful match.
                                CompareResult cmp =
                                    Comparison.Compare(storedFmd, 0, liveFmd, 0);

                                if (cmp.ResultCode == Constants.ResultCode.DP_SUCCESS
                                    && cmp.Score < VerifyThreshold)
                                {
                                    matchedId = empId;
                                    double rawConf = 1.0 - ((double)cmp.Score / VerifyThreshold);
                                    matchConfidence = (decimal)Math.Round(rawConf * 100.0, 1);
                                    break;
                                }
                            }
                            catch (Exception ex)
                            {
                                // Skip any corrupted stored template and continue.
                                SharedLog.Warn("Skipping unreadable stored fingerprint template for employee " + empId, ex);
                            }
                        }

                        if (_cts.Token.IsCancellationRequested) break;

                        if (matchedId != null)
                        {
                            // ── Extract raw grayscale image for UI display ────────
                            // capture.Data.Views[0] (Fid.Fiv) carries the raw pixel
                            // buffer (.RawImage), width, and height from the sensor.
                            // Extraction is best-effort and never blocks a successful match.
                            byte[] rawImg = null;
                            int imgW = 0, imgH = 0;
                            try
                            {
                                var fiv = capture.Data.Views[0];
                                rawImg = fiv.RawImage;
                                imgW = fiv.Width;
                                imgH = fiv.Height;
                            }
                            catch { /* non-fatal — image display degrades gracefully */ }

                            RaiseCapture(new FingerprintCapturedEventArgs
                            {
                                TemplateData = liveFmd.Bytes,
                                QualityScore = 0,          // SDK has no reliable public quality int
                                MatchedEmployeeId = matchedId,
                                MatchConfidence = matchConfidence,
                                RawImageBytes = rawImg,
                                ImageWidth = imgW,
                                ImageHeight = imgH
                            });
                            RaiseStatus("✅  Match confirmed — ready for next scan…");
                        }
                        else
                        {
                            RaiseStatus("⚠  Fingerprint not recognized. " +
                                        "Try again or use Manual Attendance.");
                        }
                    }
                    catch (OperationCanceledException) { break; }
                    catch (Exception ex)
                    {
                        if (!_cts.Token.IsCancellationRequested)
                        {
                            RaiseError($"Scan error: {ex.Message}");
                            await Task.Delay(1_000, _cts.Token).ConfigureAwait(false);
                        }
                    }
                }
            }
            catch (OperationCanceledException) { /* expected: the scan was stopped or cancelled by the user */ }
            finally
            {
                Interlocked.Exchange(ref _loopRunning, 0);
                RaiseStatus("⏹  Attendance scanning stopped.");
            }
        }

        public void StopCapturing() => _cts?.Cancel();

        public void Dispose()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;

            // Delegates hardware teardown to fingerprint_functions.CloseReader(),
            // which calls CancelCapture() then Dispose() with the same best-effort
            // catch blocks as the original inline teardown code.
            _fp?.CloseReader();
            _fp = null;

            IsDeviceConnected = false;
            Interlocked.Exchange(ref _loopRunning, 0);
        }

        // ── Static enrollment helper ──────────────────────────────────────────
        /// <summary>
        /// Fuses up to 5 FMD samples into one high-accuracy enrollment template
        /// using DPUruNet's static <see cref="Enrollment"/> class.
        /// </summary>
        /// <remarks>
        /// Enrollment is a STATIC class — never instantiate it.
        /// Confirmed method: Enrollment.CreateEnrollmentFmd(Formats.Fmd, IList&lt;Fmd&gt;)
        ///   → DataResult&lt;Fmd&gt;
        /// Fmd ctor confirmed: Fmd(byte[] data, int offset, string versionString)
        /// </remarks>
        public static string FindMatchingEmployee(
            byte[] fmdBytes, IEnumerable<(string EmployeeId, byte[] Template)> enrolled, string excludeEmployeeId)
        {
            if (fmdBytes == null || fmdBytes.Length == 0 || enrolled == null) return null;

            DataResult<Fmd> probe = Importer.ImportFmd(fmdBytes, Constants.Formats.Fmd.ANSI, Constants.Formats.Fmd.ANSI);
            if (probe.ResultCode != Constants.ResultCode.DP_SUCCESS) return null;

            foreach (var (empId, templateBytes) in enrolled)
            {
                if (templateBytes == null || templateBytes.Length == 0) continue;
                if (string.Equals(empId, excludeEmployeeId, StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    DataResult<Fmd> stored = Importer.ImportFmd(templateBytes, Constants.Formats.Fmd.ANSI, Constants.Formats.Fmd.ANSI);
                    if (stored.ResultCode != Constants.ResultCode.DP_SUCCESS) continue;
                    CompareResult cmp = Comparison.Compare(stored.Data, 0, probe.Data, 0);
                    if (cmp.ResultCode == Constants.ResultCode.DP_SUCCESS && cmp.Score < VerifyThreshold)
                        return empId;
                }
                catch (Exception ex)
                {
                    SharedLog.Warn("Skipping unreadable stored fingerprint template for employee " + empId, ex);
                }
            }
            return null;
        }

        public static byte[] CreateEnrollmentTemplate(List<byte[]> fmdSamples)
        {
            if (fmdSamples == null || fmdSamples.Count == 0)
                throw new ArgumentException("No FMD samples provided.", nameof(fmdSamples));

            var fmdList = new List<Fmd>();
            foreach (byte[] sampleBytes in fmdSamples)
            {
                if (sampleBytes == null || sampleBytes.Length == 0) continue;

                // Use Importer.ImportFmd to reconstruct each captured FMD from its
                // stored bytes. The Fmd(byte[], int, string) constructor's int parameter
                // is the byte COUNT (not offset) — passing 0 creates an empty/invalid
                // FMD silently. Importer.ImportFmd is the SDK's intended API for this.
                DataResult<Fmd> importResult = Importer.ImportFmd(
                    sampleBytes,
                    Constants.Formats.Fmd.ANSI,
                    Constants.Formats.Fmd.ANSI);

                if (importResult.ResultCode == Constants.ResultCode.DP_SUCCESS)
                    fmdList.Add(importResult.Data);
            }

            if (fmdList.Count == 0)
                throw new InvalidOperationException("All FMD samples were empty.");

            // Enrollment is STATIC.
            DataResult<Fmd> enrolledResult =
                Enrollment.CreateEnrollmentFmd(Constants.Formats.Fmd.ANSI, fmdList);

            if (enrolledResult.ResultCode != Constants.ResultCode.DP_SUCCESS)
                throw new Exception(
                    $"Enrollment template creation failed ({enrolledResult.ResultCode}). " +
                    "Try re-registering with all 5 scans.");

            return enrolledResult.Data.Bytes;
        }
    }

    // ═════════════════════════════════════════════════════════════════════════
    //  FingerprintServiceFactory  — UNCHANGED
    // ═════════════════════════════════════════════════════════════════════════
    public static class FingerprintServiceFactory
    {
        public const string FingerprintReaderRequiredMessage = "Connect the fingerprint reader to register.";

        /// <summary>
        /// Returns a <see cref="DigitalPersonaFingerprintService"/> when the
        /// DPUruNet SDK is installed and a reader can be enumerated, otherwise
        /// falls back to <see cref="SimulatedFingerprintService"/>.
        /// </summary>
        public static IFingerprintService Create()
        {
            try
            {
                // Check the SDK is installed by calling GetReaders().
                // DO NOT wrap in a `using` block — disposing ReaderCollection
                // tears down the internal COM/USB enumeration state, causing the
                // subsequent GetReaders() call inside InitializeAsync to return
                // zero readers even when the device is physically attached.
                ReaderCollection check = ReaderCollection.GetReaders();
                if (check == null) return new SimulatedFingerprintService();
                return new DigitalPersonaFingerprintService();
            }
            catch
            {
                return new SimulatedFingerprintService();
            }
        }

        /// <summary>
        /// Routes enrollment template creation to the correct implementation
        /// depending on which service is active.
        /// </summary>
        public static string FindMatchingEmployee(
            IFingerprintService service, byte[] fmdBytes,
            IEnumerable<(string EmployeeId, byte[] Template)> enrolled, string excludeEmployeeId)
        {
            if (service is DigitalPersonaFingerprintService)
                return DigitalPersonaFingerprintService.FindMatchingEmployee(fmdBytes, enrolled, excludeEmployeeId);
            return null;
        }

        public static byte[] CreateEnrollmentTemplate(
            IFingerprintService service, List<byte[]> fmdSamples)
        {
            if (service is DigitalPersonaFingerprintService)
                return DigitalPersonaFingerprintService.CreateEnrollmentTemplate(fmdSamples);

            throw new InvalidOperationException(FingerprintReaderRequiredMessage);
        }
    }

    // ═════════════════════════════════════════════════════════════════════════
    //  SimulatedFingerprintService — no hardware required  — UNCHANGED
    // ═════════════════════════════════════════════════════════════════════════
    public sealed class SimulatedFingerprintService : IFingerprintService
    {
        private CancellationTokenSource _cts;
        private bool _initialized;
        private int _loopRunning = 0;
        private readonly Random _rng = new Random();

        public bool IsDeviceConnected => _initialized;

        public event EventHandler<FingerprintCapturedEventArgs> FingerprintCaptured;
        public event EventHandler<string> StatusChanged;
        public event EventHandler<string> ErrorOccurred;

        private void RaiseStatus(string msg) => StatusChanged?.Invoke(this, msg);
        private void RaiseError(string msg) => ErrorOccurred?.Invoke(this, msg);
        private void RaiseCapture(FingerprintCapturedEventArgs a)
            => FingerprintCaptured?.Invoke(this, a);

        public async Task<bool> InitializeAsync()
        {
            RaiseStatus("Initializing fingerprint device…  (Simulation Mode)");
            await Task.Delay(600);
            _initialized = true;
            RaiseStatus("✅  Device ready  (Simulation Mode — no hardware required)");
            return true;
        }

        public async Task<byte[]> CaptureTemplateAsync(CancellationToken ct)
        {
            RaiseStatus("Place finger on scanner…  (simulated)");
            await Task.Delay(1_800, ct);
            ct.ThrowIfCancellationRequested();

            RaiseStatus("Capturing…");
            await Task.Delay(600, ct);
            ct.ThrowIfCancellationRequested();

            var template = new byte[512];
            _rng.NextBytes(template);
            template[0] = 0x46; // 'F'
            template[1] = 0x50; // 'P'
            template[2] = 0x53; // 'S'

            RaiseStatus("✅  Scan captured  (simulated, quality: high)");
            return template;
        }

        public async Task StartIdentificationAsync(
            List<(string EmployeeId, byte[] Template)> enrolledTemplates,
            CancellationToken ct)
        {
            if (Interlocked.CompareExchange(ref _loopRunning, 1, 0) != 0)
            {
                RaiseError("Identification loop already running.");
                return;
            }

            _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

            RaiseStatus("Simulation preview only. Connect the fingerprint reader for matching.");

            try
            {
                while (!_cts.Token.IsCancellationRequested)
                {
                    try
                    {
                        await Task.Delay(_rng.Next(2_000, 4_500), _cts.Token);
                        if (_cts.Token.IsCancellationRequested) break;

                        const int simW = 300, simH = 360;
                        var imgBytes = new byte[simW * simH];
                        double cx = simW / 2.0, cy = simH * 0.55;
                        for (int py = 0; py < simH; py++)
                        {
                            for (int px = 0; px < simW; px++)
                            {
                                double r = Math.Sqrt((px - cx) * (px - cx)
                                                   + (py - cy) * (py - cy));
                                double ridge = Math.Sin(r * 0.78) * 0.5 + 0.5;
                                double dx = (px - cx) / (simW * 0.5);
                                double dy = (py - cy) / (simH * 0.5);
                                double fade = Math.Max(0, 1.0 - (dx * dx + dy * dy));
                                imgBytes[py * simW + px] =
                                    (byte)(ridge * fade * 185 + _rng.Next(0, 40) + 20);
                            }
                        }

                        RaiseCapture(new FingerprintCapturedEventArgs
                        {
                            TemplateData = new byte[0],
                            QualityScore = 0,
                            MatchedEmployeeId = string.Empty,
                            MatchConfidence = 0m,
                            RawImageBytes = imgBytes,
                            ImageWidth = simW,
                            ImageHeight = simH
                        });

                        RaiseStatus("Simulation preview only. Connect the fingerprint reader for matching.");
                    }
                    catch (OperationCanceledException) { break; }
                    catch (Exception ex)
                    {
                        RaiseError("Scan error: " + ex.Message);
                        await Task.Delay(1_000).ConfigureAwait(false);
                    }
                }
            }
            finally
            {
                Interlocked.Exchange(ref _loopRunning, 0);
                RaiseStatus("Attendance scanning stopped.");
            }
        }

        public void StopCapturing() => _cts?.Cancel();

        public void Dispose()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;
            _initialized = false;
            Interlocked.Exchange(ref _loopRunning, 0);
        }
    }
}