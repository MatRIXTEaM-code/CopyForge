# Security notes

Last full review: 2026-12-05 (v3.25.0). Reviewed by reading the code; no external penetration test.

## What was checked

| Area | Result |
|---|---|
| LocalSend receiver: file names | Names are cleaned part by part (no `..`, drive letters, `:` streams, reserved device names, trailing dots/spaces, `.cfpart`), then the final path must stay inside the receive folder. OK. |
| LocalSend receiver: session | One session, bound to the sender's IP, random per-file tokens, 10 minute idle timeout, connection limit (16), file count limit (10 000), free-space check. OK. |
| LocalSend PIN | Constant-time compare; 5 wrong tries lock that IP. Fixed in 3.24.0: the lock now expires after 10 minutes (it used to last until restart). |
| Received files | Fixed in 3.24.0: files now get the Windows "downloaded from the internet" mark (Zone.Identifier), so SmartScreen and Office Protected View check anything that arrives from another device. `--no-motw` turns it off. |
| LAN `send` / `receive` | TLS with pinned fingerprint plus an AES-256-GCM layer keyed from a shared secret; relative paths pass `Wire.SafeRel` and a root check. Listens on 127.0.0.1 unless told otherwise. OK. |
| Programs started | Only `schtasks`, `powershell`, `cmd`, `shutdown`, `rundll32` from the Windows system folder, and the script named by the user with `--on-finish` / `--on-error` (full path, .ps1/.cmd/.bat/.exe only, no shell). Scheduled jobs cannot delete/wipe/shut down. OK. |
| Job files (`cfcopy run`) | A job file runs cfcopy commands as you, including `--on-finish`. Only run job files you trust, as with any script. |
| Installer (new in 3.23.0) | Per-user, no elevation. Zip entries are checked against path escape. Fixed in 3.24.0: the uninstaller used to delete every file in the install folder; it now removes only CopyForge's own files and the folder only if empty. Setup no longer installs into a non-empty folder that is not CopyForge's (it uses a `CopyForge` subfolder). |
| Installer trust | Setup and the exes are not code-signed, so SmartScreen warns. Verify downloads with `SHA256SUMS.txt`. |
| Notifications (3.25.0) | Optional. Sends one summary line to the address you set; no file names or paths. https required (http only for private addresses), no redirects followed, 10 second timeout, nothing sent for dry runs. Anyone who can read the address (an ntfy topic name) can read the summaries, so use a long random topic. |
| New in 3.26.0 | `smbmap` passes the drive letter and share to PowerShell in environment variables, not in the command text, after checking their shape. The HTML report escapes every value. The paste hotkey is off by default and only reads the file list from the clipboard and the folder of the focused Explorer window. The cloud-file check reads attributes only; it downloads nothing. ASC MHL and version clean-up only touch the `ascmhl` folder and CopyForge's own date-named `.cf_versions` folders. |
| New in 3.27.0 | The drive-health check runs the system PowerShell with a fixed command; the drive letter (one letter, checked) goes in an environment variable, not the command text. `.cfignore` files are plain text (max 256 KB), read only from source folders, and only ever leave things out; they cannot add, delete or run anything. The duplicate check hashes read-only and only skips a copy when size and SHA-256 both match. `scrub` notifications carry counts, not file names. |
| Settings / history / presets | Plain JSON in `%APPDATA%\CopyForge`; no secrets stored except the LocalSend PIN and trusted device names (user-readable, like the rest of the profile). |

## Known limits

- Anyone who can write to your install folder or `%APPDATA%\CopyForge` can change what runs as you (true of every per-user program).
- Code signing needs a certificate; not done.
- The Windows 11 modern right-click menu needs a signed packaged shell extension; not done.

Report issues privately to the repository owner.
