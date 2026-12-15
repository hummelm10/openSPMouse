# Onshape integration feasibility

Onshape is a later application candidate after Fusion, LCD applets, MitCad,
and SolidCraft. Its browser window cannot be identified by executable name
alone: Chrome or Edge may have several tabs from unrelated sites.

Onshape [documents support for 3Dconnexion devices](https://cad.onshape.com/help/Content/Plans/my_account_preferences.htm),
but this project's independent six-axis path is not established. The public
[element-tab extension messages](https://onshape-public.github.io/docs/app-dev/messages/element-tab/)
include a way to request camera properties; the reviewed messages do not
document a setter for continuous live viewport motion. Onshape's
[documented keyboard and mouse navigation](https://cad.onshape.com/help/Content/View/view_navigation_and_the_view_cube.htm)
could support a basic fallback, subject to a live quality check. It should not
be presented as verified simultaneous six-axis navigation.

## Architecture to reserve during the LCD applet work

- Keep LCD applet selection independent of the foreground profile. A Picture
  Viewer or Clock page may be visible while motion and buttons still route to
  the current CAD target.
- Represent the foreground target with a process path and optional verified
  web origin, browser tab identity, and application context. The current
  `ProfileDocument.ForExecutable`, `MainWindow.UpdateForegroundProfile`, and
  `IntegrationManager.SetActiveProcess` use only the executable path; a later
  versioned profile matcher can add site rules without treating every Chrome
  or Edge tab as Onshape.
- A later browser extension can identify the active `cad.onshape.com` tab using
  [narrow host permission](https://developer.chrome.com/docs/extensions/reference/api/tabs)
  and send its identity to OpenSPMouse through the browser's
  [native messaging host](https://developer.chrome.com/docs/extensions/develop/concepts/native-messaging).
  Validate the extension identity and site origin before applying an Onshape
  profile. Do not add a general browser-history or page-content collector.

No Onshape adapter, extension, or profile is required during the current app
sequence. Before building one, test whether the device can use Onshape's
supported 3Dconnexion path without legacy software or whether another
documented input path is available. Then test button and LCD contexts, cap
motion quality, tab focus, and disconnects in Chrome and Edge. Review the
[applicable Onshape terms](https://www.onshape.com/en/legal/terms-of-use)
before public distribution of an integration.
