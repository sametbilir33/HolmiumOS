# AI Contribution Rules

These rules apply to AI-assisted changes in HolmiumOS. Read the relevant
implementation and reuse the repository's existing patterns before editing.
Keep changes focused, preserve unrelated work, and report limitations
explicitly.

## Adding or changing a GUI control

1. **Use the shared control model.** Concrete controls derive from
   `HolmiumOS.GUI.Controls.Control`. Follow the existing constructor convention
   (`x`, `y`, `width`, `height`) and keep window-child coordinates local to the
   client area. Containers and tab pages should keep child coordinates local
   to their parent.
2. **Implement rendering and input consistently.** Draw through
   `Draw(Canvas)`. Respect `Visible`, and use the shared `ControlVisuals`
   helpers for text, colors, rounded geometry, and anti-aliasing. Reuse a
   drawing cache when it avoids repeated work, and invalidate or rebuild it
   whenever any cached input changes.
3. **Keep interaction explicit.** Use the existing `Click`, `ClickAt`, and
   `UpdateInput` patterns as appropriate. Preserve focus, hover, and pressed
   behavior, and expose interactions through callbacks or typed APIs rather
   than coupling controls to a particular application.
4. **Keep configuration validated.** Validate dimensions, enum names, ranges,
   and resource paths before applying configurable values. Surface invalid
   input with a useful message.
5. **Update the Showcase.** Add a focused example when a control or its
   interaction is new, so behavior can be inspected through the existing
   Showcase app.

## System and application boundaries

- Use the filesystem and authorization services so path resolution and
  permission checks remain at the service boundary. Do not treat Polkit as a
  process sandbox; current apps run in-process.
- Preserve compatibility with the repository's Cosmos and AOT environment.
  Avoid reflection-driven discovery or runtime features that require dynamic
  code generation unless the project explicitly adopts them.

## Documentation and verification

- Update directly related documentation, including the root README for
  user-visible capabilities.
- Add focused tests for new behavior when the repository has a suitable test
  surface. Run the smallest relevant checks when requested and available.
- Respect the user's build preference. If the user says they will build or test
  locally, do not run build or test commands; report only the non-build checks
  actually performed.
