# Mic Mini Practice for Windows · experimental

One window that shows one pulse for each complete press of the pairing button on a first-generation DJI Mic Mini, through its USB receiver (`2CA3:4011`). It is the first step of [#6](https://github.com/Misakago/dji-vibe-mic/issues/6).

It sends no keys, installs nothing, saves nothing, opens no microphone and has no network code. **The button is also a volume key, and this version does not block it, so the playback volume may change.**

## Run

```bat
Windows\build.cmd
Windows\MicMiniPractice.exe
```

`build.cmd` uses the C# compiler included in Windows (.NET Framework 4.x), so there is nothing to install. `build.cmd test` replays the shared [receiver](../Tests/ReceiverPractice/cases.json) and [selector](../Tests/Interaction/selector.json) cases.

## Check on real hardware

1. Pair the transmitter with its receiver and plug the receiver into the PC.
2. Wait for **Ready**, then press once. Expect one pulse and a count of 1.
3. Unplug the receiver, plug it back in, wait for **Ready** and press once. Expect a count of 1 again.
4. Note whether the playback volume changed.

## Files

| File | Purpose |
| --- | --- |
| `Gesture.cs` | Port of the timing rules in `Sources/RemoteCore/Gestures.swift` and the USB path of `Sources/MenuApp/Interaction.swift`. No Windows calls. It includes the selector, which the tests replay but this window does not show yet. |
| `Receiver.cs` | Reads the receiver through raw input. |
| `Practice.cs` | The window. |
| `Tests.cs` | Replays the shared cases, plus cancellation checks. |
