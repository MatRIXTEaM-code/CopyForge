# CopyForge 3.25.0 test list

Tick each as you go. "Expect" says what a pass looks like. Tests marked (new) are new since 3.22.

## A. Install and uninstall (new in 3.23-3.24)
1. Run `CopyForgeSetup.exe` (accept SmartScreen: More info > Run anyway). Expect: wizard, default folder `%LOCALAPPDATA%\Programs\CopyForge`, no admin prompt.
2. Install with all boxes ticked. Expect: app starts; icon is the blue tile with orange arrow in window, taskbar, tray; Start Menu and Desktop shortcuts exist.
3. Settings > Apps > Installed apps. Expect: CopyForge 3.25.0 listed.
4. New terminal: `cfcopy --help`. Expect: usage text, from any folder.
5. Run the setup again while CopyForge is open. Expect: message to close it; after closing, upgrade works.
6. Pick a folder that already holds other files (e.g. a Documents folder) as install folder. Expect: it installs into a `CopyForge` subfolder inside it; your other files are untouched.
7. `CopyForgeSetup.exe /S /D=C:\Temp\cf` from a terminal. Expect: silent install, files in `C:\Temp\cf`.
8. Uninstall from Settings > Apps, answer No to "delete settings". Expect: exes, shortcuts, PATH entry, right-click items gone; other files you put in the install folder are still there; settings and history kept.
9. Reinstall. Expect: history and settings still there.

## B. Security changes (new in 3.24)
10. Receive a file with LocalSend (phone > PC). Then right-click the file > Properties. Expect: "This file came from another computer and might be blocked" (the unblock tick box). In PowerShell: `Get-Content file -Stream Zone.Identifier` shows `ZoneId=3`.
11. `cfcopy localsend D:\Inbox --no-motw`, receive a file. Expect: no Zone.Identifier.
12. Start LocalSend receive with `--pin 1234`, enter a wrong PIN from the phone 5 times. Expect: refused (429). Wait 10 minutes, try the right PIN. Expect: accepted.

## C. Notifications (new in 3.25)
13. Install the ntfy app on your phone, subscribe to a long random topic. In CopyForge Settings > notification address, enter `https://ntfy.sh/<topic>`. Copy a few files. Expect: phone alert "CopyForge OK" with count, size and time; no file names in it.
14. Copy something that fails (unplug a stick mid-copy or lock a file). Expect: alert says ERRORS with a warning tag.
15. Type `http://example.com/x` in the address box and run a job. Expect: log line says http:// is only allowed for private addresses; nothing sent.
16. CLI: `cfcopy copy SRC --to DST --notify https://ntfy.sh/<topic>`. Expect: "Notification sent." and the alert.
17. Dry run (`--dry-run`) with a notify address. Expect: no alert.

## D. Retry (new in 3.25)
18. Run a copy where one file fails (open it exclusively in another program). Fix the cause. History > "Retry newest". Expect: the confirm window appears, then only the failed file is copied; others are skipped.
19. `cfcopy retry` (and `cfcopy retry 2`). Expect: "Retrying job of ..." then the skipped/failed counts.
20. Try Retry on a delete job. Expect: refused.
21. History window: all buttons fit on one row (now 1500 px wide) and the status text is readable.

## E. LocalSend history (new in 3.25)
22. Receive 2 files from a phone that sends checksums. Tray > Recent LocalSend transfers (or `cfcopy lshistory`). Expect: an extra line "finished: all 2 file(s) matched the sender's checksum".
23. Receive from the browser upload page (tray > browser upload page ON, open https://PC-IP:53317/ on the phone). Expect: "finished: 0 of N ... had a sender checksum" (browsers send none) and the files arrive.

## F. Carry-over from 3.19-3.22 (still untested on real hardware)
24. History window: Copy robocopy cmd, Check .sha256..., Save as preset all work.
25. LocalSend incoming dialog with tick boxes; "If exists" button; trusted device rule; last-received line.
26. Preview window, Explorer right-click items, tray items.
27. Reachability flag [NOT REACHABLE] in the LocalSend device list; IPv6.
28. Diagnostics report after an eject: no "does not exist" warning for the ejected drive.
29. Run `powershell -ExecutionPolicy Bypass -File "C:\dev\CopyForge-v3.22.0-net10\selftest.ps1"` again. Expect: all passed.

## G. Repo
30. GitHub > Actions: the `release` workflow only runs on a tag. Create release tag `v3.25.0` in the GitHub UI. Expect: green run; release has CopyForge.exe, cfcopy.exe, CopyForgeSetup.exe and SHA256SUMS.txt.
