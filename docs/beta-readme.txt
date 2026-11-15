SPACE GARDEN (closed beta)
==========================

Thank you for testing! Space Garden is an idle garden that lives on your desktop: a small
plant floating over your other windows, growing while you work.

Windows 10 or 11 (64-bit). Nothing else to install.


RUNNING IT
----------
1. Unzip the whole SpaceGarden folder somewhere you keep programs (Documents is fine).
   Keep SpaceGarden.exe next to its data_SpaceGarden_windows_x86_64 folder; it needs it.
2. Double-click SpaceGarden.exe.
3. Windows may say "Windows protected your PC". The beta isn't signed, so Windows doesn't
   know it yet. Click "More info", then "Run anyway". It only asks the first time.

The garden has no taskbar button. It lives in the system tray (by the clock; look under the
^ arrow if it's hidden):
  - Left-click the tray icon to hide or show the garden (hidden, it pauses).
  - Right-click it for Settings, including Quit.
  - Ctrl+Alt+G, from anywhere, wakes the garden.
Clicks anywhere off the plant go through to your desktop as usual.

It doesn't start with Windows. Run SpaceGarden.exe again whenever you want it back; it
catches up the time it was closed (up to 3 days).


SAVES
-----
The garden saves every minute and when you quit, to:
    %APPDATA%\Space Garden Beta\garden.json
(paste that path into File Explorer's address bar to open it). Uninstalling is just deleting
the SpaceGarden folder and that one.

This is a beta: a later version may start a new garden instead of loading this one.


SENDING YOUR LOGS
-----------------
Right-click the plant (or the tray icon) and choose "Export logs". It writes five small CSV
files (your garden's history, totals and journal; nothing else from your PC) to
    %APPDATA%\Space Garden Beta\exports\
and opens that folder. Attach those files when you send your feedback.
