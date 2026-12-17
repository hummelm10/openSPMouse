# Onshape mouse-motion experiment

This is a source-only, opt-in usability experiment for Onshape's [documented
Windows mouse controls](https://cad.onshape.com/help/Content/View/view_navigation_and_the_view_cube.htm):
right drag rotates, middle drag pans, and wheel zooms. It reuses OpenSPMouse's
own Raw Input parser and exact focused-tab signal. It does not use Onshape's
internal local-service protocol, modify the Onshape page, or ship in an
installer. The default run only logs planned gestures; it sends no mouse input.

This is **not true six-axis navigation**. The mouse has one pointer, so pan and
rotation cannot occur simultaneously. The cap's physical `Ry` roll axis has no
continuous documented mouse equivalent and is ignored. A live test must decide
whether the remaining five axes are usable. Nothing here closes the Onshape
release gate.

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

Live injection is deliberately disabled unless `--inject` is supplied and the
operator presses Enter at the console. Coordinate the test, use a disposable
**Part Studio only**, save other work, and hover the pointer over the model
viewport during the three-second countdown after Enter. The low-level human
input guard is installed after that countdown, so focusing Chrome for the test
does not immediately trip it. The default armed interval is 45 seconds; the
maximum is 60. Press
**Esc** or **Ctrl+C** to stop. On normal exit it attempts to release any
injected mouse button. Focus or tab-signal loss, stale device input, or moving
the regular mouse also releases a drag. After human mouse or tab-switch input,
the cap must be at rest and the browser signal must settle before another drag
can start. The diagnostic log prints `READY` when the target, pointer, and
resting cap permit motion. This reduces wrong-tab risk but still needs a live check. The
run does not change profile settings. It cannot identify the manual Assembly or
Drawing profile context, so keep the test in a disposable Part Studio.

```powershell
dotnet run --project .\OnshapeMotionExperiment.csproj -- --inject --seconds=45
```

The `config.example.json` file shows initial axis directions, rates, and the
default Onshape mouse preset. Use `--config=path` to test a copy with adjusted
signs or speeds. Other Onshape mouse-control presets may require different
button choices. `--inject` should only be used in a coordinated local test;
it is not an end-user feature.

Every run writes a small diagnostic file at
`%LOCALAPPDATA%\OpenSPMouse\diagnostics\onshape-motion-last-run.log`. It records
only gate states and counts: verified browser target, pointer/human-input block,
stale cap input, rest-to-rearm, drag starts, moves, wheel events, physical mouse
movement/click/wheel, browser-switch key presses, and the injected-event flag.
It never
records URLs, document identifiers, page titles, cursor coordinates, or raw HID
reports. The file is replaced on each run.
