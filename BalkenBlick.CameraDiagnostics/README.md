# BalkenBlick.CameraDiagnostics

This standalone Windows console project measures OpenCV `Read()` throughput and consecutive pixel changes for the camera's 640x480 MJPG mode. It does not modify or run the BalkenBlick application.

## Interpretation

- The diagnostic tests `640x480 MJPG` with 120 FPS explicitly requested and with the FPS property left unset.
- `Set(...)=true` only means that OpenCV accepted the property request. Always compare it with the value reported afterward and with the measured FPS.
- The matrix tries DSHOW, WINRT, and OpenCV's automatic backend selection (`ANY`). MSMF is disabled by default; set `IncludeMsMf` to `true` in `Program.cs` to include it. WINRT availability depends on the native OpenCV runtime; failed opens are reported and skipped.
- Each configuration is tested with automatic exposure and with auto exposure disabled and exposure requested as `-7` (OpenCV's commonly used log2-seconds value, approximately 1/128 s). The actual AutoExposure and Exposure values are read back; backend support varies, and a successful `Set` does not prove that the camera applied it.
- Every configuration has two separate phases: a throughput-only phase that does not inspect or compare image pixels, and a pixel-analysis phase that compares consecutive frames. Both report `Read()` average, minimum, maximum, and p95 duration. The analysis phase separately reports `Mat.Clone()` average duration and pixel-comparison average duration.
- `Read()` time includes time spent in the OpenCV capture/backend/decode call. The throughput-only phase excludes clone and pixel analysis, helping distinguish capture-path cost from analysis overhead. The pixel-analysis phase still has a separate read timing so its capture latency can be compared.
- Successful property requests and backend-reported FPS do not prove that the camera delivered that mode. DirectShow's advertised mode list and measured successful Reads are useful cross-checks, but unique pixel changes still cannot prove the sensor's physical exposure cadence.

## Run

Close BalkenBlick and all other camera applications first. From the repository directory:

```powershell
dotnet run --project .\BalkenBlick.CameraDiagnostics\BalkenBlick.CameraDiagnostics.csproj -- 0 10
```

The default test duration is ten seconds per phase. The tool tests two FPS configurations, three backends by default, and two exposure settings (up to 12 configurations); each configuration runs both phases. Enable MSMF by setting `IncludeMsMf` to `true` in `Program.cs` if needed. A full default run takes several minutes plus camera reinitialization time. The second argument changes seconds per phase, for example `-- 0 2` for a quick scan. Close BalkenBlick and all other camera applications before testing.

To add it in Visual Studio, right-click the solution, choose **Add > Existing Project...**, and select `BalkenBlick.CameraDiagnostics.csproj`. Set it as the startup project only for the diagnostic run; restore BalkenBlick afterward.
