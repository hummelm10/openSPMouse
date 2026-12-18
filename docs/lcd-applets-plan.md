# LCD applets and bezel keys

OpenSPMouse renders a function-key page, an on-device chooser, Picture Viewer,
and Clock. Its CAD profile and context follow the foreground application.
LCD applets are a separate display choice:
choosing Picture Viewer or Clock will not change six-axis navigation or button
mappings for the active CAD application.
Each full app launch starts on the LCD APPS chooser with Function Keys selected;
the configured idle applet opens if the chooser is left untouched. A USB display
reconnect keeps the current LCD page instead of returning to the chooser.

## Bezel behavior

All nine LCD bezel keys are decoded from the display interface. Menu opens the
on-device chooser. Settings opens an on-device settings page, where Left and
Right adjust saved image brightness in 10% steps. Up and Down navigate the
vertical chooser and settings rows. Light toggles the image off and on. The LCD control transfer has not
visibly changed the physical backlight on the attached device, so image
blanking should not be presented as switching off the backlight.

## Navigation

| Key | Function page or chooser | Picture Viewer | Clock | Settings |
| --- | --- | --- | --- | --- |
| Menu | Open the applet chooser | Open the chooser | Open the chooser | Open the chooser |
| Up / Down | Move through chooser choices | Reserved for future picture controls | Reserved for future clock faces | Select Brightness or Desktop settings |
| Left / Right | Cycle applets directly; also move chooser selection | Previous / next image | Change 12/24-hour format | Adjust brightness when selected |
| OK | Open the chooser or activate its selection | Pause / resume slideshow | Show or hide date | Open the desktop LCD settings when selected |
| Back | Close the chooser or return to Function Page | Return to Function Page | Return to Function Page | Return to the previous page |
| Settings | Open on-device Settings | Same | Same | Return to previous page |
| Light | Blank / restore the image | Same | Same | Same |

The five numbered keys keep their active profile mappings. When one is pressed
from an applet, the mapping runs once and the LCD returns to the function page.
The chooser shows the current applet and selection clearly on the physical
320×240 LCD. Reconnecting the display restores the selected applet; changing
the foreground CAD application still changes the function page behind it.

## Picture Viewer

- The desktop GUI selects a local image folder, interval, filename or shuffle
  order, and fit/fill layout. The loader scans at most 5,000 supported files,
  skips unreadable images, decodes one bounded frame off the UI thread, and
  releases file handles after decoding. Apply LCD settings rescans the folder,
  including files added since the previous scan.
- Manual opening and configurable automatic opening after SpacePilot inactivity
  are implemented. If no picture is configured, automatic idle opening uses
  Clock instead. Left and Right step between images; OK pauses or resumes.
  Meaningful cap motion returns to the function page without interrupting
  navigation; a numbered key returns and runs its mapped action once.
- Pictures and optional captions shift position at a configured interval; the
  slideshow has no fixed title. Slide changes use a short randomly selected
  fade, wipe, or dissolve. Light blanks the image. Automatic dim/blank
  after a second idle period remains a later option. These measures do not
  guarantee prevention of image retention or backlight shutoff.
- Use only user-selected or original images.

## Clock

The first digital clock uses the computer's local time and optional date, with
12/24-hour format selection. It starts centered and shifts by at most four
pixels periodically so digits and labels do not stay at one fixed pixel
position. Additional clock faces can follow after the first version works on
the physical display.

The centered source build was checked on the physical SpacePilot Pro LCD on
December 17, 2026; the user confirmed the time, date, and outline now look
centered. Preview.14 and later include this layout and the smaller periodic
shifts that keep the clock clear of the display edge. The installed-build
clock check remains pending.

## Implementation order and checks

The controller and renderers use the existing serialized display refresh path
and remain independent of foreground application identity, so a later browser
profile such as Onshape can use the same pages. Automated state, renderer,
transition, folder-loader, and settings-persistence checks pass. Applying LCD
settings found a newly added image in an unchanged folder. The desktop preview
showed Clock and a rotating test-picture folder; the two-second idle test
switched from Function Page to Clock. On the physical LCD, Menu showed all three
choices, Up/Down moved the selection, Settings and Left/Right changed brightness,
and the user's Picture Viewer slides changed with transitions while bezel
controls remained responsive. The physical Clock showed the current local time
and date, updated at the minute, and remained readable. Picture Viewer returned
after unplug/replug and kept advancing photos without a key press; input and LCD
both recovered. Picture Viewer kept advancing through MitCad and another app's
foreground changes, and Back returned to the function page for the app then
in front. The first applet phase has passed its physical checks; future clock
faces and additional screen protection behavior remain later enhancements.
