# BalkenBlick.CameraDiagnostics

This standalone Windows console project checks DirectShow-advertised camera modes and measures actual OpenCV `Read()` throughput with DSHOW and MSMF. It does not modify or run the BalkenBlick application.

## Run

Close BalkenBlick and all other camera applications first. From the repository directory:

```powershell
dotnet run --project .\BalkenBlick.CameraDiagnostics\BalkenBlick.CameraDiagnostics.csproj -- 1 5
```

Arguments are the camera index and test duration in seconds; defaults are `1` and `5`. The tool prints the DirectShow device list and the selected device's advertised modes, then attempts both OpenCV backends. Camera indices can differ between backends, so verify that both tests open the same physical camera before comparing results.

To add it in Visual Studio, right-click the solution, choose **Add > Existing Project...**, and select `BalkenBlick.CameraDiagnostics.csproj`. Set it as the startup project only for the diagnostic run; restore BalkenBlick afterward.
