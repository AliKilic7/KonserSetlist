# Concert Management Desktop App — Codex Project Rules

## Project discovery
- Before changing code, identify the actual language, desktop framework, entry points, database layer, test runner, and export libraries from the repository. Do not assume a stack.
- Read only the files needed for the current task. Prefer targeted search over dumping entire directories or large files.
- Treat the existing implementation and tests as the source of truth. Do not invent features or architecture that are not present.

## Product invariants
- A ticket serial number must not be able to cast more than the permitted vote(s) for a concert. Determine the actual intended voting rule from the code/docs; if unclear, ask before changing it.
- Votes must be scoped to the correct concert and eligible songs.
- Setlist ranking must respect the concert's configured song limit and define deterministic tie-breaking.
- Artist edits and finalization must be explicit, traceable, and must not silently overwrite vote data.
- PDF/Excel exports must reflect the finalized or explicitly selected list and handle Turkish characters correctly.
- AI stage-order suggestions are advisory. Never silently replace a setlist or override artist decisions.
- Preserve the current single-computer desktop architecture. Do not introduce cloud services, servers, accounts, sync, or multi-user networking unless explicitly requested.

## UI and UX Rules (`Program.cs` & `UI/`)

### Own controls only
- The app has no third-party UI library. All controls live in `UI/Kontroller/` (namespace `KonserSetlist.UI`) and are drawn by our own code. Do not add DevExpress or any other UI package back.
- In screen code (`UI/` outside `UI/Kontroller/`) never create or inherit standard WinForms visual controls such as `Button`, `TextBox`, `DataGridView`, `Panel`, `ComboBox`, or `Form`. Use `KonserForm`, `SimpleButton`, `TextEdit`, `MemoEdit`, `GridControl` with `GridView`, `PanelControl`, `LookUpEdit` or `ComboBoxEdit`, `DateEdit`, `SpinEdit`, `CheckEdit`, `KaydirmaControl`, and `SekmeControl` instead. Only `UI/Kontroller/` may build on raw WinForms classes.
- Missing behavior belongs in the shared control, not in a one-off workaround on a screen. Cover it in `tests/KontrolDenetimleri.cs`.
- Use `GlassCardPanel` for elevated translucent cards and `PanelControl` for containers. Full-page views must use docked or resize-aware responsive layouts; do not position complete hero/card compositions with fixed coordinates that drift when the window is resized.
- Call `UiTheme.Apply` for every form and dynamically built page after creating its controls. Use `UiTheme.SetSvgIcon` with SVGs from `UI/Kontroller/Simgeler/` for icons instead of raster files or text glyphs. Add a missing icon as our own simple SVG drawing; do not copy icons from commercial sets.
- Do not add `TableLayoutPanel` or `FlowLayoutPanel`; use our containers and resize-aware layout logic.
- Keep file dialogs and WinForms infrastructure APIs only where we have no control of our own; do not use their visual controls to build screens.
- Do not add NuGet or npm packages for UI work. Allowed packages are `PDFsharp` (pinned to 6.2.4, an MIT release; 6.5+ is AGPL/commercial, never upgrade it) and `QRCoder` (MIT). List any new dependency in `UCUNCU-TARAF-LISANSLARI.txt`.
- Setlist PDF/Excel exports go through `TabloAktarimi`, other PDFs through `PdfYazici`, QR codes through `QrKodu`.

### Startup and rendering
- `Program.Main` calls `ApplicationConfiguration.Initialize()` (PerMonitorV2) and then applies the saved theme; colors come only from `UiTheme`/`Palet`.
- Draw text through `Cizim.Yaz`, not `TextRenderer` directly, so text has the same size in every control and at every DPI.
- Avoid legacy 3D borders. Keep icons vector (`SvgImage`); do not add blurry raster icons or unicode glyphs as substitute icons.

### Layout and typography
- Follow an 8-point spacing grid. Every UI `Padding` and `Margin` value must be a multiple of 8, such as `8`, `16`, or `24` (zero is allowed).
- Follow the user's latest Encore preview reference: warm cream canvas `#F8F3E9` with lighter cream cards `#FFFCF6` (Ali's 2026-12-16 preference; previously white), warm paper surfaces `#EFE7D8`, near-black text `#141414`, muted gray secondary labels, red accent/frames `#D7261E`, and fine warm borders `#E2D9C9`. Provide an app-wide light/dark choice; dark mode uses anthracite surfaces with the same red accent. Use compact corners, strong contrast, red selected states, image-led metadata cards where data supports them, countdown badges, and editorial section headings. Avoid leaving scannable content as an undifferentiated text block.
- Use Segoe UI with a clear weight hierarchy: large bold page titles, readable regular body text, and restrained muted secondary labels. Keep the editorial density and clear alignment of the Tracklist reference while fitting the desktop workflows.
- Use generous whitespace and consistent alignment. Prefer docked/responsive layouts over fragile fixed coordinates; retain a suitable minimum form size where a responsive layout is not practical.
- Keep modal windows, buttons, editors, cards, and borders visually consistent with the concert theme.
- Route user-facing confirmation and message dialogs through `KonserMesajKutusu`; use `KonserGirdiKutusu` for short text prompts. Purpose-built multi-field dialogs may remain dedicated themed `KonserForm` components.

### Grid styling
- Configure `GridControl` through `GridView`: use readable row heights, hide cluttered vertical lines and the indicator column, and use alternating rows or a clear hot-tracked row highlight.
- Keep selection, focus, and edit states easy to distinguish in both themes.

## Change safety
- Make the smallest complete change. Avoid unrelated refactors, dependency upgrades, formatting churn, or new abstractions.
- UI-only refactors must not alter `Business/` or `DataAccess/` behavior unless the request explicitly requires it.
- Do not remove existing workflows while changing layout or theme.
- Preserve existing user data. Before schema changes, inspect current schema and migration/initialization behavior; explain backup and migration implications.
- Use parameterized SQL. Keep related database writes in transactions and handle rollback/error paths.
- Never delete, reset, overwrite, or bulk-migrate real user data without explicit approval.
- Never expose secrets, API keys, ticket serials, or personal data in logs, tests, screenshots, or generated reports.
- Do not add real credentials to source files. Use the project's existing secure configuration pattern.
- Do not weaken validation, authorization, constraints, or tests to make a feature pass.

## Tests and validation
- Discover the existing test/build/lint commands; do not assume commands or install tools without need.
- Run the narrowest relevant tests first, then broader tests when practical.
- Build the app and run regression checks after UI or logic changes.
- If tests cannot run, state exactly why and what remains unverified.
- Add or update tests for changed behavior, especially duplicate voting, invalid ticket serials, concert boundaries, setlist limits, tie-breaking, finalization, and export edge cases.
- Do not claim success without observed test/build output.

## Agent delegation and token discipline
- Use built-in `explorer` for codebase mapping and `worker` for implementation when useful.
- Use `security-reviewer`, `database-reviewer`, and `qa-reviewer` only when the task touches their domains or before a meaningful release.
- Spawn at most two subagents concurrently. Prefer read-only, independent investigations.
- Do not spawn agents for trivial edits, simple questions, or tasks the main agent can complete faster.
- Do not have multiple agents edit the same files. Review agents must not edit files.
- Ask subagents for concise findings (maximum 8 bullets), with file paths and symbol names; no full-file dumps.
- Main agent owns implementation, integration, final verification, and user-facing summary.

## Required response format for code changes
1. What changed.
2. Files changed.
3. Tests run and results.
4. Risks / assumptions / unverified items.
Keep the summary concise.
