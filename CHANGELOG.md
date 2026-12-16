# Changelog

## 3.27.2

- A drive that drops off and comes back (USB stick or port resetting) no longer burns a file's 3 retries in a few seconds. After a reconnect the copy now lets the device settle (3 s, longer with each drop, up to 30 s, shared by all workers) and the file's retry count is not used up (up to 8 reconnects per file). After 3 drops the log says plainly that the port, cable, hub or stick is at fault.

## 3.27.1 (security hardening)

- Checksum-file check (`hashcheck`): the "path leaves the folder" test now requires a folder separator, so a sibling folder with the same name prefix (C:\data vs C:\data2) can no longer slip through.
- ASC MHL files are read with DTD processing refused and no external resolver, since they can come from a drive we did not write.
- Wildcard rules (`.cfignore`, include/exclude) have a 200 ms match timeout so a hostile pattern cannot stall a job.
- Review found no vulnerable or deprecated NuGet packages.

## 3.27.0

- `cfcopy scrub FOLDER [--notify URL]`: re-checks a backup against its cfmanifest.json (same check as `audit`) and, with `--notify`, sends a message only when something changed or went missing (`--notify-always` also reports clean runs). `schedule add` accepts `scrub`, so a weekly integrity check is one command. The message holds counts only, never file names.
- Drive health: Diagnostics now asks Windows whether the destination disk is Healthy and warns if it is not. USB sticks and cards usually report nothing; that is shown as "no health information", not as a pass.
- Copy only: option "skip duplicates" (`--skip-duplicates`, Settings tick): a file is not copied when the same size and SHA-256 already exists elsewhere in the destination tree. Off by default.
- `.cfignore`: a file of that name in a source folder lists things to leave out (`*.tmp`, `node_modules/`, `build/obj/`; `#` comments; trailing `/` = folders only; `!` lines are not supported and are ignored). It covers that folder and everything below. `--no-cfignore` switches it off.
- Auto-report: option "Save an HTML report of every job" (`--auto-report`, Settings tick) writes the report into Documents\CopyForge reports.

## 3.26.2

- History window: the status after "Report (HTML)" was cut off ("REPORT SAVED IN D…"); it now just says REPORT SAVED.

## 3.26.1

- Diagnostics window: closing it while the report was still being built caused an "ObjectDisposedException" entry in the crash log. The late result is now dropped quietly.

## 3.26.0

- **Online-only cloud files.** Before a copy starts, CopyForge now looks for OneDrive / SharePoint placeholder files (the data is not on this PC; copying them makes Windows download each one). The GUI asks whether to leave them out; the CLI prints a note and has `--skip-cloud` (leave out) and `--no-cloud-check`. `cfcopy cloudscan PATH...` just counts them.
- **Paste with CopyForge hotkey** (Settings, off by default): copy files in Explorer with Ctrl+C, open the target folder, press Ctrl+Alt+Shift+V. CopyForge reads the clipboard (cut = move) and the folder shown in the focused Explorer window and starts the job (after the usual confirm).
- **HTML job report**: History window > "Report (HTML)", CLI `cfcopy report [N] [--out FILE]` or `--report FILE` after a job. One page: who, when, outcome, files, bytes, verification, errors, and per-file SHA-256 when the destination holds a manifest. Prints to PDF from any browser.
- **ASC MHL seals** (Settings or `--mhl`; `cfcopy mhl FOLDER` for an existing folder): writes the `ascmhl` folder (xxh128, history chain with C4 ids, directory hashes) after a clean job. A second seal marks unchanged files "verified" and refuses to seal if a sealed file changed or vanished. Checked against the reference `ascmhl` tool: it accepted the seals and computed identical root hashes.
- **Version clean-up**: with "keep old copies", Settings has "remove old copies after N days" and "keep newest N sets" (`--versions-days`, `--versions-keep`). Only folders CopyForge named (date_time) are ever removed, and never the current job's.
- **SMB compression**: `cfcopy smbmap Z: \\server\share` maps a share with SMB compression on (Windows 11 / Server 2022+); `--smb-compress` adds /COMPRESS to the `--show-robocopy` command. CopyForge's own copy engine cannot ask for compression per file, so the mapped drive is the way.
- **Fake-capacity test in the app**: tray menu > "Test a USB stick / card for fake capacity..." (the command line `cfcopy fakecheck` already existed).
- History window is wider (1660 px) for the new button; Settings is taller (720 px).

## 3.25.2

