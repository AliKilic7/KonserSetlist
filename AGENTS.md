# UI and UX Rules

These rules apply to `Program.cs` and every current or future screen and visual component in `UI/`.

## DevExpress only

- Never create or inherit standard WinForms visual controls such as `Button`, `TextBox`, `DataGridView`, `Panel`, `ComboBox`, or `Form`. Use `XtraForm`, `SimpleButton`, `TextEdit`, `GridControl` with `GridView`, `PanelControl`, `LookUpEdit` or `ComboBoxEdit`, and `XtraTabControl` instead.
- Use DevExpress `LayoutControl` or well-structured `PanelControl` containers with `Dock` and `Anchor` for layouts. Do not add `TableLayoutPanel` or `FlowLayoutPanel`.
- Keep file dialogs and WinForms infrastructure APIs only when a DevExpress visual equivalent is not appropriate; do not use their visual controls to build screens.
- Do not add NuGet or npm packages for UI work. The project already uses `.NET 10 Windows Forms`, `DevExpress.Win 25.2.3`, and the DevExpress image resources.

## Startup and rendering

- Before `ApplicationConfiguration.Initialize()` in `Program.Main`, call `WindowsFormsSettings.ForceDirectXPaint()` and set `UserLookAndFeel.Default.SetSkinStyle("WXI")` (or the approved `"Basic"` skin when WXI has a verified compatibility issue).
- Keep the vector skin enabled globally. Avoid legacy 3D borders and do not override global LookAndFeel without a documented reason.
- Use vector icons from `DevExpress.Images`, loaded as `SvgImage` through `ImageResourceCache`. Do not add blurry raster icons or unicode glyphs as substitute icons.

## Layout and typography

- Follow an 8-point spacing grid. Every UI `Padding` and `Margin` value must be a multiple of 8, such as `8`, `16`, or `24` (zero is allowed).
- Use `Segoe UI`. Use `18pt Bold` for page titles and `10pt Regular` for body copy. Secondary labels must use a muted gray/lavender color with readable contrast.
- Use generous whitespace and consistent alignment. Prefer docked/responsive layouts over fragile fixed coordinates; retain a suitable minimum form size where a responsive layout is not practical.
- Keep modal windows, buttons, editors, cards, and borders visually consistent with the concert theme.

## Grid styling

- Configure `GridControl` through `GridView`: use readable row heights, hide cluttered vertical lines and the indicator column, and use alternating rows or a clear hot-tracked row highlight.
- Keep selection, focus, and edit states easy to distinguish against the active skin.

## Change safety

- UI-only refactors must not alter `Business/` or `DataAccess/` behavior unless the request explicitly requires it.
- Do not remove existing workflows while changing layout or theme. Build the app and run the regression checks after UI changes.
