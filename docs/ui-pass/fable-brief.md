# Brief: a design direction for Space Garden's UI

Paste this into the chat, attach the screenshots, and paste `current-style.md` after it.

## The game
Space Garden is an idle garden that lives on the desktop. A plant of glowing parts (a core, stems, generators, labs,
groves, fruit, wild flowers, seedlings, a Hub) grows on its own in real time, joined by soft springs that sway. The
player glances at it, taps a part for its card and toolbar, taps the core for a half ring of menu buttons, and now
and then opens a window: Expansions (the upgrade tracks; called Research in code), the Almanac (Journal, Codex,
Evolutions) or the Hub's panel. Build mode arranges the garden with shaping tools.

Constraints the design has to live within:
- **A transparent overlay over any wallpaper.** The window covers the screen above the taskbar and is always on top;
  everything off the plant and its UI is see-through and clicks fall through to the desktop. The UI must read on a
  bright photo, a mid-grey and a near-black desktop alike. The screenshots show grey (`#808080`) and dark (`#1B1F26`)
  backdrops; the `_transparent` ones show the real alpha.
- **Calm and glanceable.** It sits beside the player's work for hours. Nothing should demand attention unless
  something waits on them (the alert rings), and then gently. **Ambient** mode fades the whole garden and ignores
  clicks except on the core.
- **Low CPU.** Idle is 30 fps (15–60 by setting) at about 5–8% of one core. Prefer static drawing; any animation
  must be cheap, short, and stop when idle. No blur or backdrop filters.
- **Godot 4 2D drawing.** Panels are `StyleBoxFlat` (fill, 1 px border, corner radius, a simple shadow), text is
  `Label`, icons are drawn in code with lines and arcs, motion is tweens on opacity, position or scale. Fonts can be
  added as files. Anything else needs to be drawable that way.
- **Scale.** Text sizes are screen pixels (the screenshots are 1920 px wide at 100%); there is no UI scaling setting
  yet.

## What I'm asking for
1. **An audit** of the current UI from the screenshots and the inventory: what works, what's inconsistent, what
   reads poorly over a wallpaper, what feels unfinished.
2. **A whole-UI design direction:**
   - a type scale (font choice and sizes, weights, when to use each);
   - a spacing scale;
   - colour tokens (surfaces, borders, text levels, accents, states), including how the kind hues are used in UI;
   - corner radii;
   - the panel, card, pill, button and window style (header, controls, tabs);
   - the icon style (stroke, size, grid);
   - motion rules (what moves, durations, easing).
3. **A ranked list of concrete changes**, most value first. Each should be specific enough for another model to
   implement without further judgement calls: which surface and file, the exact values (sizes, colours as hex with
   alpha, radii, margins), and what it should look like when done. Group them so related changes land together, and
   mark any that change behaviour or layout rather than look.

## Output format
One Markdown document meant to become `docs/ui-style.md`: the tokens and rules first (as tables where that helps),
then the audit, then the ranked changes. Name tokens so they can become constants in one C# file (for example
`UiStyle.Surface`, `UiStyle.TextDim`, `UiStyle.RadiusCard`).

## What not to change
- **The plant and node art**: the parts' shapes, colours, outlines, glow, links, fruit and blobs, and the shaping
  tools' look. They come from the original game and are tuned separately.
- **The game rules**: what each panel offers, the numbers, the costs.

If something in either clearly hurts the UI (a kind hue that clashes with a panel accent, a rule that forces an
awkward layout), flag it in a separate short section rather than designing around it silently.

## Notes on the screenshots
`shots/INDEX.md` says what each file shows. `zoom-*` files are 2× crops of the small surfaces. The settings menu
(a default Godot popup), hover tooltips and the Undo prune pill (switched off in this build) couldn't be captured.