- Settings window: it is now taller and wider (1100 x 640). The form's 10 px padding meant the panel was shorter than the controls inside it, so the bottom row and the right edge were clipped.

## 3.25.1

- Settings: the Check / Repair and LocalSend buttons were left behind when the bottom row moved down for the new notification field and overlapped it; they are back in line with Defaults / Audit / Close.

## 3.25.0

- Phone / webhook notification when a job ends: Settings > notification address (GUI) or `--notify URL` (CLI). Works with ntfy.sh topics or any web address that accepts a POST. Only a one-line summary is sent (outcome, file count, size, time), never file names. https:// is required (http:// only for this PC or private-network addresses); no password in the address.
- `cfcopy retry [N]` and a "Retry newest" button in History: run a previous job again with its saved options. Files already copied are skipped, so only the failed ones are copied. Delete jobs are never repeated this way.
- LocalSend history now also records when a received transfer finished and whether every file matched the sender's checksum.

## 3.24.0

Security review (see SECURITY.md).
- LocalSend: received files now carry the Windows "downloaded from the internet" mark (SmartScreen / Office Protected View check them). `cfcopy localsend --no-motw` turns it off.
- LocalSend: the wrong-PIN lock on an address now expires after 10 minutes instead of lasting until restart.
- Uninstaller: removes only CopyForge's own files (it used to delete every file in the install folder, which would hurt if you had installed into a folder with other files). Setup now uses a CopyForge subfolder if you pick a non-empty folder.

## 3.23.1

- New application icon (assets/copyforge.ico) on CopyForge.exe, cfcopy.exe, the installer, the window, the tray and shortcuts.

## 3.23.0

- New installer, CopyForgeSetup.exe: installs for the current user (no administrator prompt) into %LOCALAPPDATA%\Programs\CopyForge, with Start Menu and optional Desktop shortcuts, optional PATH entry so `cfcopy` works in any terminal, an Add/Remove Programs entry and Uninstall.exe. Warns if the .NET 10 Desktop Runtime is missing.
- Silent install: `CopyForgeSetup.exe /S` (optionally `/D=C:\Tools\CopyForge`). Silent uninstall: `Uninstall.exe /uninstall /S`.
- Uninstall removes files, shortcuts, PATH entry, Explorer right-click items and the registry entry; asks whether to delete settings and history.
- CopyForge.exe accepts `--remove-shell` (removes the Explorer right-click items and exits; used by the uninstaller).

## 3.22.2

- Diagnostics: a destination drive that is not ready (ejected after the last job, or unplugged) is now reported as information, not as a "does not exist" warning.
- USB 2.0 warnings now say "Windows reports ..." and the end of a job notes when the measured speed (more than 45 MB/s through the drive) shows Windows reported the USB version wrongly.

## 3.22.1

- The source-folder picker title now says files are not shown there and to use + FILE to pick files (Windows folder pickers only list folders).

## 3.22.0

- LocalSend receiving: connection limit (16 at once, extras are dropped) so a flood of connections cannot exhaust the PC.
- LocalSend receiving: also listens on IPv6 (dual-stack), so devices that reach this PC by an IPv6 address can connect.
- LocalSend receiving: optional browser upload page. Turn it on from the tray menu (or `cfcopy localsend --web`) and any browser on the network can open https://this-pc:53317/ to send files, with no app installed. It still asks you to accept (or needs the PIN) and cannot be made a trusted device.
- LocalSend window: after Find, each device is checked on its LocalSend port and flagged "[NOT REACHABLE]" with a firewall hint when it does not answer.
- Tray menu: quick toggle for the browser upload page and for keeping the window on top.
- scripts/selftest.ps1: command-line self-test for Windows.
- 4 new smoke tests (103 total).

## 3.21.0

- LocalSend receiving: `cfcopy localsend --hash-log` appends the SHA-256 of every received file to received.sha256 in the receive folder (check it later with `cfcopy hashcheck`).
- History window: "Save as preset" turns the newest job into a preset using its saved options.
- A trusted-device entry only counts as a rule when it ends in :rename, :skip or :overwrite, so device names containing a colon keep working; overwrite never replaces received.sha256.
- 1 new smoke test (99 total).

## 3.20.0

- Job history now stores each job's full options, so "Copy robocopy cmd" in the History window includes filters, overwrite mode, threads, retries etc. (jobs recorded before this version still give a basic command).
- LocalSend receiving: per-device file-exists rule - write `Phone:skip` or `Phone:overwrite` in the trusted-devices box (a plain name keeps the default).
- LocalSend window: a "last received" line shows the latest transfer activity.
- 1 new smoke test (98 total).

