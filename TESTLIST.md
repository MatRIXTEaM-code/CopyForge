# CopyForge 3.27.0 test list

Tick each as you go. "Expect" says what a pass looks like. Tests marked (new) are new since 3.22.

## A. Install and uninstall (new in 3.23-3.24)
1. Run `CopyForgeSetup.exe` (accept SmartScreen: More info > Run anyway). Expect: wizard, default folder `%LOCALAPPDATA%\Programs\CopyForge`, no admin prompt.
2. Install with all boxes ticked. Expect: app starts; icon is the blue tile with orange arrow in window, taskbar, tray; Start Menu and Desktop shortcuts exist.
3. Settings > Apps > Installed apps. Expect: CopyForge 3.27.0 listed.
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
30. GitHub > Actions: the `release` workflow only runs on a tag. Create release tag `v3.27.0` in the GitHub UI. Expect: green run; release has CopyForge.exe, cfcopy.exe, CopyForgeSetup.exe and SHA256SUMS.txt.

## H. New in 3.27.0
31. Folder with OneDrive files set to "Free up space" (blue cloud). Copy it in the GUI. Expect: a window "ONLINE-ONLY CLOUD FILES" with a count and size. LEAVE THEM OUT: those files are not copied and the skipped count rises. Run again and choose COPY: Windows downloads them. (Not testable on the build machine: needs real OneDrive placeholders.)
32. `cfcopy cloudscan "C:\Users\<you>\OneDrive"`. Expect: "N of M file(s) are online-only..." and exit code 1 when N > 0.
33. `cfcopy copy SRC --to DST --skip-cloud`. Expect: the log says online-only files are left out and how many.
34. Settings > tick "Hotkey Ctrl+Alt+Shift+V". In Explorer select 2 files, Ctrl+C, open another folder, press the hotkey. Expect: CopyForge opens, the sources and destination are filled in, the confirm appears. Repeat with Ctrl+X: expect MOVE. Press the hotkey in a non-Explorer window: expect a tray balloon. Untick the setting: the hotkey stops working.
35. History > "Report (HTML)". Expect: a page opens from Documents\CopyForge reports with the newest job. Run a job with the manifest option first to see the file fingerprints. Print to PDF.
36. `cfcopy copy SRC --to DST --mhl`. Expect: an `ascmhl` folder in DST with a .mhl file and ascmhl_chain.xml. Run it again: generation 2 appears. Change a file in DST and run `cfcopy mhl DST`: expect a refusal naming the file. If you have Pomfort Silverstack, Hedge/OffShoot or `pip install ascmhl`, open the folder there and confirm it reads the seal.
37. Settings: tick "Keep old copies", set "Remove old copies after" to 1 day. Overwrite files a few times over two days. Expect: .cf_versions sets older than a day disappear after a job. Set "Keep newest" to 2 and check only 2 sets remain.
38. `cfcopy smbmap Z: \\<server>\<share>` (a Windows 11 / Server 2022+ share). Expect: the mapping is listed. Copy a big text/VM-type file to Z: and compare the time with the plain share. Then `net use Z: /delete`.
39. Tray > "Test a USB stick / card for fake capacity...". Pick a small old stick first. Expect: progress in the log, then PASSED or a failure summary; the test files are removed.
40. Settings window: all new rows are visible and the bottom row is not clipped. History window: the Report button fits.
41. Open Diagnostics (Ctrl+D) and close it straight away, three times. Open it again and look at the report. Expect: no "unhandled error" at the bottom of the report.

## I. New in 3.27.0
42. Settings window: the two new ticks (skip duplicates, save a report of every job) are visible and the bottom buttons are not clipped.
43. Tick "Save an HTML report of every job", copy a small folder. Expect: "Report saved: ..." in the log and the file in Documents\CopyForge reports.
44. `cfcopy copy <folder> --to <dest> --manifest`, then `cfcopy scrub <dest>`. Expect: RESULT: clean. Change one file in dest, scrub again. Expect: CHANGED line, exit code 1.
45. Add `--notify https://ntfy.sh/<your-secret-topic>` to the scrub of a damaged folder. Expect: a phone message with counts only. On a clean folder: no message.
46. `cfcopy schedule add scrub-weekly --weekly SUN 10:00 -- scrub <dest> --quiet --notify <url>`; then `schedule list`; run it once from Task Scheduler.
47. Put a `.cfignore` in a source folder with `*.tmp` and `node_modules/`. Copy it. Expect: those are not in the destination and the log says "Left out by .cfignore".
48. Tick "skip duplicates", copy a folder whose files already exist under another name/subfolder of the destination. Expect: "Duplicate left out" lines and a total in the log; the files are not copied twice.
49. Press Ctrl+D (Diagnostics) with a fixed internal disk as destination. Expect: a "Destination disk health" line (Healthy). With a USB stick: "reports no health information" is normal.
