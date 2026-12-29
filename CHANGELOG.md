# Changelog

All notable changes to FormWind are documented in this file. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses [Semantic Versioning](CONTRIBUTING.md#versioning).

## [Unreleased]

## [0.2.1] - 2026-12-29

### Added

- Design tokens in `tw.config.json`: `borderRadius`, `fontSize`, `spacing` and `boxShadow` (Tailwind's theme keys) define
  named values for `rounded-card`, `text-body`, `p-gutter`, `shadow-card` …; `DEFAULT` sets the bare `rounded` / `shadow`
  and a built-in name (`md`) replaces that value. Shadows are CSS `box-shadow` lists with horizontal offsets and
  `#RRGGBBAA` / `rgb()` / `oklch()` colors. In code: `TwTheme.SetRadius`, `SetFontSize`, `SetSpacing`, `SetShadow` and the
  `TryGet…` readers; `TwShadowSize.Custom`.
- `formwind-convert --tokens tokens.json [--config tw.config.json] [--write]` imports W3C design tokens (Figma Variables
  exporters, Tokens Studio): colors, radii, font sizes, spacing and shadows, with aliases and inherited `$type`; tokens
  that fit no section are listed. Theme colors may be written as `rgb(r g b / a)`.
- Classes: per-corner radius `rounded-{t,r,b,l,tl,tr,br,bl}-*` (TwButton, TwPanel, decorated native controls),
  `border-dashed` / `border-dotted` / `border-solid`, `opacity-*` (class colors mixed toward the parent's background, so
  native controls fade too), `shadow-[…]` (CSS box-shadow), and on TwButton and TwHeading `uppercase` / `lowercase` /
  `capitalize` / `normal-case` and `tracking-*` / `tracking-[0.08em]`. `TwStyle` gains `RadiusTopLeft` …, `BorderStyle`,
  `Opacity`, `LetterSpacing` and `TextTransform`. FW004 accepts the new arbitrary values.
- Variants `first:`, `last:`, `odd:`, `even:` (place in the parent's `Controls` order, reapplied when siblings are added,
  removed or moved) and `open:` (ComboBox, TwSelect, TwDatePicker, TwPeriodPicker drop-down open); `TwState.First`,
  `Last`, `Odd`, `Even`, `Open`, `Positions`.
- FW005 analyzer: a part prefix (`menu:`, `label:` …) given to a control that does not draw that part.

- `TwAutoTheme.RescaleFontForms` / `TailwindProvider.RescaleFontForms`: `AutoScaleMode.Font` forms are rescaled to their
  font classes again, as before 0.2.0 (window sizes as in 0.1.x).
- `TailwindProvider.PreserveFontSize` / `TwAutoTheme.PreserveFontSize` (default `true`): with `PreserveLayout`, `false`
  lets `text-sm` / `text-[12px]` apply while bounds and spacing stay. `SetClasses(control, classes, applyLayout: true)`
  applies one control's size and spacing classes although `PreserveLayout` is on (controls built in code).
- `TwPopover`: `DropDown` is public; `CornerRadius` (default: the content `TwPanel`'s, so a rounded card no longer sits in a
  square gray window); `ShowArrow` / `ArrowSize` point at the anchor; `UpdatePosition()`, also called when the content
  grows while open. The window's background is the content's color.
- `TwConfirmPopover`: title, message and Cancel / confirm next to a control (`Confirmed`, `Cancelled`, `Danger`; Enter
  confirms, Esc cancels).
- `TwInfoTip.Trigger` (`HoverAndClick`, `Click`), `ShowArrow` and `IconStyle` (`Outline`, `Filled`).
- `TwDialogOptions.TitlePlacement` (`Body`, `Caption`, `Both`).
- `TwCaptionButtons`: `MinimizeEnabled`, `MaximizeEnabled`, `DotGlyphs` (`OnHover`, `Always`, `Never`), `DotBorderColor`,
  `InactiveDotColor` and tool tips (`ShowToolTips`, texts `TwTexts.Minimize` / `Maximize` / `Restore`).
- `TwButton`: `PaintContent` event (after the background, before the text; `Handled` skips the text), `IsHovered`,
  `IsPressed`, `SurroundColor` (the color outside the corners), `ClipCorners` (corners cut out of the window),
  `EdgePixelOffset` (`PixelOffsetMode.Default` for the soft half-pixel GDI+ edge) and `TextFlags` (extra
  `TextFormatFlags`, e.g. `NoPadding`).
- `TwSelect` data binding with the ComboBox names: `DataSource`, `DisplayMember`, `ValueMember`, `SelectedValue`,
  `SelectedValueChanged`, plus `SelectedDataItem` and `IndexOfValue`.
- `TwTabStrip.SetTabDot` / `SetTabBadge` (a status dot and a faint count per tab) and `BadgeForeColor`.
- `TwNumberBox.ButtonLayout = TwNumberBoxLayout.Stepper` ("− 12 +") and `Format` (`"0.0 'mm'"`).
- `TwStepDots`: step dots for a wizard or carousel.
- `TwIcons.RegisterSvg` (an SVG icon for every theme, also replacing a font icon), `TwIcons.Weight` and `TwIcons.Scale`;
  a `ruler` icon.
- `TwNativeCorners.SetBorderColor(form, color)`: Windows 11's window border color (`DWMWA_BORDER_COLOR`).
- `TwChip.ClassHeight` is public (read only), as documented.
- `TwTimeline`: `TwTimelineEvent.Lane` and `Lanes` draw each group of events on its own row over one time axis (↑/↓ move
  between lanes); `ShowIntervals` and `IntervalFormat` write the time between consecutive events, joining narrow ones.
- `TwHeatmap`: `IsDimmed` fades cells to bring out the others; `ShowRowTotals`, `ShowColumnTotals`, `GetRowTotal` and
  `GetColumnTotal`.
- `TwTextBlock`: several wrapped paragraphs (heading, body, muted) drawn by one control.
- `TwChip.KeepDotWhenChecked`: a checked chip keeps its colored dot instead of the check mark.
- `TwSheet.Show` opens a form that is not modal as a sheet; `TwSheetOptions.IncludeModeless` does it for `Show(owner)`
  calls of an attached owner.
- `TwMotionOptions.MaxCaptureMs`: after a capture that took longer, the next five cross-fades go without a picture.
- `TwTabStrip.AllowNoSelection`: `SelectedIndex = -1` leaves no tab selected.
- `TwAutoTheme.Exclude(form)` / `Include(form)`: state whether a form is styled automatically.
- `TwGrid.GetSelectionColor` / `GetSelectionForeColor` for a grid that paints cells itself.
- `TwDpi.Factor`, `TwDpi.Scale(pixels)` and `TwDpi.Changed` (raised when `Simulate` starts or ends).
- Showcase: `--gallery` shows the controls with their classes in the light and dark theme.

### Changed

- `opacity-*`, `tracking-*`, `uppercase` and the other classes above were unknown before and are now applied (golden
  parse file updated: `disabled:opacity-50`). Variants apply in an explicit order that keeps the old one and puts the new
  `first:` / `last:` / `odd:` / `even:` / `open:` right after `dark:`.
- **Breaking:** `TwDialog` shows its title once, above the message; the window's title bar stays empty. Set
  `TitlePlacement = TwDialogTitle.Both` for the 0.2.0 look or `Caption` for the `MessageBox` one.
- Theme color names may have hyphens between parts that each have a letter (`crit-tx`, `ui-card`); digits were allowed
  already (`tx3`). A part of digits only stays the shade.
- Shadows, rings and frames on a parent that is not double-buffered are blended with GDI, which does not read the window
  back: a page of 25 shadowed cards repaints in about 13 ms instead of 56 ms. `TwDiagnostics.ShadowParentReadbacks` now
  counts only the blends that still go through GDI+.
- `TwAutoTheme` leaves a form out only when a `TailwindProvider` of its own is in use, not for a field of that type. A form
  that gives its classes as late as `Shown` should call `TwAutoTheme.Exclude`.
- `FormWind.xml` describes only public and protected members (about 640 internal ones are left out).
- `TwDialog.Show` and `Prompt` can be called from any thread, like `MessageBox.Show`: they run on the owner's UI thread,
  or on an STA thread of their own when no owner is given.
- `TwChipStrip` keeps the `Margin` set on a child that is not a `TwChip` (a "Tags:" label): added to `Gap` beside it and
  moving it within the row. Chips still only use `Gap`.
- A `TwPopover` whose anchor is on no screen (a form parked outside the screens) opens next to the anchor instead of
  being pulled to the corner of the nearest screen. `Opening` sees the new anchor in `Anchor`.
- `TwInfoTip` keeps the card's own font (`Card.Font`, `text-*` classes) and padding (`Card.Padding`, `p-*`), and measures
  the card with them.

### Fixed

- A hover anchor the pointer reached while another drop-down was open (a `TwSelect` list, a context menu) did not open its
  card until the mouse moved again; it now starts its delay when the drop-down closes.
- `h-*` on a single-line `TwTextBox` was lost when the font or padding changed, and the text was not centered in a taller
  box.
- An `AutoSize` `TwTabStrip` ignored `MinimumSize` and `MaximumSize` in its preferred size.
- An open `TwSheet` moved off screen when its owner was minimized.
- `TwCaptionButtons` with `BackColor = Transparent` painted a box of the parent's color over a gradient title bar.
- `TwOffscreen.Render` with `ExpandToOwned` made a huge picture when an owned window was far from the parked form.

### Documentation

- README: "Which one for what?" (needs and the control or method for them) and "Known pitfalls".

## [0.2.0] - 2026-11-30

### Added

- `frame-inside` draws a native text box's border and corners in the box's own non-client area instead of on its parent
  around it, so a control laid over the box (a popup panel) no longer hides the frame. The frame takes room inside the box;
  an auto-sized single-line box grows by it. `frame-outside` is the default.
- `top:` part for MenuStrip / ToolStrip: the strip's own (top-level) items get their own colors (`top:hover:bg-*`,
  `top:hover:text-*`, `top:text-*`) while the items of the menus that open keep `item:`. `TwMenuStyle.TopItemHoverBack` /
  `TopItemHoverFore` report them.
- `TwToast.MaxTextWidth` / `MinTextWidth` (and per notification `TwToastForm.MaxTextWidth` / `MinTextWidth`): the width
  the message wraps at (280 px by default) and the narrowest a notification gets.
- `TwNativeCorners` is public: `Round(form)` / `Set(form, TwCornerPreference)` give a frameless window Windows 11's
  rounded corners without a P/Invoke of your own.
- `TwWindowChrome.KeepClientSize` (default `true`).
- `TwChipStrip.WheelMode`: `Always` (as before) or `ShiftOrHorizontal`, where the plain wheel goes on to the page and only
  Shift + wheel and the tilt wheel scroll the strip, so a strip in the middle of a long page does not catch the page's
  wheel. Shift + wheel and the tilt wheel now scroll the strip in both modes.
- `TwChipStrip.DragToScroll`: dragging the chips or the strip sideways scrolls it; past 4 px the chip under the press is
  not clicked, a shorter move still clicks it. An overflowing strip shows ↔ on its background.
- `TwGrid.SetCellLock(grid, (row, column) => …)` / `GetCellLock`: locks single cells like `SetRowLock` locks rows (plain
  text, the list does not open, editing is cancelled) while the rest of the row stays editable.
- `TwGrid.IsRowLocked(grid, row)` and `TwGrid.IsCellLocked(grid, row, column)`: the lock rule for a grid that draws some
  cells itself (`CellPainting`); `IsCellLocked` combines the row lock, the cell lock and `TwSelectColumn.LockedFor`.
- `TwAutoTheme.PreserveLayout`: every form styled from then on gets `TailwindProvider.PreserveLayout`.

### Changed

- The first release without a `-preview` suffix: the packages install without `--prerelease`. FormWind stays at 0.x,
  so minor versions may still contain breaking changes until 1.0 (see CONTRIBUTING.md#versioning).
- `TwAutoTheme.FormAttached` is raised before the form's automatic classes are applied (it was raised just after), so a
  handler can set `e.Provider.PreserveLayout` for one form. Classes given with `e.Provider.SetClasses` still win and
  `e.Provider.AutoStyle = false` still leaves the form out. A handler that sets control properties directly now sees the
  controls before they are styled.
- A `TwInfoTip` card (any card opened by `TwPopover.ShowOnHover`) closes at once when the pointer rests on another hover
  anchor, so the next card opens 300 ms after the pointer reached its icon instead of after about 600 ms.

- **Breaking:** `TwWindowChrome` keeps the form's `ClientSize` when it removes (or gives back) the title bar: the window
  gets smaller by the caption's height instead of the content growing by it (31 px at 100 %), and the form gets its
  `Resize`. Remove workarounds that shrink the window yourself (`AdjustWindowRectEx` in `Load`), or the window ends up
  31 px too short; `KeepClientSize = false` keeps the old behavior.
- **Breaking:** font classes on an `AutoScaleMode.Font` form (or UserControl) no longer make WinForms rescale it and its
  children to the new font at run time; the Designer's sizes stay, so layout classes do not have to be turned off for it.
  Windows sizes change (a 920 × 679 form can open at 791 × 633); code that relies on the old size (fixed `Location`,
  saved window sizes) needs a look. A DPI scaling still pending is kept. In the Designer the font is still given the
  WinForms way, with the trace warning. 0.2.1 adds `TwAutoTheme.RescaleFontForms` for the old behavior.
- **Upgrade note:** `AssemblyVersion` is now 0.2.0.0. In `packages.config` projects updated by hand, change
  `<Reference Include="FormWind, Version=0.1.10.0, …">` in the .csproj too (the NuGet client does it for you).

### Fixed

- A `DataGridView`'s `ColumnHeadersBorderStyle` and `RowHeadersVisible` set by the application after its classes were
  put back on every refresh (a theme change, focus leaving the grid); they are now kept like the frame and grid lines.
  `header:border-0` and `row-header:hidden` / `visible` still win.
- `TwWindowChrome`: a form that laid itself out in `Resize` opened empty, because removing the caption only grew the
  client area and raised no `Resize`.
- The wheel over a `TwChipStrip`'s background (between or beside the chips) scrolled the strip and the `AutoScroll` page
  around it. The wheel now moves the strip, or the page when the strip cannot move (at either end), the same way over a
  chip and over the strip; a chip at the strip's end no longer kept the wheel from the page.
- `TailwindProvider.PreserveLayout` left the padding and heights inside components (`btn`, `input`, the automatic classes
  of `AutoStyle`) in place; it now leaves out the layout classes after the components are opened.

## [0.1.10-preview.4] - 2026-11-26

### Added

- `TwGrid.SetRowLock(grid, row => …)` / `GetRowLock`: one check locks whole rows. In a locked row `TwTextColumn` and
  `TwSelectColumn` cells are drawn as plain text, the list does not open and editing any cell is cancelled (FormWind
  cancels `CellBeginEdit`), so the same rule no longer goes into both `LockedFor` and a `CellBeginEdit` handler.
- `TailwindProvider.PreserveLayout`: leaves out the classes that change a control's size or position (`w-*`, `h-*`,
  padding and margin, `flex`, `grid`, `gap-*`, font sizes such as `text-sm`, `leading-*`, also in parts like `row:h-10`),
  so the Designer's bounds stay while colors, borders, corners and fonts apply.
- `TwButton.WordWrap` (set by `whitespace-normal`, cleared by `whitespace-nowrap`) wraps the text instead of shortening it
  with "…"; a text with a line break (`\n`) is drawn on several lines either way.
- `TwChipStrip.ScrollFade`: a 20 px edge next to a shown ‹ › button where the chips fade into the strip's background,
  instead of a hard cut ("Durum: Muh›"). Clicks and the wheel there still reach the chip.

### Changed

- A `Label` with `rounded-*` (a pill or badge) is drawn with anti-aliased corners in its parent's color instead of being
  clipped with a jagged `Region`; a gradient is drawn on it too. Other standard controls still use a `Region`.
- `TwTheme.LoadIfExists` falls back to the theme FormWind's build embeds in the application when the file is missing, and
  writes a `Trace` warning when there is neither. The build adds the theme file as `Content` (was `None`), so ClickOnce
  publishes it.
- `TwChipStrip`'s ‹ › buttons are square in every `ChipAlignment`: with `Stretch` they were 32 px wide however tall the
  row was. A row taller than 48 px gets a 48 px square in its middle.

### Fixed

- A `DataGridView`'s `BorderStyle`, `CellBorderStyle` and `GridColor` set by the application after its classes were put
  back on every refresh (focus leaving the grid, a theme change); they are now kept as the grid's own values.
- A control whose state changed on a worker thread (`Enabled` set by a `BackgroundWorker`) was restyled on that thread,
  where its transition never ran: a button stayed in its disabled colors until hovered. The refresh now runs on the UI thread.
- A `ToolStripItem`'s `ForeColor` set in code (a green/red connection status in a `StatusStrip`) was replaced by the
  menu's text color; it now wins over the menu's color, and the item's own classes win over both.
- Font classes on a form or container with `AutoScaleMode.Font` make WinForms rescale it and its children; FormWind now
  writes a `Trace` warning the first time.
- (0.1.10-preview.3, not noted then) A `TwChip` in a `TwChipStrip` keeps its `h-*` height; it was laid out at its text
  height, so a size fixed by hand for preview.2 (`AutoSize = false`, `Size = (…, 26)`) can go.

## [0.1.10-preview.3] - 2026-11-19

### Added

- `TwSelectColumn.LockedFor`: rows whose cell is locked are drawn as plain text, the list does not open and typing does
  not choose (rows locked only in `CellBeginEdit` still showed the input box).
- `TwInfoTip.Footer`: a faint, smaller last line under the description ("Click for details").

### Changed

- `TwChipStrip`'s ‹ › buttons are square and as tall as the chip row (they were Windows' default 75×23 button) and follow
  `ChipAlignment`. A hidden button no longer takes room: a strip that overflows starts its first chip at the start edge,
  and a shown button is laid over the chips.