## 3.19.0

- LocalSend receiving: choose what happens when a file already exists - rename (default), skip or overwrite (button in the LocalSend window, `--on-conflict` for `cfcopy localsend`).
- LocalSend receiving: the incoming-files window now lists every file with a tick box, so you can untick what you do not want before accepting.
- History window: "Copy robocopy cmd" puts the nearest robocopy command for the newest job on the clipboard; "Check .sha256..." verifies a checksum file.
- 5 new smoke tests (97 total).

## 3.18.0
- `cfcopy hashmake FOLDER [--out FILE]` writes a standard SHA-256 checksum file (sha256sum format, works with `sha256sum -c`); `cfcopy hashcheck FILE.sha256 [--to FOLDER]` verifies a folder against any such file (e.g. one that came with a download or from another PC). Paths that leave the folder are refused.
- `--show-robocopy` on copy / move / sync prints the nearest robocopy command(s) plus notes on what robocopy cannot do (verify, versions, delta, manifest, speed limit), and exits without copying.

## 3.17.0
- Sync, move and delete confirmations now open a scrollable window listing every file that will be copied/moved and every file that will be deleted (deletions in red), instead of a short text box with five examples. Cancel changes nothing.

## 3.16.0
- History window: "Re-check newest" compares the newest (searched) job's sources with its destination(s) again and shows identical / how many differ. Size and date comparison, not content; not for move or delete jobs.

## 3.15.0
- `--on-error SCRIPT` (and a Settings field): run a script only when a job ends with errors or is cancelled; exit code in CF_EXITCODE.
- `cfcopy recheck [N]`: compare the Nth most recent job's sources with its destination(s) again (changes nothing; exit 1 if anything is missing or different). Not available for move or delete jobs.
- LocalSend history: every send and every accepted/declined receive is logged. `cfcopy lshistory [N] [--search DEVICE]`, and a tray item "Recent LocalSend transfers".

## 3.14.0
- LocalSend window: editable "trusted device names" list (separate with ;) so you can review or remove trusted devices.

## 3.13.0
- LocalSend receive: after you accept a transfer you can choose ALWAYS to trust that device name; trusted devices are accepted without a prompt. Tray menu has "Forget trusted LocalSend devices". (Names are not authenticated; use a PIN for stronger protection.)
- Quick send (tray / Explorer) now uses the device PIN typed in the LocalSend window, which is remembered.
- Explorer right-click: "Send to favourite LocalSend device (CopyForge)" sends the selection straight to the favourite (waits 1.5 s to gather a multi-file selection). Turn the Explorer option off and on in Settings to add it.

## 3.12.0
- LocalSend window: Cancel send button while a transfer runs, and a favourite device name.
- Tray menu: "Send the source list to <favourite>" - finds the device and sends with no further clicks (the other device still asks to accept).
- Explorer right-click: "Send with LocalSend (CopyForge)" adds the file or folder to the source list and opens the LocalSend window. Turn the Explorer option off and on in Settings to add it if you already had it on.

## 3.11.0
- LocalSend window (tray menu or Settings > LocalSend...): receive settings (folder, device name, PIN), an accept/decline prompt in the main window for every incoming transfer (no prompt when a PIN is set), and a device list with Find devices / Send for the files and folders in the main window's source list.
- `cfcopy lsfind` lists LocalSend devices; `cfcopy lssend SOURCE... --to DEVICE [--pin PIN]` sends files or folders (SHA-256 included, device certificate checked against the announced fingerprint).

## 3.10.0
- `cfcopy localsend FOLDER`: receive files from the LocalSend app (protocol v2, HTTPS, multicast discovery). Asks before accepting each transfer; `--pin` makes senders enter a PIN and `--auto-accept` (needs a PIN) skips the question. File names are cleaned, nothing is overwritten, only the accepted sender can upload, SHA-256 is checked when the sender gives it.
- Tray icon (always present while CopyForge runs): save the current job as a preset, run or remove presets from its menu. Running a preset asks the same confirmation as a normal job.
- Settings: "Check a plugged-in drive against its repair data" - when a drive with a `.cf_parity` folder is plugged in, CopyForge checks it in the background and shows a notification.

