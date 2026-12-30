# DJI Mic Button for Windows · experimental

A small Windows tray app: dictate, send and undo with the pairing button on a DJI Mic Mini transmitter, through its USB receiver. Its look follows the macOS app, but it shares no code with it.

**Tested so far:** an earlier version with one Mic Mini and its USB receiver (`2CA3:4011`) on one Windows PC. The current window and selector, and everything else, were tested with simulated button reports only.

| Presses | Result |
| --- | --- |
| 1 | Start or stop voice typing (Win + H) |
| 2 | Send (Enter) |
| 3 | Undo (Ctrl + Z) |
| 4 | Next box (Tab) |

**Leave a little over half a second between presses, and less than a second.** Two very quick presses can make the Mic Mini itself change mode, which no app can prevent. If the button stops working, reconnect the transmitter to the receiver.

A small selector near the bottom of the screen lights up the action you have reached and fills while another press still counts. Send, undo and next box wait at least 1.2 seconds after the last press, and until voice typing has finished with the text (5 seconds at most).

You can make the presses while dictating or after stopping. The first press stops or starts voice typing, and the later ones change what happens next.

After Enter, the app checks the text box if it can be read. If Enter only added a line, it removes that line and tries again, up to twice. Typing on the keyboard cancels this.

## Saying "press enter"

Windows sometimes types "Press enter" instead of doing it. When that happens in dictation started with the button, the app stops dictation, removes those words and presses Enter. It only does this when the phrase is the last thing you said and a sentence of its own. Some text boxes can't be read, and the activity list says so. Turn off **Say "press enter" to send** on the Shortcuts page if you don't want this.

## Set up

1. Run `build.cmd`. It uses the C# compiler included in Windows (.NET Framework 4.x), so there is nothing to install.
2. Pair the transmitter with its receiver, then plug the receiver into the PC by USB. Direct Bluetooth is not supported.
3. In Windows Settings > System > Sound > Input, choose the DJI receiver as the microphone.
4. Run `DjiMicButton.exe`. If another copy is running, it offers to close it.
5. Try the button on the **Practice** page first. It sends no keys while that page is in front.

The app stays in the system tray as a small mic icon (faint while paused or with no receiver). Click it for the shortcuts, pause, settings and power buttons. Closing the window leaves the app running so the button keeps working. To stop it, click **Quit app** on the Device page or the power button in the tray panel.

The window follows Windows' light or dark setting. The highlight colour is on the Shortcuts page.

## Good to know

- **Another dictation app:** on the Shortcuts page, click the **Win H** keys and press that app's start/stop shortcut.
- **Enter and Tab** do whatever the app in front does with them. Tab may land on a button instead of a text box.
- **Volume:** the button is really a volume key. The app blocks it for the DJI receiver only. Your normal volume keys gain a delay of about 0.06 seconds while the app is listening.
- **Apps running as administrator** may ignore the shortcuts unless this app also runs as administrator.
- **Privacy:** the app has no network code and saves only your settings. While dictating, and for a few seconds after, it reads up to 200 characters before the cursor, to find "press enter" and to check whether Enter worked; password boxes are skipped and the text is never saved or logged. It never opens the microphone.

## Remove

Turn off **Open at login**, quit, then delete the folder and `%APPDATA%\DjiMicButton`.

## Files

| File | Purpose |
| --- | --- |
| `Core.cs` | Press counting, volume-key pairing, settling and phrase matching. No Windows calls. |
| `Native.cs` | Raw input, keyboard hook and SendInput. |
| `App.cs` | Ties the button, dictation and window together. |
| `Window.cs`, `Ui.cs`, `Pill.cs` | Settings window, tray panel, controls, icons and selector. No Windows calls except to show the selector. |
| `MicWatch.cs` | Notices when dictation stops recording. |
| `TextWatch.cs` | Reads the text before the cursor through UI Automation. |
| `Tests.cs` | Tests for `Core.cs`. Run `build.cmd test`. |

The 0.5 to 1 second spacing between presses follows [mickey](https://github.com/shaanguan/mickey).
