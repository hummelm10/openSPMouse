# LCD applets and bezel keys

OpenSPMouse currently renders one function-key page. Its CAD profile and context
follow the foreground application. LCD applets are a separate display choice:
choosing Picture Viewer or Clock will not change six-axis navigation or button
mappings for the active CAD application.

## Current bezel behavior

All nine LCD bezel keys are decoded from the display interface. Menu and
Settings bring up the desktop app; Back and OK redraw the current page; Left
and Right have no action. Up and Down change the saved image brightness in 10%
steps. Light toggles the image off and on. The LCD control transfer has not
visibly changed the physical backlight on the attached device, so image
blanking should not be presented as switching off the backlight.

## Planned navigation

| Key | Function page or chooser | Picture Viewer | Clock |
| --- | --- | --- | --- |
| Menu | Open the applet chooser | Open the chooser | Open the chooser |
| Left / Right | Cycle applets directly; in the chooser, move its selection | Previous / next image | Change clock face or format |
| OK | Open the chooser or activate its selection | Pause / resume slideshow | Show or hide date |
| Back | Close the chooser or return to Function Page | Return to Function Page | Return to Function Page |
| Settings | Open the desktop LCD settings for folder, timing, and appearance | Same | Same |
| Up / Down | Adjust saved image brightness | Same | Same |
| Light | Blank / restore the image | Same | Same |

The five numbered keys keep their active profile mappings. When one is pressed
from an applet, the mapping runs once and the LCD returns to the function page.
The chooser shows the current applet and selection clearly on the physical
320×240 LCD. Reconnecting the display restores the selected applet; changing
the foreground CAD application still changes the function page behind it.

## Picture Viewer

- Choose a local image folder in the desktop GUI. Show supported image files in
  filename order or shuffled order, with an editable interval and fit/fill
  choice. Skip unreadable files and show a useful empty-folder message.
- Allow manual opening from the bezel and optional automatic opening after a
  chosen period without SpacePilot input. Left and Right step between images;
  OK pauses or resumes. Cap motion returns to the function page without
  interrupting navigation; a numbered key returns and runs its mapped action
  once.
- Avoid a permanently fixed frame or caption. Offer optional image position
  shifts and pixel dimming or blanking after inactivity. These reduce static
  content; they do not guarantee prevention of image retention or backlight
  shutoff.
- Decode and resize images off the UI thread, bound memory use, and release
  file handles so a user can replace pictures while the slideshow runs. Use
  only user-selected or original images.

## Clock

Start with a digital clock using the computer's local time and date, with
12/24-hour format selection. Move the clock's placement periodically so its
digits and labels do not stay at one fixed pixel position. Keep the same idle
dim/blank and return controls as Picture Viewer. Additional clock faces can
follow after the first version works on the physical display.

## Implementation order and checks

Finish the Fusion gate first. Before MitCad and SolidCraft, add a display-mode
state machine, the on-device chooser, Picture Viewer, and Clock. Keep this
controller independent of foreground application identity so a later browser
profile such as Onshape can use the same LCD pages.
Keep LCD frame writes serialized with the existing preview and reconnect path.
Test key press edges, chooser selection, image advance, pause/resume, idle
start/return, foreground changes, unplug/replug, settings persistence, and the
actual bezel and screen on the attached SpacePilot Pro.
