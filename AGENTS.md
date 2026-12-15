# UI and UX Rules

These rules apply to `Program.cs` and every current or future screen and visual component in `UI/`.

## DevExpress only

- Never create or inherit standard WinForms visual controls such as `Button`, `TextBox`, `DataGridView`, `Panel`, `ComboBox`, or `Form`. Use `XtraForm`, `SimpleButton`, `TextEdit`, `GridControl` with `GridView`, `PanelControl`, `LookUpEdit` or `ComboBoxEdit`, and `XtraTabControl` instead.
- Use `GlassCardPanel` for elevated translucent cards and `PanelControl` or DevExpress `LayoutControl` for containers. Full-page views must use docked or resize-aware responsive layouts; do not position complete hero/card compositions with fixed coordinates that drift when the window is resized.
- Call `UiTheme.Apply` for every form and dynamically built page after creating its controls. Use `UiTheme.SetSvgIcon` with SVGs from `DevExpress.Images` for icons instead of raster files or text glyphs.
- Do not add `TableLayoutPanel` or `FlowLayoutPanel`; use DevExpress containers and resize-aware layout logic.
- Keep file dialogs and WinForms infrastructure APIs only when a DevExpress visual equivalent is not appropriate; do not use their visual controls to build screens.
- Do not add NuGet or npm packages for UI work. The project already uses `.NET 10 Windows Forms`, `DevExpress.Win 25.2.3`, and the DevExpress image resources.

## Startup and rendering

- Before `ApplicationConfiguration.Initialize()` in `Program.Main`, call `WindowsFormsSettings.ForceDirectXPaint()` and set `UserLookAndFeel.Default.SetSkinStyle("WXI")` (or the approved `"Basic"` skin when WXI has a verified compatibility issue).
- Keep the vector skin enabled globally. Avoid legacy 3D borders and do not override global LookAndFeel without a documented reason.
- Use vector icons from `DevExpress.Images`, loaded as `SvgImage` through `ImageResourceCache`. Do not add blurry raster icons or unicode glyphs as substitute icons.

## Layout and typography

- Follow an 8-point spacing grid. Every UI `Padding` and `Margin` value must be a multiple of 8, such as `8`, `16`, or `24` (zero is allowed).
- Preserve the concert palette: page canvas `#090C1B`, primary accent `#BF306F`, and secondary accent `#5946A1`.
- Use `Segoe UI`: `26pt Bold` for full-page hero headlines, `18pt Bold` for page/card headings, and `10pt Regular` for body copy. Secondary labels and footnotes use `9pt Regular` in a muted gray/lavender with readable contrast.
- Use generous whitespace and consistent alignment. Prefer docked/responsive layouts over fragile fixed coordinates; retain a suitable minimum form size where a responsive layout is not practical.
- Keep modal windows, buttons, editors, cards, and borders visually consistent with the concert theme.
- Route user-facing confirmation and message dialogs through `KonserMesajKutusu`; use `KonserGirdiKutusu` for short text prompts. Purpose-built multi-field dialogs may remain dedicated themed `XtraForm` components.

## Grid styling

- Configure `GridControl` through `GridView`: use readable row heights, hide cluttered vertical lines and the indicator column, and use alternating rows or a clear hot-tracked row highlight.
- Keep selection, focus, and edit states easy to distinguish against the active skin.

## Change safety

- UI-only refactors must not alter `Business/` or `DataAccess/` behavior unless the request explicitly requires it.
- Do not remove existing workflows while changing layout or theme. Build the app and run the regression checks after UI changes.