### Fixed

- An `AutoSize` `TwChipStrip` kept its old size when a chip's size changed after it was added (classes applied, a larger
  font), so it scrolled and showed › for chips that fit. The strip now asks its parent to lay it out again.
- A `TwChipStrip` scroll button removed or disposed by code that cleared `Controls` never came back; it is put back
  (a new one when disposed).
- A `TwInfoTip` card (any `TwPopover.ShowOnHover` anchor) did not open when the pointer moved onto it while another card,
  menu or popover was open: WinForms swallows the mouse moves meant for other windows then. When a popover closes, the
  hover anchor under the pointer now starts its delay.
- A `TwInfoTip` card opened a second time was sized without its title and description (they read as hidden inside the
  closed drop-down).
- (0.1.10-preview.2, not noted then) `TwRingChart` skips tiny or NaN ring sweeps; GDI+ `DrawArc` threw
  `OutOfMemoryException` for them.

### Documentation

- `TwChipStrip`: the scroll buttons are children too; walk `Chips`, not `Controls`, to rebuild the chips.
- `TwSelectColumn.Validate` / `TwTextColumn.Validate`: the look comes from `invalid:` classes, which a theme that
  redefines `input` must keep.
- `TwOffscreen`: use it rather than `DrawToBitmap` for overlapping controls (`DrawToBitmap` paints children in reverse
  z-order).

## [0.1.10-preview.2] - 2026-11-18

### Added

- `TwChipStrip.ChipAlignment` (`Start`, `Center`, `End`, `Stretch`) places the chips in the strip's height.
- `TwInfoTip.ClickOpensCard = false` makes a click and Enter raise `Click` only (to open a glossary page, say) and
  close an open card; hovering still shows the card and Space toggles it.

### Fixed

- An `AutoSize` `TwChipStrip` sized itself 0×0: it now prefers the width of its chips plus gaps, padding and border
  (scrolling past `MaximumSize`) and the height of the tallest chip. Hidden chips take no room.
- `TwChipStrip` counted its padding twice (the top one moved chips down, the bottom one twice up) and shrank chips
  taller than the strip; chips are now centered inside the padding and a tall chip is clipped, not shrunk.
- `TwSelectColumn` / `TwTextColumn` `Validate` ran only on rows the user had visited: a shared row's index matched the
  missing new row (`NewRowIndex = -1` with `AllowUserToAddRows = false`). Every drawn row is checked now, empty values
  (`DBNull`) as `null`.
- `TwSelectColumn` opened its list (click, Space, F4, Alt+↓) and typed into rows whose `CellBeginEdit` was canceled.
  It now raises `CellBeginEdit` first and stays closed when a handler cancels; `CellEndEdit` follows when the list closes.
- `TwSelectColumn.ItemsFor`, the select and text cells' errors and the grid's row error tooltip skip rows the grid keeps
  for a moment after `DataView.RowFilter` changes (one row more than the list), which made an `ItemsFor` reading the
  data row throw while painting.
- Font classes of a menu item (`SetClasses(ToolStripItem)`, `menu-header`) started from Segoe UI when the item was given
  classes before joining its menu; they now start from the menu's font and follow it when it changes.

### Documentation

- `TwTheme.SetColor`: the color name rule (`a-z`, `0-9`, no hyphen) and that names like `line` or `top` are colors.
- `TwSelectColumn`: lock rows with `CellBeginEdit`, not `ReadOnly` set in `DataBindingComplete`.