## 3.9.0
- Settings: "Repair data after copy" percentage (copy, move and sync write repair data to every destination after a clean job) and a "Check / repair a folder..." button.
- `cfcopy schedule` can now run `protect` and `repair` (for example a weekly `repair FOLDER --check`).
- Release workflow puts the SHA-256 checksums into the GitHub release notes.

## 3.8.0
- Repair data: `cfcopy protect FOLDER [--redundancy 5]` writes Reed-Solomon repair files into `FOLDER\.cf_parity`; `cfcopy repair FOLDER [--check]` finds damaged files and rebuilds them in place. `--parity N` on copy/move/sync does it after a clean job.
- Damaged stretches are spread over many groups, so a bad patch of disk (a few MB) is repairable at 5 percent. Too much damage is reported, never hidden. Repair data protects itself with a checksum.
- Sync and prune never delete `.cf_parity`.

## 3.7.0
- Settings: new controls for keep-old-versions, resume size and a run-after-job script (the GUI now runs it too, result in `CF_EXITCODE`), plus a keep-window-on-top option.
- Settings window is now two columns (1080 x 560) so it fits 768-px screens.
- Window title shows the live speed and percentage while a job runs.

## 3.6.0
- BLAKE3 verify algorithm (Settings segment / `--verify-algo blake3`); own managed implementation, checked against the reference on 18 input sizes.
- `--versions`: old copies of replaced files and sync-deleted files are kept in `DEST\.cf_versions\date_time\` (copy and sync; the folder is never touched by sync).
- `--on-finish SCRIPT`: run a .ps1 / .cmd / .bat / .exe when a CLI job ends (result in `CF_EXITCODE`).
- Fix: sync no longer deletes a resumable `.cfpart` file that the source will recreate.

## 3.5.0
- Resume: an interrupted copy of a big file (256 MB or more, `--resume-mb N`, `--no-resume`) keeps its `.cfpart` file; the next run compares it block by block with the source and only rewrites what differs. Also works after a retry inside the same job.
- `cfcopy schedule add|list|remove`: run a saved job from Windows Task Scheduler (as you, while you are logged on; no password stored; no delete/wipe/shutdown jobs).
- Windows notification when a job finishes while CopyForge is minimised or in the background.

## 3.4.1
- Verify can also compare files skipped as "identical" byte for byte and copy them again if they differ: Settings checkbox / `--verify-skipped`. Catches silent corruption that same-size-and-time checks miss.

## 3.4.0
- Windows is kept awake while a job runs (can be turned off in the CLI with `--no-keep-awake`).
- Speed limit: Settings "Speed limit" / `--limit-mb N` (uses the CopyForge pipeline so the limit applies).
- Per-file CSV log: Settings checkbox (saved in your AppData folder) / `--log FILE`.
- Shut down or sleep the PC when a job finishes without errors: Settings checkbox / `--after shutdown|sleep` (shutdown gives 60 s to cancel with `shutdown /a`).
- New `cfcopy wipe PATH --yes [--passes N]` secure overwrite-and-delete (not reliable on SSD / USB flash).

## 3.3.12
- Settings: "Sign the manifest" label aligned with the other checkboxes.

## 3.3.11
- Send/receive: extra AES-256-GCM layer (keys derived from the shared secret) on top of TLS; tamper, replay and wrong-key detection. Both ends need 3.3.11 or newer.
- Receiver: limit of 2 simultaneous connections per address.
- New `cfcopy fakecheck` fake-capacity drive test.
- Crash log rotates at 1 MB.
- Audit explains when a valid signature is not pinned (`--pin`).

## 3.3.10
- Security hardening: DLL search restricted to System32, private-key/secret files restricted to the current user, manifest path validation, full path for PowerShell in VSS, modern certificate loading.
- Diagnostics report shows post-quantum crypto support.

## 3.3.9
- Eject wait can be cancelled; status shows "EJECTING - COPY FINISHED" instead of "TRANSFER ACTIVE".

## 3.3.8 - 3.3.6
- Eject retry button; eject waits up to 60 s for the volume to be released.

## 3.3.7
- Verify on a removable drive forces a flush first (fixes spurious first-read mismatches).

## 3.3.5 - 3.3.1
- Direct write of small files on USB sticks (much faster); setting "USB sticks: write small files straight to their final name".
- GUI layout fixes: history/pause buttons, status moved to the header strip.
- USB version detection (warns on USB 2.0).

## 3.3.0 - 3.2.0
- Earlier feature work: verify algorithms, manifests and signing, delta update, VSS, LAN send/receive, job history, watch mode.
