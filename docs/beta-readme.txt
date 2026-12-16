SPACE GARDEN (closed beta, round 2)
===================================

Thank you for testing again! Space Garden is an idle garden that lives on your desktop: a
small plant floating over your other windows, growing while you work.

Windows 10 or 11 (64-bit). Nothing else to install.


START A NEW GARDEN
------------------
This build loads your garden from the first round. Please start over so we see the whole
journey: right-click the plant (or the tray icon) and choose "New garden...". Your old garden
can't be brought back after that.


WHAT'S NEW
----------
- Seedlings are now called Bloomlings. They work as before.
- Crawlers. Late in the core track (in Expansions) comes the Home Node. It unlocks the Home,
  a new flower you plant from a part's bud buttons like a grove or a lab. Each Home brings
  a crawler, a small creature that walks the plant.
- Berries. Crawlers eat the orange Berries that grow on Homes, from a grove's growth motes.
  Keep a grove a few links from each Home, or its crawlers go hungry and can starve.
- Wisdom and the skill map. Every living crawler earns wisdom. Spend it on the skill map,
  opened from a Home's button or the Crawlers window. Each skill costs more than the last.
- Jobs. Skills teach the crawlers jobs: carry Notes to the core for genes (Research), carry
  Watts to charge parts (Charge), dance on the core to power the plant, tend groves, breed,
  or ponder for extra wisdom. Each crawler loves one job and does it more often.
- The Shaman and the Elite, from the skill map. The Shaman blesses crawlers with speed, buffs
  parts, and can execute a crawler you mark with the x at the end of its row in the Crawlers
  list. The Elite is a stronger, faster crawler.
- To watch them, turn on "Crawlers" at the foot of the Garden card: it lists every crawler,
  with its health and what it's doing.
- Careful when pruning: a crawler standing on a part you cut dies with it.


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
catches up the time it was closed or hidden, up to 12 hours (it was 3 days). While it does,
a ring fills around the core under a "Catching up" sign; the garden is back when it's done.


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
files (your garden's history, totals and journal, now with your crawlers; nothing else from
your PC) to
    %APPDATA%\Space Garden Beta\exports\
and opens that folder. Attach those files when you send your feedback.