## [0.1.10-preview.1] - 2026-11-17

### Added

- `TwSelectColumn.ItemsFor` gives each row its own choices (dependent lists: the subcategories of the row's category);
  the list, typing to select and the shown text use them. `ItemsAt(row)` and `ItemOf(value, row)` return them.
- `TwSelectColumn.CommitOnSelect` commits a choice at once: the edit ends and the bound row ends its edit, so a
  `DataRow` is `Modified` without leaving the row.
- A grid select cell draws the pop-up look's arrow square from the column's `accent-*` / `arrow:bg-*` classes, as
  `TwSelect` does; `arrow:bg-transparent` keeps the plain chevron.
- `TailwindProvider.SetClasses(ToolStripItem, string)` gives single menu items classes over their menu's colors
  (`text-red-600 dark:text-red-400` for a destructive item, a `menu-header` component for a header label). The text
  color is resolved when the item is drawn, in its menu's dark and hover state, so it follows theme changes.
- `TwTheme.SetColor(name, light, dark)` defines a color with one value per mode: `bg-menu` means
  `bg-[light] dark:bg-[dark]`, with variants (`hover:bg-menu`) and opacity (`bg-menu/50`).
- `TwMotionOptions.Capture` (`TwTransitionCapture.Auto`, `Drawing`, `None`) chooses how `TwTransition.CrossFade` takes
  the picture of the old look: `Drawing` redraws it with `DrawToBitmap` without waiting for the screen, `None` fades the
  new look in from the background color. `TwTransitionEventArgs.CaptureSource` reports the choice.
- Public members tests had to reach by reflection: `TwSelect.MenuStyle` and `TwMenuStyle.Of(ToolStrip)` (the colors and
  item height a menu is drawn with), `TwSelectCell.OpenMenu`, `TwDiagnostics.FrameMessageId` (for `PeekMessage` range
  filters) and `TwDpi.Scale(Control, int)` for sizes set in code.
- `TwDiagnostics.ShadowParentBlends` and `ShadowParentReadbacks` count the shadow pictures blended onto parents and
  those blended onto a parent that is not double-buffered (where GDI+ reads the window back), so an application can see
  whether the off-screen shadow composition helps it.
- Built-in `menu-header` (small, semibold, muted) and `menu-danger` (danger text color in both modes) components for
  `SetClasses(ToolStripItem, ...)`; a theme can redefine them with `SetComponent`.
- `TwTextBatch` draws many texts with `TextRenderer` on one device context. Each `TextRenderer.DrawText(Graphics, ...)`
  call sets up a GDI context again, and on a bitmap's `Graphics` copies the bitmap in and out: about 120 µs a text
  instead of about 30 µs. `TwHeatmap` draws its cell values in a batch.
- `TwHeatmap.HighlightRows` (a band behind rows, as `HighlightColumns`) and `TwHeatmap.SetCalendar(start, values)`: one
  value per day as weekday rows and week columns with month labels, `GetDate(row, column)` and `GetCell(date)`.
- `TwPeriodPicker.SetShiftHours(shift, start, end)`: `GetShiftWindows()` returns the time windows of the period for the
  selected shift (one per day, night shifts past midnight) and `SelectCurrentShift()` selects the shift running now.
- `TwChipStrip`: a row of chips that scrolls sideways without a scroll bar (wheel, ← →, ‹ › at the hidden ends,
  `EnsureVisible`).
- `TwInfoTip`: an info icon that opens a definition card (`Title`, `Description`) on hover, click, Enter or Space, in
  the colors around it.
- `TwPlaceholder.Set(TextBox, text)`: a plain `TextBox` draws its hint in the `placeholder:text-*` color, as
  `TwTextBox` does. A `TextBox` styled with `input` is one window where a `TwTextBox` is two, so forms with many fields
  can use it without losing the colored hint.

### Performance

- Transitions take the picture of the old look from the window's own surface when the part is in the client area and
  holds only WinForms windows: no wait for the screen to be composed and no check of the windows above. On an
  1100 × 700 page a picture takes about 6 ms instead of about 30 ms, and a covered window is pictured from its content.
  `TwTransitionEventArgs.CaptureSource` reports `Window`.
- The picture window of transitions is kept, hidden, for its form's next transition instead of creating a layered
  window (handle, DWM attributes) for every page change.

### Behavior changes

- A `TwSelect` without classes draws a thin border and opens its menu in its own colors (a dark menu on a dark form);
  before, it had no border and its menu was white.
- A form that had a transition keeps one hidden picture window until it closes; it is listed in
  `Application.OpenForms`. Code that counts open forms should skip hidden windows.

### Documentation

- `TwDpi.Simulate` does not scale sizes set in code or in the designer (`Height = 30`), which `AutoScaleMode` scales on
  a real display; such sizes should be given as classes or with `TwDpi.Scale` to be checked under the simulation.

- `item:h-*` and `item:p*-*` also apply to `ContextMenuStrip` menus styled with FormWind, items added later included
  (0.1.9-preview.1 did not list them).
- The 0.1.9-preview.1 shadow speed-up applies to parents that are not double-buffered: on a double-buffered parent GDI+
  reads its memory buffer, which was already cheap, so pages of cards on double-buffered panels see no change.

## [0.1.9-preview.1] - 2026-11-15

### Added

- `item:h-*` and `item:py-*` / `item:px-*` set the height and padding of drop-down menu items: `TwSelect`, the "more"
  menus of `TwToolbar` and `TwTabStrip`, `TwFilterBar`, grid menus and the drop-down menus of styled strips. Before, a
  `TwSelect` item stayed 22 px whatever the classes.
- `arrow:bg-*` colors the arrow square of `TwSelect` separately from `accent-*`; `arrow:bg-transparent` leaves a plain
  chevron while the menu keeps the accent color.
- `TwDiagnostics.ShadowCacheBudgetBytes` and `TwDiagnostics.ClearShadowCache()` (the budget was a constant, clearing was
  internal) and `TwDiagnostics.IsFrameMessage(in Message)` for message filters and test drivers that wait for the
  application to go idle.

### Fixed

- The menu of a grid select cell (`TwSelectColumn`) ignored the column's `Classes` and opened in gray-800 in the dark
  theme; it is now built from the theme's `input` look with the column's classes, as a `TwSelect` menu is.
- A never-ending animation (skeleton pulse, indeterminate `TwProgress`, `animate-spin`) of a control scrolled out of its
  parents' visible area kept the frame clock running; it now leaves the clock (checked every 200 ms while it runs) and
  comes back when the control or one of its parents moves or is resized.

### Performance

- Shadows, rings and frames drawn on a parent are composed off screen and blended onto the parent once. GDI+ read the
  window back for every semi-transparent part it drew on a parent that is not double-buffered, which made a page of
  cards spend most of its painting time on shadows: switching a 60-control page with 15 shadowed cards takes about
  70 ms instead of 145 ms (painting 25 ms instead of 105 ms), and resizing it about 40 ms per step instead of 130 ms.
- The part of a shadow under its own control is not drawn (as in CSS, an outer shadow is not seen under its box).
- Pictures taken for transitions (`TwCapture.Take`) are premultiplied (`Format32bppPArgb`): the sliding pictures of
  `TwTransition.SlideIn` and `Resize` are drawn about three times faster on every frame.
- Truncated labels share one themed tooltip per UI thread and light/dark mode instead of opening a tooltip window each,
  and the tooltip text is set again only when it changes.

### Behavior changes

- `TwCapture.Take` returns `Format32bppPArgb` bitmaps (before: `Format32bppArgb`). Pixels read with `GetPixel` are the
  same; code that locks the bits expecting straight alpha should convert the bitmap first.
- The shadow of a control is no longer drawn under the control itself. It was hidden by the control's own background;
  a control with a transparent background now shows the parent through it, as in CSS.

## [0.1.8-preview.1] - 2026-11-12

### Added

- `TwDiagnostics` (experimental, `FW9001`): `ActiveFrameTimers` lists the frame timers running on the UI thread and the
  control each one animates, `IsAnimating` tells whether anything moves, `ShadowCache` gives the size, hits and misses of
  the shadow cache, and `TransitionCompleted` reports the steps of each `TwTransition.CrossFade` (capture source and time,
  cover, change, paint). Before, these could only be measured with reflection on internal members.
- `TwMotion.ReduceInRemoteSession` (default `true`): while `TwMotion.Enabled` follows Windows, animations are off in a
  remote desktop session, where every frame of a fade is sent over the network as a picture.

### Fixed

- A loading grid (`TwGrid.SetLoading`) or `TwDataList` whose loading ended while it was out of view (another page, scrolled
  away) kept its skeleton pulse running about 30 times a second forever, so the application never went idle. The pulse
  now stops when loading ends, and never-ending animations (skeleton pulse, `TwProgress` indeterminate, `animate-spin` /
  `animate-pulse`) leave the frame clock while their control is hidden and come back when it is shown.
- A cross-fade started while the previous one on the same host was still fading ends the previous one at once instead of
  fading two pictures over each other.

### Performance

- Shadows are drawn nine-slice: one small blurred picture per radius, blur and color is cut into corners, edges and middle
  instead of one blurred picture per control size. Resizing a window full of cards no longer adds a bitmap per step; the
  cache is limited to 8 MB and disposes the least recently used pictures. The result is pixel for pixel the same.
- Applying classes allocates about 30 % less per label (8.6 → 5.9 KB) and 15 % less per button: the read-only checks for
  disabled colors share one result among controls with the same classes.
- `TwChip` measures its text again only when the text or font changes (layout asks for its size many times).

### Behavior changes

- In a remote desktop session animations are off by default (`TwMotion.ReduceInRemoteSession`); `TwMotion.Enabled` or
  `TwMotion.Preference` set in code still wins.

## [0.1.7-preview.1] - 2026-11-10

### Added

- `TwChip` part classes: `icon:` (`icon:text-*`, `icon:w-*`), `dot:` (`dot:bg-*`, `dot:w-*`; a `dot:bg-*` class shows the
  dot without `DotColor`), `remove:` (`remove:text-*`, `remove:hover:text-*`, `remove:hover:bg-*`, `remove:w-*`) and
  `gap-*` between the parts. A `disabled:text-*` class is not dimmed again, and a `focus-visible:ring-*` class replaces the
  chip's own focus ring.
- `TwNumberBox` takes `arrow:text-*` and `arrow:w-*` for its ▲▼ (otherwise the text color and 75% of the font).
- `TwCardStrip` takes `gap-x-*` between cards and `gap-y-*` between the page buttons and the cards (8 px by default).
- `TwHeatmap.CellText` sets the tooltip title and value text of a cell (also read by screen readers) when the row and
  column labels alone do not say what the cell is; `TwHeatmap.ToolTipValueFormat` formats the value in the tooltip apart
  from `ValueFormat` (cells that hide zeros can still say 0 in the tooltip).

### Behavior changes

- `TwProgress` without `fill-*` / `accent-*` and `TwField` without hint or error colors take the theme's `surface-200`,
  `primary-600`, `surface-500` and `danger-600` instead of fixed Tailwind grays and blue, so they follow the preset.

## [0.1.6-preview.2] - 2026-11-07

### Added

- `TwDpi` is public: `TwDpi.Simulate(dpi)` makes FormWind draw as on a display with that DPI until the returned scope is
  disposed (class sizes and `text-*` fonts get the pixel sizes they would have there), so a machine at 100 % can check 125 %
  and 150 % together with `TwOffscreen.Render`. `TwDpi.DeviceDpi(control)`, `SystemDpi`, `FontScale(control)` and
  `SimulatedDpi` return the values FormWind scales with. Before, the only way was reflection on internal members.
- `TwHeading`: a two-line title (`Text`, muted `Subtitle` styled with `hint:`) whose lines end with an ellipsis; as a
  `TwToolbar` item with `TwToolbarOverflow.Shrink` it is a window title with a record count under it.
- `TwPageHeader`: a page title, a muted subtitle and the controls added to it on the right; when the window is too narrow the
  controls move under the title and wrap (`IsStacked`). New `page-header` component (`label:` title, `hint:` subtitle, `gap-*`),
  applied by `AutoStyle`.
- `TwCard`: the control form of the `card` component, with a `Title`, a muted `Description`, header controls
  (`Header.Controls`) and a body made of its other children; the header hides itself while empty. `AutoStyle` gives it `card`.
- `TwFormHost`: shows an existing `Form` as a page (`TopLevel = false`, borderless, filling the host). A form designed with
  `AutoScaleMode.None` is scaled to the DPI once (`ScaleDesignSize`), its title is offered as `Title` / `TitleChanged` and copied
  to `TitleTarget`, Enter / Esc press its `AcceptButton` / `CancelButton`, and `FormClosed` is raised when it closes itself.
- `TwPopover.ShowOnHover(anchor, delay)`, `StopHover`, `HoverCloseDelay` and `IsOpenFromHover`: a popover that opens when the
  pointer rests on an anchor, does not take the focus, and stays open while the pointer is over the anchor or the popover.
- `TwPanel.ScrollToFocused`: `false` keeps an `AutoScroll` page from jumping to a child focused with the mouse (a list or grid
  that is clicked); focus moved with the keyboard still scrolls.
- `TwPeriodPicker.DateStyle` (`TwPeriodDateStyle.Abbreviated`: "1 – 31 Eki 2026"), `DateFormat` and `FormatRange`; a
  `TwFilterKind.Period` chip follows a format change without raising `FiltersChanged`.
- Built-in icons `bookmark`, `bookmark-filled` and `factory`, drawn as SVG (the icon fonts have no glyph for them). A glyph
  registered with the same name wins. The FW003 analyzer knows them.
- `TwTabStrip.Overflow` (`TwTabOverflow`): `Scroll` makes a strip whose tabs do not fit scroll instead of moving tabs to the
  "more" menu. It has ‹ › buttons at the edges (they scroll, they do not change the selection), edges that fade where more
  tabs follow, and Shift+wheel or a tilt wheel (a plain wheel still scrolls the page). Tabs keep their order, and the selected
  tab is scrolled into view, animated. `ScrollAndMenu` adds a "more" button that lists every tab, with the selected one
  checked. `Menu` (the default) and `Clip` are the old behaviors. New members: `IsScrollable`, `ScrollOffset`,
  `MaxScrollOffset`, `ScrollTabIntoView`, `ScrollBackButtonBounds` / `ScrollForwardButtonBounds`, `GetVisibleTabBounds` and
  `MinimumScrollWidth`. Tabs scrolled out of view are offscreen for screen readers.
- `TwToolbar` narrows an `AutoSize` tab strip that scrolls (after the `Shrink` items), down to its `MinimumScrollWidth`, before
  it moves the strip to the "more" menu, and widens it again when there is room.
- A label whose text `AutoEllipsis` cuts short (`truncate`, the caption of a `TwSettingRow`) shows its full text in a themed
  `TwToolTip` that follows dark mode. It replaces WinForms' own light tooltip, and appears only while the text is actually cut.

### Fixed

- In dark mode a `Pills` or `Segmented` tab strip with the default `tabs` classes drew the active tab as white text on a white
  pill / segment, and the segmented track stayed light gray. Without `selected:bg-*` / `fill-*` classes they now take dark
  surface shades (`surface-700` for the active tab, `surface-800` for the track); classes given to the strip still win, and
  light mode is unchanged.
- Charts no longer report their opening animation as finished (and draw value labels) a frame before the last bar,
  ring or point reached its place.

### Changed

- `TwTabStrip.OverflowMenu` is hidden from the designer and maps onto `Overflow`: `false` turns `Menu` into `Clip` and
  `ScrollAndMenu` into `Scroll`. Existing code keeps working.

- **Breaking:** `TwSettingRow.EditorWidth` is 0 by default (the editor's own width), as the 0.1.6 notes described the
  behavior. Before, an editor that was not `AutoSize` was forced to 160 px unless 0 was given; set `EditorWidth = 160` to keep
  the old layout. Designer files that relied on the old default do not contain the property and change too.
- Documentation: migrating away from an application's own DPI factor (with an example), testing other scales with
  `TwDpi.Simulate`, a responsive stat grid (`grid grid-cols-2 lg:grid-cols-4`), card surfaces (`shadow-*`, `bg-white/70
  backdrop-blur-*`), and that `SortChanged` is an event of `TwDataList`, not of its header.
- A regression test covers registering fonts and loading the theme from static fields before `Main` calls
  `SetCompatibleTextRenderingDefault` (.NET Framework); it passes, so the startup error reported for earlier versions does not
  occur.

## [0.1.6-preview.1] - 2026-11-05

### Added

- `TwMotionOptions.Completed` runs code once, on the UI thread, when a transition or window motion has fully finished
  (`CrossFade`, `SlideIn`, `SlideOut`, `Resize`, `TwWindowMotion.SlideIn` and `FadeOut`): move a button to the toolbar after
  the sidebar collapsed. When nothing is animated (animations off, zero duration, nothing to take a picture of, a panel that
  is already in the asked state) it is called synchronously after the change is applied. There are no `Task`-returning
  overloads; complete a `TaskCompletionSource` from `Completed` to `await` a motion.
- `TwMotion.Timings.Scale` multiplies the duration and delay of every animation (default 1), like Android's animator
  duration scale: set 5 to watch transitions in slow motion, 0 to make every animation immediate.
- `TwTheme.Explain(classes)` describes what each class resolves to (`BackColor = #2563EB`, `[Hover] BackColor = #1D4ED8`),
  with unknown classes flagged and their suggestion, so `Parse(...).Resolve(...)` is no longer needed to see a value.
- `TwUnknownClassesEventArgs.Suggestions` holds the "did you mean" of each unknown class, and `ToString()` lists them.
- FW004 analyzer: warns about malformed arbitrary values (a missing or wrong unit such as `duration-[120]`, unbalanced
  brackets, a color that is not hex) in class strings given to `TailwindProvider.SetClasses`, `SetColumnClasses`,
  `SetRowClasses` and `Classes` properties.
- `TwListItem` row parts that remove the last owner-drawn lists: a clickable toggle icon (`ToggleIconName`, `ToggledIconName`,
  `IsToggled`, `ToggleColor`, `ToggleText`), an inline action button (`ActionText`, `ActionClasses`) and an inline progress bar
  with text (`ProgressValue`, `ProgressText`, `ProgressColor`). `TwListBox` raises `ItemToggle` and `ItemActionClick`
  (`TwListItemEventArgs`), flips and presses them from the keyboard (Space, Ctrl+Enter) and from code (`ToggleItem`,
  `PerformItemAction`), exposes the click areas (`GetToggleBounds`, `GetActionBounds`), shows hover and pressed looks, mirrors
  in right-to-left layouts and offers the parts to screen readers as child objects of the row (`TwTexts.Toggle` names an
  unnamed toggle).
- `TwTwoLineColumn` and `TwTwoLine`: a table cell with a bold title, a muted second line and an optional status dot, with an
  optional monospace title (`MonospaceTitle`) for record codes. The value is a `TwTwoLine`, or any value whose second line and dot
  come from the row's data object (`SubtitleMember`, `DotColorMember`, `ValueSelector`). The cell reports the height of two
  lines as its preferred height and `FitRowHeight()` sets the grid's rows to it; it follows selection colors, dark mode, DPI
  and right-to-left layouts, and shares its drawing with `TwListItem` rows.
- `TwGridTreeNode.Subtitle` and `TwGridTree.SubtitleSelector` give the tree column a bold name with a muted second line ("Line ·
  2 sub-groups"); rows with a second line get the height two lines need. `TwGridTree.GetSubtitle(node)` returns it.
- `TwBadgeColumn.Selector` (`Func<object?, TwBadge>`) chooses a badge's text and classes from the cell's value, so a "+12 %" chip
  colored by sign or a "new" chip no longer needs a hand-drawn cell. It wins over `Variants`; `TwBadge` is a small struct
  (`Text`, `Classes`) rather than a tuple, which is friendlier to .NET Framework callers and to the public API files. A `null`
  text keeps the cell's text and an empty text draws no badge.
- `TwDataList.Columns` (`TwDataListColumn`: `Text`, `Width`, `Weight`, `Alignment`, `Sortable`, `Key`), `ColumnGap`,
  `TwDataListDrawEventArgs.GetColumnBounds(column)` and `TwDataList.GetColumnBounds(column, index)` line up the parts of a row
  like a table. `TwDataList.CreateHeader()` returns a `TwDataListHeader` with the column names; a click, Enter or Space on a
  sortable name toggles `SortColumn` / `SortOrder` (▴ / ▾) and raises `SortChanged` (the list does not sort the data). The
  header is a tab stop (←/→, Home/End move between sortable columns) and its columns are accessible column headers that name
  their sort state. `TwTexts.SortBy`, `SortedAscending` and `SortedDescending` hold the screen reader texts.
- `TwFilterKind.Period`: a `TwFilterBar` filter whose value comes from a `TwPeriodPicker` panel opened under the chip
  ("Tarih: Son 90 gün"). `TwFilter.Period` is the picker (presets, shifts), `TwFilterBar.GetPeriod(key)` returns the days and
  `SetPeriod(key, start, end)` sets a custom range.
- `TwOffscreen.Render(form)` pictures a whole window for visual regression tests: a form that is not shown yet is opened
  off-screen, laid out and painted (motion off), and the content of the form and of every window it owns (`TwSheet`,
  `TwPopover`, dialogs) is composed with `Opacity`, `TransparencyKey` and `Region` applied. `Control.DrawToBitmap` misses
  the owned windows and the transparency. `TwOffscreenOptions` sets `IncludeOwned`, `ExpandToOwned`, `Background`,
  `DisableMotion` and `CloseWhenDone`.
- `TwCaptionButtons.ButtonStyle = TwCaptionButtonStyle.Dots` draws the minimize, maximize and close buttons as round yellow,
  green and red dots whose glyphs appear while the mouse is over them (`CloseDotColor`, `MinimizeDotColor`,
  `MaximizeDotColor`).
- `TwHeatmap.HighlightTextColor` sets the header text color of `HighlightColumns` (a red Sunday); `TwHeatmap.SelectionColor`
  sets the outline of the selected cell.
- `TwDialogKind.None` shows a dialog without an icon; `TwDialog.Prompt(owner, options)` follows `options.Kind`.
- Built-in icons `log-out` (`sign-out`), `sidebar`, `panel-right`, `wrench` (`tool`), `gauge` and `paperclip` (same glyph as
  `attach`). The FW003 analyzer knows them.

### Changed

- Documentation: `TwMotionOptions.IncludeMargin` is for panels whose gap comes from `Margin` (FlowLayout, TableLayout, manual
  layout); Dock layout ignores `Margin`. The README explains the wait before a `TwTransition.CrossFade` starts (the page's
  paint time) and `TwMotion.Prewarm`, that `text-[..px]` sizes are 96 DPI pixels (an application's own scale factor scales them
  twice), and that the FW003 analyzer only sees icon names given as literals (use `StyleError` / `TwIcons.IsKnown` for the rest).

### Fixed

- `TwTransition.Resize(panel, change)` works for a sidebar that `change` hides or shows: a panel that is hidden before or
  after the change is treated as a zero-thickness strip at its docked edge, so opening a hidden panel animates (it
  returned without animation) and closing one reveals its picture instead of only cross-fading. A width of 0 animates
  too.
- While a panel grows under `TwTransition.Resize`, the part of its place it has not covered yet fades its old content out
  instead of turning into the parent's background color at once (a white block that the sidebar then grew into). With
  `FadeRest = false` the background color stays, so moved text is still never seen twice.
- `Resize` covers the form's client area, not only the panel's parent: controls that `change` moves out of the parent (a
  row moved to the form) no longer show their new layout for a frame. The panel's subtree gets its window handles and is
  repainted before the "after" picture is taken, so newly shown or reparented children are in it.
- The picture that covers a transition (`TwFadeOut.Cover`) waits for the desktop window manager before it returns, so the
  change underneath cannot reach the screen first (a one-frame flash).
- `TwSettingRow.EditorWidth = 0` keeps the editor's own width (a `TwSelect` of 180 px stays 180) instead of the 160 px
  the row had laid it out with. The row remembers the width the application gave the editor.
- `TwToolbar` no longer subtracts its padding twice when it computes the room for its items (`DisplayRectangle` already
  excludes it), so a `Shrink` item is not shortened (an ellipsized title) while everything fits. A `Shrink` item whose
  `AutoSize` is off is measured by its content, so it grows back when there is room.
- `TwToolbar`'s overflow menu never shows an empty row: the text falls back to `AccessibleName`, then to the selected tab
  of a `TwTabStrip` inside the item, then to `TwTexts.More`. A `TwTabStrip` wrapped in a container becomes a submenu too.
- `TwChip` asks its parent layout for its preferred size again when it gets a parent, so an `h-*` class set before the chip
  is added applies.

### Behavior changes

- `TwToolbar` places its items at its padding, not at twice the padding, and gives them the full inner height; the
  preferred size no longer counts the padding twice.
- `TwTheme.SuggestClass` (and so the Debug output and `UnknownClasses` suggestions) fixes an arbitrary value with a missing
  or wrong unit: `duration-[120]` suggests `duration-[120ms]`, `w-[120]` suggests `w-[120px]`.
- `TwMotion.Timings.Reset()` also sets `Scale` back to 1.
- The documentation of `UnknownClasses` and `StyleError` now says which reports what: a class FormWind does not recognize
  (including `duration-[120]`) goes to `UnknownClasses`; `StyleError` is for errors while applying styles.
- The outline of the selected `TwHeatmap` cell is drawn in the control's text color by default instead of `accent-*`,
  which blended into a scale in the accent color. Set `SelectionColor` to bring a colored outline back.
- `TwDialog` takes the surface of the theme's `card` component when `TwDialog.LightBackColor` / `DarkBackColor` and
  `TwDialogOptions.BackColor` are not set, so dark dialogs follow the theme's palette instead of the bluish `gray-800`.
  Set `TwDialog.DarkBackColor` to keep the old color.

## [0.1.5-preview.1] - 2026-11-04

### Added

- `TwMotionOptions` gives one transition or window motion its own duration, curve (`Easing` or a `TwCubicBezier`
  `Curve`), slide distance and panel settings. `TwTransition.CrossFade`, `SlideIn`, `SlideOut`, `TwWindowMotion.SlideIn`
  and `FadeOut` take it, and `TwWindowMotion.Attach(window, edge, enter, exit)` gives the entrance and the exit their own
  (for example a spring entrance and an ease-in exit).
- `TwWindowMotion.Distance` sets how far windows slide (default 24 px); `TwMotionOptions.Distance` sets it for one call.
- `TwMotion.Timings.CrossFade`, `Slide`, `WindowIn` and `WindowOut` set the default durations of page cross-fades, panel
  slides and resizes, and window entrances and exits.
- `TwMotionOptions.IncludeMargin` slides the panel's `Margin` with it, so the gap beside an inspector comes and goes with
  the panel. `TwMotionOptions.FadeRest = false` puts the rest of the parent in its new layout at once instead of
  cross-fading it, so text that moves (grid columns) is never seen twice.
- `TwTransition.Resize(panel, size)` animates the width (or height) of a docked panel, such as a sidebar collapsing to
  icons, with one layout: the panel's picture opens or closes from its docked edge while the rest cross-fades.
  `Resize(panel, change)` applies a change that sets the size together with other changes (labels hidden in a collapsed
  sidebar) under the picture of the old look.
- `TwMotion.Prewarm(control)` creates the window handles of a control and all its children and lays them out while it is
  hidden, so a page built in the background opens about twice as fast the first time.
- `TwMotion.SetDoubleBuffered(control, value)` turns double buffering on for controls that do not expose it, such as a
  `DataGridView` without classes or a `ListView`.
- Packages carry their release notes: the section of this file for the version is the package's release notes.
- `TwHeatmap.SelectedIndex` (with `SelectedIndexChanged`; with `SelectOnClick` a click or Enter selects the cell), `HighlightColumns` (a faint band
  behind columns such as today), `CellSize` (fixed cells; `GetPreferredSize` shows them all) and `GetCellBounds(row, column)`
  for placing a popover next to a cell without reflection.
- `TwGridTree.SetTotal(column, nodes => …)` computes a parent row's value from its children (a ratio that does not add up),
  and `TwGridTree.GetValue(node, column)` returns a node's own or computed value.
- `TwStat.ValueScale` (size of the value relative to the font, default 2), `TwStat.Unit` (a small unit on the value's
  baseline, read with the value by screen readers) and `TwStat.ShowTrend`.
- `TwDialog.DarkBackColor`, `TwDialog.LightBackColor` and `TwDialogOptions.BackColor` give dialogs the application's own
  surface instead of `gray-800`; `TwDialogOptions.OkText` names the positive button ("Save");
  `TwDialog.Prompt(owner, options)` asks for text with every option (`OkText`, `InputMaxLength`, `InputLabel`).
- `TwIcons.IsKnown(name)`. An unknown icon name on a styled `TwIcon`, `TwButton` or `TwChip` is reported through
  `TailwindProvider.StyleError`, and the new FW003 analyzer warns about an unknown literal assigned to `IconName`.
- `TwTextColumn` and `TwSelectColumn`: editable grid columns for data-entry tables. Cells are drawn as input boxes with a
  placeholder, a red border when `Validate` reports an error and a focus ring; only the focused cell hosts a real editor
  (`EditOnFocus` opens it when the cell is reached), and a select cell opens its list on click, Space, F4 or Alt+↓.
- `TwSheet` opens a form as a frameless sheet inside its owner with the owner dimmed (`TwSheetOptions.FullScreen` fills
  it); `TwSheet.Attach(owner)` turns the owner's existing `ShowDialog(owner)` calls into sheets without code changes.
- `TwWindowChrome` removes a form's title bar while keeping dragging from empty surfaces, double-click to maximize, Aero
  Snap and resizing; `TwCaptionButtons` draws minimize / maximize / close.
- `TwFilterBar`: applied filters as chips with an "Add filter" menu; select, text and fixed filters; `LoadValues` sets
  values without raising `FiltersChanged`.
- `TwCommandPalette`: a Ctrl+K palette with grouped, accent-insensitive filtering, ↑/↓/Enter/Esc and "Search … in" rows
  (`AddSearch`, `QueryCommands`).
- `TwPeriodPicker`: presets, a custom range picked on a calendar and an optional shift segment, in a popover.
- `TwCardStrip`: a paged horizontal strip of cards with ‹ › buttons, a "1 / 3" indicator and a minimum card width.
- `TwChartKind.StackedBar100`: horizontal bars split into each row's shares of 100%.
- `TwHeatmap.CreateLegend()` returns the legend as its own control (`TwHeatmapLegend`).
- `TwListBox.BeginUpdate()` / `EndUpdate()` defer re-measuring and repainting while many items change.
- `TwCapture.Take(control)` and `TwFadeOut` are public: a picture of a control, and a fading cover over a change.
- The `chip` component has `transition-colors duration-200`, so checking a filter chip fades its colors.
- `TwTexts` has texts for the new components (`Previous`, `Next`, `AddFilter`, `CommandPlaceholder`, `NoResults`,
  `SearchIn`, `Today`, `Yesterday`, `LastDays`, `ThisMonth`, `LastMonth`, `ThisYear`, `CustomRange`, `AllShifts`, `Apply`).

### Fixed

- `TwSettingRow` no longer squeezes an `AutoSize` editor below its preferred width (a tab strip moved its last tab to the
  overflow menu; an auto-sized panel of a status text and a button was cut), and follows it when it grows.
- `TwSettingRow` keeps the font and color that the application gives `CaptionLabel`, `DescriptionLabel` or `UnitLabel`
  (classes or properties) when the theme changes; they used to be replaced by the row's.
- Setting `TwSettingRow.EditorWidth` to its current value no longer lays the row out again, so setting it from the
  editor's `Layout` or `SizeChanged` no longer loops.
- `TwGrid.SetTree` builds its rows from `RowTemplate`, so they keep the row height of the classes (`row:h-*`, `table`)
  instead of the 22 px default.
- `TwToolbar`: a `Shrink` item no longer collapses to a letter while other items could move to the "more" menu: it
  shrinks to a readable width (96 px or its `MinimumSize`) first, then items move to the menu, and only then it gets
  narrower. Its width is measured again when its text or font changes (classes applied after the first layout).
- `TwChip` with an `h-*` class reports that height as its preferred size, so a `FlowLayoutPanel` no longer shrinks it.
- `TwSettingRow` inside a container with its own horizontal padding (a `card p-4`) no longer indents its text a second
  time; `h-*` is the row's minimum height with the content centered; an editor without its own font gets the container's
  font instead of the row's `text-sm`, so it matches the other inputs of the form.
- .NET Framework: FormWind initializes WinForms' DPI scaling itself before reading the DPI, so `text-[px]` and spacing are
  right on the first form of a per-monitor DPI aware application.

### Behavior changes

- `TwWindowMotion.Attach` slides the window in every time it is shown, also when it is shown again after `Hide()` or after
  `ShowDialog` returned (it used to slide only the first time). A hidden attached window is kept transparent until it
  slides in again.
- `TwWindowMotion.SlideIn` on a window that is not on screen yet (created but not shown, or being shown in `Load` or
  `VisibleChanged`) makes it transparent and slides it in once it is shown, instead of doing nothing.
- The default durations of `TwTransition` and `TwWindowMotion` come from `TwMotion.Timings` (same values as before:
  250 ms, window exit 180 ms).
- Flex and grid layout move a container's children together in one `DeferWindowPos` batch instead of one `SetBounds`
  per child, so relayout of a page with many controls is faster (a busy page in the samples: about 47 ms to 38 ms). The
  children get the same bounds as before, but their `LocationChanged`, `SizeChanged` and own layout now run after the
  container has computed all of its children, not between them. Controls that constrain their own size (`TextBox`,
  `ComboBox`, an `AutoSize` `Label` stretched wider than its text, controls with `MinimumSize` or `MaximumSize`) and
  controls without a handle are still placed with `SetBounds`.

## [0.1.4-preview.1] - 2026-10-26

### Added

- `TwTransition.SlideIn(panel, edge)` and `SlideOut(panel, edge)` show or hide a side panel sliding from its edge. The
  layout is done once: a picture of the panel slides into its place while the rest of the parent cross-fades to its new
  layout, so a grid beside the panel is not relaid out and torn every frame.
- `TwWindowMotion`: `Attach(window, edge)` makes a window (a sheet, a side window) slide in from an edge each time it is
  shown and its last picture fade out toward that edge each time it closes; `SlideIn` and `FadeOut` do it once. The
  window closes at once. `TwEdge` names the edge.
- `TwMotion.AfterPaintAsync(control)` completes once the control has painted what was pending, also while another
  control keeps repainting (where `Application.Idle` never comes).
- `TwMotion.Timings` sets the built-in durations no `duration-*` class reaches: chart opening, change and stagger, stat
  counting, popup opening and closing, attention pulse, dialog and toast fades. `Reset()` restores the defaults.
- `TwMotion.Preference` (`TwMotionPreference.System`, `On`, `Off`) gives the animation setting as one value an application
  can store with its own settings.
- `TwToast.Inset` keeps space free at the owner's edges, for example below a toolbar.
- `TwButton.RunBusyAsync(work)` runs the work with the button busy and makes it usable again when the work ends or fails.
- `TwDataList.IsLoading` (also `TwListBox`) fills the list with pulsing skeleton rows and ignores input while data loads.
- `TwStat.DefaultAnimateValue` turns value counting off (or on) for every stat that does not set `AnimateValue`.

### Behavior changes

These change how existing code behaves without changing the API, so they do not show in an API comparison.

- All animations run on one frame clock per UI thread that no longer depends on `WM_TIMER`. A control that keeps
  repainting (a chart opening, pulsing skeleton rows) used to stop every other animation, such as a page transition.
  Code that waited for `Application.Idle` or a `WM_TIMER` to know an animation had moved on should use
  `TwMotion.AfterPaintAsync`.
- `TwTransition.CrossFade` takes the picture of the old look from the screen after the pending paints are done (from the
  desktop window manager when the part is covered or off screen) instead of `DrawToBitmap`, which redrew the page (40–80
  ms), drew overlapping controls in the wrong order, doubled text in nested scrolled panels and drew a removed title bar
  back. The fade starts only after the new look is painted, so it is seen whole however long the change takes. Anything
  above the part on screen (a notification of the same window) is in the picture too.
- A `DataGridView` with classes is double buffered, so it is no longer painted row by row while data arrives.

### Changed

- A form's picture leaves out the invisible resize borders Windows 10 and 11 count in its bounds.
- The fade-out of closing dialogs and popovers no longer copies the wrong part of the screen in a DPI-unaware application
  on a scaled display (or a system-aware one on several monitors): the screen is read in physical pixels there and scaled
  to the window's size.
- Pictures that close or fade (dialogs, popovers, transitions) no longer play Windows' own window animation, which could
  leave them on screen for a moment after closing.

## [0.1.3-preview.1] - 2026-10-25

### Added

- `ease-linear`, `ease-in`, `ease-out` and `ease-in-out` pick the curve of a transition, and `delay-*` (`delay-75` …
  `delay-1000`, `delay-[40ms]`) waits before it starts. The default stays ease-out with no delay.
- `transition-shadow` animates only the shadow and ring. `transition-colors` now also animates the border color, and
  `transition` (`transition-all`) also fades the ring in and out (`ring-0 focus:ring-2 transition`).
- `motion-safe:` and `motion-reduce:` variants apply while animations are on or off (`TwMotion.Enabled`), for example
  `animate-spin motion-reduce:animate-none`. Controls that use them are reapplied when the setting changes.
- `animate-spin` turns a `TwIcon` (one turn per second, for loading indicators) and `animate-pulse` fades a `TwIcon` or
  the background of a `TwPanel` (skeleton placeholders). `animate-none` stops them. They stand still when animations
  are off.
- The `TwSwitch` knob, the `TwTabStrip` indicator and the `TwDataList` row hover follow `duration-*`, `delay-*` and
  `ease-*` on the control; `transition-none` makes them immediate.
- `TwDialog` and `TwPopover` fade in when they open and fade out when they close (150 ms). The window closes at once
  (`DialogResult`, `IsOpen` and `Closed` are not delayed); its last picture fades out in a click-through window.
- A new `TwProgress.Value` slides the fill to its place (300 ms; `duration-*`, `ease-*`, `transition-none`).
- `TwStat` counts a new value up from the previous one, or from zero when it first appears (800 ms), keeping the text's
  form (`₺12.400`, `98,4%`); `AnimateValue = false` turns it off. Only a value with a single number is counted.
- `TwChart`, `TwRingChart`, `TwHeatmap`, `TwTimeline` and `TwSparkline` open the first time they are shown with data
  (600 ms per item, 35 ms apart, the delays adding up to 400 ms at most): bars grow from the baseline, lines and areas
  draw from left to right, rings fill from zero, heatmap cells fade in diagonally and timeline dots pop up with a spring
  while the joining line extends. `AnimateOnShow = false` turns it off and `AnimateIn()` plays it again, for example
  after loading new data.
- After a chart was shown, a data change moves the bars, points, ring fills, cell shades and dots on screen to the new
  data in 350 ms instead of redrawing at once; calls that clear and re-add, such as `SetData`, start from what is on
  screen too. `AnimateChanges = false` turns it off. A sparkline with a different number of values is drawn at once.
- `TwPanel.Expanded` (`Expand()`, `Collapse()`, `ExpandedChanged`) slides the panel's height to zero and hides it, or
  shows it and slides it back to its height (its preferred height when `AutoSize`), in 200 ms (`duration-*`, `ease-*`).
  The children keep their places meanwhile.
- `TwTween` is public: progress of a value over time with a curve and a delay, for custom controls; it finishes
  immediately when animations are off. `TwMotion` adds `Changed`, `FollowSystem()`, `CanAnimate`, `Ease`, `Lerp` and
  `Blend`.
- `TwEasing.Spring`: a damped spring that goes about 10% past the target and settles back. `TwCubicBezier` is a custom
  curve like CSS `cubic-bezier(x1, y1, x2, y2)`, for `TwTween.Start` and `TwAnimator.Animate`. `TwMotion.Blend` and
  color transitions clamp colors when a curve overshoots.
- `TwMotion.Durations` gives standard durations: `Xs` 120, `S` 180, `M` 250 and `L` 450 ms, or 1 ms each when
  animations are off.
- `TwAnimator` is public and animates a number of a control: `Animate(control, name, from, to, durationMs, set)`, with
  overloads for the curve, a delay and a `completed` callback, and `Cancel` / `IsAnimating`. A new animation with the
  same name replaces the running one; when the control cannot animate the end value is set at once.
- `TwToast.Position` (`TwToastPosition`: the four corners and the top and bottom centers), `TwToast.MaxVisible` (1 =
  each notification replaces the previous) and `TwToast.EnterEasing`. Notifications slide in from their edge while they
  fade in, a success notification draws its check mark, and `TwToastForm.Subtitle` adds a muted line under the message.
- `TwButton.IsBusy` draws a spinner before the text and ignores clicks, Enter, Space and `PerformClick` (no `Click`, no
  `DialogResult`); screen readers get the busy state.
- `TwPopover` and the menus FormWind draws grow from 95% and fade in from the side they open from (140 ms) and fade out
  when they close (120 ms; the popover used to fade in and out in 150 ms).
- A focus ring that appears for keyboard focus closes in from 6 px outside onto the control (180 ms).
- `TwGrid.SetLoading(grid, loading, TwLoadingStyle)` and `TwGrid.SetLoadingStyle`: `TwLoadingStyle.Shimmer` sweeps a
  light band across the skeleton rows instead of the pulse.
- `TwTransition.CrossFade(host, change)` applies a change (a page switch, a theme change) under a picture of the old
  look that fades away (250 ms, or a given duration).
- `TwAttention.Pulse(control, count)` and `TwChip.Pulse(count)` send rings out from a control to draw attention to it.
- Tree rows with columns in a DataGridView: `TwGrid.SetTree(grid, treeColumn, roots)` (or data objects with a children
  selector) shows hierarchical rows indented under their parent with an expand arrow in the tree column. ←/→ in the
  tree column, `+`/`−`/`*`, a click on the arrow or a double-click expand and collapse; header clicks sort within each
  parent; `TwGridTree.SetTotal` shows the children's sum, average, count, minimum or maximum in parent rows, and a
  `TwGridFooter` counts only the rows without children.
- `TwChip`: a pill with a text, an optional icon or status dot and an optional ✕ (`Removable`, `RemoveClick`, also
  Delete/Backspace); `Clickable` and `Checkable` (a filter chip styled with `checked:`). The theme has the `chip`,
  `chip-primary`, `chip-success`, `chip-warning` and `chip-danger` components, and AutoStyle maps `TwChip` to `chip`.
- `TwListItem`: `TwListBox` draws these items with a built-in row template (a status dot, an icon or a small score
  ring, a title and a muted line, a value and a badge styled by classes on the right); two-line rows get taller on their
  own and screen readers read every part.
- `TwToolbar`: a responsive toolbar whose items that do not fit move to a "more" (…) menu that runs them (buttons are
  clicked, check boxes toggled, tab strips and selects become submenus), with per-item alignment, priority and
  overflow mode; a `Shrink` item (a title) gets narrower first.
- `TwSettingRow`: a System Settings style row with a label, a description, the editor and a unit; stacked rows draw
  dividers between them and narrow rows put the editor under the text (`setting` component, `label:` and `hint:` parts).
- `TwDialog.Prompt` and `TwDialogOptions.ShowInput` (`InputText`, `InputLabel`, `InputPlaceholder`, `InputRequired`,
  `InputMaxLength`, `InputValidator`) ask for a line of text; OK validates it and keeps the dialog open with the error
  under the box.
- `TwChartKind.HorizontalBar`: horizontal bar charts with one row per category, the full label on the left, the value
  axis along the bottom and values at the bar ends; side by side or stacked, with vertical reference lines.
- `TwTabStrip.OverflowMenu` (on by default): tabs that do not fit go to a "more" button at the end whose menu selects
  them (↓ opens it, `menu:`/`item:` classes); the selected tab stays visible. `TwTabStrip.UseMnemonic` (on by
  default, as on a Label) and Alt shortcuts for tabs.
- `TwHeatmap.EmptyCells` (`Low`, `Solid`, `Hatched`, `None`), `EmptyCellColor` and `EmptyCellText`: missing values can
  be drawn as flat or hatched gray, named ("No production") in the tooltip and for screen readers, and keyed in the
  legend.
- `TwStat.ShortValue` and `TwStat.ValueFit`: a value that does not fit switches to its short form and then gets
  smaller, down to the title's size.
- `backdrop-blur-sm` … `backdrop-blur-3xl` (`TwPanel.BackdropBlur`): a frosted `TwPanel` that blurs what the parent
  paints behind it, under a translucent `bg-*/NN`.
- `TwTexts.Remove` and `TwTexts.More` (screen reader names of the chip's ✕ and the "more" buttons).

### Changed

- A `TwPanel` with a translucent background (`bg-white/70`) shows the parent's painting (a gradient or an image)
  through. Before, it was blended over the parent's background color only.
- `TwStat` shrinks a value that does not fit instead of cutting it with "…" (`ValueFit = Ellipsis` restores that).
- A `TwRingChart` as small as an icon keeps a ring at least 3 px thick and shrinks its center text to fit.
- The `tabs` component colors the overflow menu (`menu:bg-* menu:border-*`, with `dark:` variants).
- `transition-colors` no longer animates shadows, as in Tailwind; use `transition` (or `transition-shadow`) for them.
- `TwToast` fades in and out in 150 ms whatever the frame rate. Before, each frame added a fixed step, so on a busy UI
  thread the fade took longer.
- `TwMotion.Enabled` notices when the Windows "Show animations" setting changes while the application runs.
- README: "Setup on .NET Framework" under DPI: the DPI-unaware, system-aware and PerMonitorV2 options, why
  PerMonitorV2 needs both the manifest and App.config, why App.config must not declare the section in `configSections`,
  and how to move an application with its own DPI factor (`Px()`-style helpers) to DPI-aware without scaling twice.

### Fixed

- `TwTabStrip` no longer clips the tabs that do not fit (they go to the overflow menu), and screen readers read tab
  names without the `&` shortcut marker.
- `transition`, `TwSwitch`, `TwToast` and indeterminate `TwProgress` follow `TwMotion.Enabled` (Windows' "Show
  animations" setting). Before, they animated even when animations were off. Now color and shadow transitions and the
  switch knob change immediately, toasts appear and close without fading, and the indeterminate progress segment
  stands still in the middle of the track.
- The `net472` project of the `formwind-app` template comes with an App.config that sets `DpiAwareness` to
  `PerMonitorV2`. Before, PerMonitorV2 came only from the manifest, which leaves WinForms' per-monitor support off: a
  form moved to a screen with another scale kept the layout and fonts of the old DPI.

## [0.1.2-preview.1] - 2026-10-21

### Added

- `TwTheme.SuggestClass` returns the closest recognized class for an unknown one, variant prefixes included
  (`hovr:bg-blu-600` → `hover:bg-blue-600`). The Debug output for unknown classes, the class editor and the smart tag
  show the suggestions.
- `formwind-mcp` (`FormWind.Mcp` dotnet tool): an MCP server for coding agents with the tools `validate_classes`,
  `explain_classes`, `list_components`, `list_vocabulary` and `render` (light and dark PNGs per state), and `llms.txt`
  and the presets as resources. Read-only; runs no application code.
- `TwPopover`: a panel that opens next to a control and closes on a click outside or Esc. It shows any control as
  `Content` on the `Placement` side of the anchor (or of an area of it, such as a grid cell), flips to the opposite side
  and stays inside the screen when it does not fit, focuses the content and returns the focus to the anchor
  (`RestoreFocus`). `Toggle` does not reopen a popover that the same click on the anchor just closed.
- `website/llms.txt`: a summary of the classes, components, variants and rules for coding agents, served at the site
  root and checked against the parser by tests.

### Changed

- `TwDatePicker` opens its calendar in a `TwPopover`: it flips above the field near the bottom of the screen, follows
  right-to-left layout, and a click on the calendar icon while the calendar is open closes it instead of reopening it.

## [0.1.1-preview.1] - 2026-10-20

### Added

- `TwAutoTheme.Install` styles an existing application with one call in `Program.Main`: every form that opens gets a
  provider with `AutoStyle` (`DarkMode`, `FollowWindowsTheme`, `Filter`, `FormAttached`, `GetProvider`); forms that
  already have a provider are left to it.
- `text-*` sizes follow Windows' text size setting (Accessibility → Text size), like `rem` sizes in a browser
  (`TwFonts.RespectTextScale`, on by default).
- Standard `DateTimePicker` is painted dark on a dark background (edit area, buttons and drop-down calendar) and gets the
  `select` component from `AutoStyle`; `NumericUpDown`/`DomainUpDown` get `input`.
- A dark `DropDownList` `ComboBox` without border classes is painted with a 1 px border instead of staying light.
- Keyboard focus rectangles are drawn on FormWind's tab strip and `DropDownList` box while Windows shows focus cues.
- `formwind-convert <folder> --audit [--report file.md]`: a read-only scan before migrating that lists code to check by
  hand (colors set in code, list item colors, owner-drawn controls, fixed-size buttons with images, `SetWindowTheme`,
  RTF).
- `build/FormWind.targets` copies the theme file to the output and publish folders (`FormWindCopyTheme`) and turns on
  binding redirects for old-style .NET Framework projects, which failed at startup without them.
- Harness: `FORMWIND_MENU` opens forms through the application's own menu items, `FORMWIND_DPI` (`-Dpi`) moves styled
  forms to another DPI, `FORMWIND_SELFTEST_DELAY` waits before the first capture; applications that already use FormWind
  keep their own provider and are audited instead of restyled.
- FormWind can be used by an application's plugin (e.g. KeePass): on .NET Framework, dependencies that the host has no
  binding redirects for are loaded from FormWind's folder (see "Plugins and shared processes" in the README).

- `AutoStyle` leaves controls whose background was copied from their parent (typical of application theme engines) to
  follow the parent's new background (`FollowParentBackColor`, on by default); `TailwindProvider.InheritCopiedBackColors`
  does the same for classes assigned in code.
- `PropertyGrid`, standard `TabControl`/`TabPage` and `ProgressBar` are styled (`properties`, `tab-control`, `tab-page`
  and `range` components, also mapped by `AutoStyle`).
- `TailwindProvider.GetColors` and `GetCurrentColors` resolve class colors for code that paints controls itself.
- `TwContrastIssue.Cause` (`TwContrastCause.KeptBackground`) explains low contrast caused by an application background
  kept under a class text color.
- Harness: `TIMER STARVATION` and `UI BLOCKED` log lines; `FORMWIND_EXIT_AFTER` runs on a background thread.
- `LinkLabel` links take `accent-*` (`link-label` component, mapped by `AutoStyle`); the contrast audit checks them.
- Dark mode darkens ListView column and group headers.
- Harness: runs on every UI thread of applications with several; `Install` can be called at the start of `Main`;
  the application's error dialog details are logged.

### Changed

- `transition` no longer animates the first application of classes; theme, state and class changes still animate.
- Disabled `TextBox` and `MaskedTextBox` keep the classes' colors (Windows follows their background while disabled);
  only `RichTextBox` falls back to Windows' disabled look.
- `DarkToolTips` darkens only the tooltips of forms the provider styles; it was thread-wide, so a plugin also darkened
  the host's tooltips.
- In High Contrast, Windows draws tab strips, progress bars, title bars, tooltips, link colors and native themes again.
- Invalid theme files throw `FormatException` (the cause is in `InnerException`) instead of `JsonException` or
  `InvalidOperationException`.

### Fixed

- The design-time preview no longer writes its values (flat style, `UseVisualStyleBackColor`, link colors, grid cell
  styles and fonts) to Designer.cs, and turning the preview off restores the controls.
- Standard buttons with a background class keep a border in High Contrast (they looked like plain text).
- With visual styles off, the dark ListView header text is left alone (it was light text on the classic light header).
- Colors the application resets to their default (`ResetBackColor`) go back to the classes.
- Disabled `GroupBox` captions, `ListView`s and editable `ComboBox`es are drawn in readable colors in dark mode.
- RTF text without a color table in `RichTextBox` takes the class text color instead of black.
- ListView and TreeView keep the dark theme when the application sets its own (`SetWindowTheme`); ListView header cells
  left to Windows in owner-drawn lists get the text color.
- PropertyGrid expand glyphs are visible on dark category rows.
- DataGridView: columns with the application's own background keep a readable text color; row errors are shown when
  row headers are hidden; the contrast audit no longer treats FormWind's own grid handlers as owner drawing.
- Button padding leaves room for an image beside the text and for docked `AutoSize` buttons.
- `AutoStyle` follows copied backgrounds when the container got its classes first.
- Very large arbitrary values (`w-[99999999999px]`) and `text-[0px]` are ignored instead of throwing.
- Destroyed native tooltip windows are forgotten, so a reused handle is themed again.
- Adding many controls one by one with `AutoStyle` no longer slows down quadratically.

- Disabled standard `Label` text is redrawn in a readable color when the classes set the text color.
- Disabled standard `CheckBox` and `RadioButton` text is redrawn in a readable color when the classes set the text
  color (it was nearly invisible in dark mode).
- The contrast audit checks the target color of disabled flat buttons during a transition (false reports).

## [0.1.0-preview.1] - 2026-10-17

First public preview.

### Added

- **Utility classes for WinForms** through `TailwindProvider`: colors with opacity, typography and font weights, spacing,
  sizes, borders and corners, shadows and rings, gradients, cursors, visibility.
- **Variants:** `hover:`, `focus:`, `focus-visible:`, `active:`, `disabled:`, `checked:`, `invalid:`, `group-hover:`,
  `dark:`, responsive `sm:` … `2xl:`, `rtl:`/`ltr:` and `forced-colors:`, and their combinations.
- **Layout:** flex and grid on `TwPanel` (gap, justify, align, wrap, basis, grow/shrink, `col-span`, `row-span`, `grid-rows`),
  mirrored for right-to-left.
- **Themes:** JSON theme file (`tw.config.json`) with custom colors, components, font stacks, bundled fonts and icons;
  Tailwind v3 palette by default and the Tailwind v4 (OKLCH) palette with `"palette": "v4"`.
- **Presets:** `TwPreset` (Tailwind, Fluent, Ant Design, Material), `new TwTheme(TwPreset.Fluent)` or `"preset": "fluent"`
  in the theme file. All presets define the same components and pass the contrast audit in light and dark mode.
- **Semantic colors** `primary`, `surface`, `danger`, `success`, `warning` (`TwTheme.SemanticColors`); the default
  components use them, so defining one in the theme file recolors every component.
- **Components:** `btn-primary`, `btn-secondary`, `link`, `input`, `select`, `toggle`, `range`, `card`, `page`, `sidebar`,
  `nav-item`, `title`, `muted`, `badge`, `alert-info`, `alert-success`, `alert-warning`, `alert-danger`, `list`, `tabs`,
  `menu` and more (`TwTheme.DefaultComponents`).
- **AutoStyle:** `TailwindProvider.AutoStyle` and `ContainerControl`: controls get the component mapped to their type
  (`TwTheme.AutoStyle`, `"autoStyle"` in the theme file); their own classes are added on top.
- **Controls:** `TwButton`, `TwPanel`, `TwTextBox`, `TwNumberBox`, `TwSelect`, `TwDatePicker`, `TwCalendar`, `TwCheckBox`,
  `TwRadioButton`, `TwSwitch`, `TwSlider`, `TwProgress`, `TwTabStrip`, `TwTabControl`, `TwDataList`, `TwListBox`,
  `TwCheckedListBox`, `TwTreeView`, `TwPager`, `TwField`, `TwDialog`, `TwToast`, `TwToolTip`, `TwIcon`, `TwPictureBox`.
- **Standard controls:** ToolStrip/menu renderer, DataGridView part prefixes, column classes, cell types, row rules,
  sorting, filtering, column chooser, virtual rows; framed `TextBox` and painted `DropDownList` `ComboBox`; dark title
  bars, Windows 11 backdrops, dark native scrollbars and tooltips.
- **DataGridView:** search with highlighting (`TwGrid.SetSearchText`, `AttachSearchBox`, `match:`), a search box and
  min/max range boxes in the filter menu (`ITwGridSource`), grouping with collapsible headers (`SetGroupBy`, `group:`),
  a totals row (`TwGridFooter`, `footer:`), row details (`SetRowDetails`, `TwExpanderColumn`), saved layouts
  (`SaveLayout`/`LoadLayout`), CSV and clipboard export, `table-sm`/`table-lg`/`table-striped`/`table-bordered`, and
  dark mode for owner-drawn grids by inversion (`EnableDarkInversion`). New cell types: `TwSparklineColumn`,
  `TwDateColumn` (relative dates), `TwNumberColumn`, `TwLinkColumn`, `TwTagsColumn`, `TwActionsColumn`.
- **Charts:** `TwChart` (line, area, bar, stacked bars, mixed series), `TwDonutChart`, `TwSparkline` and the KPI card
  `TwStat`, drawn without dependencies with a validated colorblind-safe palette, tooltips, keyboard navigation and screen
  reader items; the `chart` and `stat` components and `label:`/`divide-*`/`accent-*` styling.
- **Events:** `TailwindProvider.StyleError`, `DarkModeChanged` and `ThemeChanged`.
- **Accessibility:** UI Automation trees for owner-drawn controls, WCAG contrast audit (`TwContrast`), Windows High
  Contrast support (`RespectHighContrast`), keyboard support throughout.
- **Localization:** `TwTexts` with English and Turkish texts, chosen from the UI culture.
- **Robustness:** styling errors are reported through `TailwindProvider.StyleError` instead of crashing the application.
- **Designer:** smart tags with quick component selection (choosing a component replaces only the current one and keeps
  the other classes), a class builder (colors, padding, border, corners, text, hover and dark-mode colors) that also
  works in the .NET 8+ out-of-process Designer, a live preview, and the project's theme (`build/FormWind.targets` embeds
  `tw.config.json` into the application's assembly; `FormWindThemeFile`, `FormWindEmbedTheme`).
- **Krypton Toolkit** (`FormWind.Krypton`, Krypton Toolkit 100.25.11.328 or later; CI also tests 105.26.7.201):
  `KryptonApplier` maps classes to the state palettes of buttons (`KryptonCheckButton` with `checked:`), check boxes,
  radio buttons, text and input controls, `KryptonComboBox` (`item:`, `menu:`), `KryptonGroupBox` (`caption:`),
  `KryptonHeaderGroup` (`header:`), `KryptonListBox`, `KryptonCheckedListBox` (`item:`, `selected:`) and `KryptonForm`
  (`caption:`); `TwKryptonTheme.CreatePalette` and `TwKryptonTheme.Follow` build Krypton's global palette from the
  FormWind theme, so Krypton controls without classes follow the preset and dark mode.
- **Tooling:** FW001 and FW002 Roslyn analyzers, Designer file converter (`tools/FormWind.Convert`), real-application
  harness (`tools/run-harness.ps1`), website with a landing page and documentation in English and Turkish (`website/`, built with
  `website/build.ps1`), class reference generator (`tools/FormWind.Docs`), `dotnet new formwind-app`
  template (`FormWind.Templates`; `--Preset`, `--Palette`, `--Krypton`), `build.ps1` running the same steps as CI.
- **Samples:** `samples/FormWind.Showcase` (with a presets form, `--presets`) and `samples/FormWind.Krypton.Showcase`.
- Compatibility with .NET 9+ `Application.SetColorMode`.
- Targets .NET Framework 4.7.2 and .NET 8; tested on .NET Framework, .NET 8, 9 and 10.
- MIT License; `THIRD-PARTY-NOTICES.md` is included in the packages.
- Strong-named assemblies (`PublicKeyToken=1cea47bdc82de2bf`), so strong-named .NET Framework applications can reference
  the packages.
- **API stability:** the extension points tied to System.Drawing and WinForms types (`IStyleApplier`, `TwApplyContext`,
  `TwAppliers`, `WinFormsApplier`, `TwStyle`, `TwParsed`, `TwOriginal`, `TwTheme.Parse` and the helpers that take a
  `TwStyle`) are experimental: using them reports FW9001 until it is suppressed. `"version"` in the theme file
  (`TwTheme.FileVersion`, currently 1) rejects files written for a newer format. The meaning of the class syntax is
  pinned by golden tests (`tests/FormWind.Tests/Golden/parse.txt`). The public API of both packages is tracked.
  Only FormWind itself creates `TwApplyContext`, and the Designer types (`FormWind.Design`) are internal.

### Known limitations

- Controls that paint themselves (e.g. owner-drawn grids) ignore FormWind's cell styles and may stay light in dark mode.
- The multi-line `Classes` editor window ("…") is available only in the .NET Framework Designer; in the .NET 8+
  Designer, `Classes` is a drop-down with free text, and the smart tag and class builder work as usual.

[Unreleased]: https://github.com/ModuShip/FormWind/compare/v0.2.1...HEAD
[0.2.1]: https://github.com/ModuShip/FormWind/compare/v0.2.0...v0.2.1
[0.2.0]: https://github.com/ModuShip/FormWind/compare/v0.1.10-preview.4...v0.2.0
[0.1.10-preview.4]: https://github.com/ModuShip/FormWind/compare/v0.1.10-preview.3...v0.1.10-preview.4
[0.1.10-preview.3]: https://github.com/ModuShip/FormWind/compare/v0.1.10-preview.2...v0.1.10-preview.3
[0.1.10-preview.2]: https://github.com/ModuShip/FormWind/compare/v0.1.10-preview.1...v0.1.10-preview.2
[0.1.10-preview.1]: https://github.com/ModuShip/FormWind/compare/v0.1.9-preview.1...v0.1.10-preview.1
[0.1.9-preview.1]: https://github.com/ModuShip/FormWind/compare/v0.1.8-preview.1...v0.1.9-preview.1
[0.1.8-preview.1]: https://github.com/ModuShip/FormWind/compare/v0.1.7-preview.1...v0.1.8-preview.1
[0.1.7-preview.1]: https://github.com/ModuShip/FormWind/compare/v0.1.6-preview.2...v0.1.7-preview.1
[0.1.6-preview.2]: https://github.com/ModuShip/FormWind/compare/v0.1.6-preview.1...v0.1.6-preview.2
[0.1.6-preview.1]: https://github.com/ModuShip/FormWind/compare/v0.1.5-preview.1...v0.1.6-preview.1
[0.1.5-preview.1]: https://github.com/ModuShip/FormWind/compare/v0.1.4-preview.1...v0.1.5-preview.1
[0.1.4-preview.1]: https://github.com/ModuShip/FormWind/compare/v0.1.3-preview.1...v0.1.4-preview.1
[0.1.3-preview.1]: https://github.com/ModuShip/FormWind/compare/v0.1.2-preview.1...v0.1.3-preview.1
[0.1.2-preview.1]: https://github.com/ModuShip/FormWind/compare/v0.1.1-preview.1...v0.1.2-preview.1
[0.1.1-preview.1]: https://github.com/ModuShip/FormWind/compare/v0.1.0-preview.1...v0.1.1-preview.1
[0.1.0-preview.1]: https://github.com/ModuShip/FormWind/releases/tag/v0.1.0-preview.1
