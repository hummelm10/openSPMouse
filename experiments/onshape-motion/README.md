# Onshape mouse-motion experiment

This is a source-only usability experiment for Onshape's [documented
Windows mouse controls](https://cad.onshape.com/help/Content/View/view_navigation_and_the_view_cube.htm):
right drag rotates, middle drag pans, and wheel zooms. It reuses OpenSPMouse's
own Raw Input parser and exact focused-tab signal. It does not use Onshape's
internal local-service protocol, modify the Onshape page, or ship in an
installer. It only logs planned gestures; live mouse injection is disabled in
source following an unsuccessful physical test.

This is **not true six-axis navigation**. The mouse has one pointer, so pan and
rotation cannot occur simultaneously. The cap's physical `Ry` roll axis has no
continuous documented mouse equivalent and is ignored. A live test must decide
whether the remaining five axes are usable. A Windows 11 live check found
inconsistent model movement, real-pointer drift, and an apparent click. Nothing
here closes the Onshape release gate.

Build from `experiments/onshape-motion`:

```powershell
dotnet build .\OnshapeMotionExperiment.csproj -c Release
dotnet test .\tests\OnshapeMotionExperiment.Tests.csproj -c Release
```

The experiment reads the same v2 browser signal as the development app. Run
only one v2 pipe listener at a time; the browser extension and registered
native host from `../onshape-browser/` are prerequisites. An installed older
preview may continue to run, but do not run this alongside a source desktop
build that uses the v2 pipe. The exact focused Onshape document must be verified
on every tick from a signal no older than 2.2 seconds. Reload the unpacked
extension after source changes before any live test. Tab-event delivery cannot
be instantaneous, so the experiment also yields to physical mouse and
tab-switching input and waits for the signal to settle. Other browser tabs and
windows get no planned mouse events.

Dry run, 20 seconds:

```powershell
dotnet run --project .\OnshapeMotionExperiment.csproj -- --seconds=20
```

`--inject` now exits with a refusal and sends no mouse input. The live test
showed why this approach needs redesign: synthetic relative moves move the
ordinary system pointer, so it drifts across the browser. The engine starts a
right- or middle-button drag after as little as one pixel of planned motion;
releasing it at cap rest may be interpreted as a click if that movement never
crosses the browser or Windows drag threshold. That is a plausible explanation
for the apparent click, not a confirmed Onshape internal behavior. The mouse
also cannot express physical roll or simultaneous pan and rotation. Do not
re-enable injection in a release or use this prototype as Onshape navigation.

The `config.example.json` file shows initial axis directions, rates, and the
default Onshape mouse preset. Use `--config=path` to test a copy with adjusted
signs or speeds. Other Onshape mouse-control presets may require different
button choices. These settings affect dry-run planning only while injection is
disabled.

Every run writes a small diagnostic file at
`%LOCALAPPDATA%\OpenSPMouse\diagnostics\onshape-motion-last-run.log`. It records
only gate states and counts: verified browser target, pointer/human-input block,
stale cap input, rest-to-rearm, drag starts, moves, wheel events, physical mouse
movement/click/wheel, browser-switch key presses, and the injected-event flag.
It never
records URLs, document identifiers, page titles, cursor coordinates, or raw HID
reports. The file is replaced on each run.
