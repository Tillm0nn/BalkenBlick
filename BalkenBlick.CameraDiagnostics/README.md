# BalkenBlick.CameraDiagnostics

This standalone Windows console project checks DirectShow-advertised camera modes and measures actual OpenCV `Read()` throughput with DSHOW and MSMF. It does not modify or run the BalkenBlick application.

## Interpretation

- **Subtype** is the media-format identifier advertised by DirectShow. `MJPEG` means that the camera delivers JPEG-compressed frames; `YUY2` means uncompressed YUV 4:2:2. The subtype is useful for explaining the available modes and their bandwidth/FPS limits.
- The DirectShow list is the reliable source for the formats that the camera advertises. For this camera, `640x480 MJPEG` is the mode advertised at about `120 FPS`, while `640x480 YUY2` is advertised at `30 FPS`.
- `Set(...)=true` only means that OpenCV accepted the property request. Always compare it with the value reported afterward and with the measured FPS.
- MSMF often does not expose the negotiated Media Foundation subtype through OpenCV's `CAP_PROP_FOURCC`. A value such as `0x00000016` must therefore not be interpreted as a camera FourCC. The measured `Read()` FPS is the relevant result for the MSMF test.
- If DSHOW reports `YUY2` and measures about `30 FPS`, while MSMF measures about `120 FPS`, the camera supports the high-rate mode but the DSHOW/OpenCV negotiation selected the slower uncompressed mode.

## Run

Close BalkenBlick and all other camera applications first. From the repository directory:

```powershell
dotnet run --project .\BalkenBlick.CameraDiagnostics\BalkenBlick.CameraDiagnostics.csproj -- 1 5
```

Arguments are the camera index and test duration in seconds; defaults are `1` and `5`. The tool prints the DirectShow device list and the selected device's advertised modes, then attempts both OpenCV backends. It saves one snapshot per backend to the system temp directory (`BalkenBlick-DSHOW-camera-<index>.jpg` and `BalkenBlick-MSMF-camera-<index>.jpg`) before measuring. Compare these pictures to verify that both backend indices opened the same physical camera; indices can differ between backends.

To add it in Visual Studio, right-click the solution, choose **Add > Existing Project...**, and select `BalkenBlick.CameraDiagnostics.csproj`. Set it as the startup project only for the diagnostic run; restore BalkenBlick afterward.
