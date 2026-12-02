# Holmium IDE

The IDE provides a Visual Studio-inspired workspace with a menu bar, toolbar,
scrollable Toolbox, form designer, and a Properties inspector. Designer and
`Main.hmf` source are separate document tabs. Controls can be added from the
Toolbox or dragged onto the form; selected control properties apply as they are
edited, without an Apply action.

The designer exposes shared identity, geometry, visibility, and tooltip fields,
plus editable type-specific settings such as list contents, columns and rows,
tab names, image paths and sizing, colors, ranges, and checked or selected
values. List values use semicolons; table rows use semicolons and cells use
commas. These delimiters are intentionally simple and are not escaped.

## Project files and runtime

- `Main.hdf` stores the form and control definitions. HDF version 3 includes a
  property map for control-specific settings. Versions 1 and 2 remain readable.
- `Main.hmf` contains user-edited H# source.
- `Manifest.ini` contains application metadata such as its display name and
  icon identifier.
- The Run action opens an in-memory preview. Installing package directories
  under `/bin` and launching them from the taskbar is not implemented yet.

The H# interpreter is deliberately constrained and safe; it does not compile
or evaluate arbitrary C#. `Main.hmf` must begin with `using Holmium;`, followed
by top-level `void ButtonName_Click()` handlers. A handler can show a message,
read or set the `Text` property on Buttons, Labels, and TextBoxes, append or
clear ListBox items, and use local `string` variables with `+` concatenation.
The IDE's H# Guide tab contains runnable examples and the current syntax
reference. Conditions, loops, and arbitrary .NET access are not supported.
Keep the parser explicit and validate control names, types, and members before
running a preview.

## Standard library and system APIs

- `Holmium` is the canonical standard-library namespace for H# applications;
  generated source must explicitly include `using Holmium;`.
- Expose operating-system capabilities through documented, typed APIs.
  Applications should use an API rather than scrape internal files or depend
  on implementation details.
- Prefer APIs for common services such as date/time, filesystem operations,
  notifications, windows and controls, and authorization.
- APIs must report errors explicitly and enforce permissions at the service
  boundary. The IDE should expose the same mediated APIs to H# applications.
- The current kernel runs applications in-process. Polkit gates cooperating
  Holmium services; it is not a process sandbox and cannot isolate arbitrary
  in-kernel code.
