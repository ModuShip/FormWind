using System.Diagnostics.CodeAnalysis;
using System;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace FormWind;

/// <summary>
/// Applies styles to standard WinForms controls: color, text, spacing, size, alignment, cursor;
/// uses <see cref="ITwChrome"/> or Region + Paint for rounded corners and borders.
/// </summary>
/// <remarks>
/// A property is touched only if the style defines it or this applier changed it before,
/// so application code assignments unrelated to the classes are preserved.
/// </remarks>
[Experimental(TwExperimental.DiagnosticId, UrlFormat = TwExperimental.UrlFormat)]
public class WinFormsApplier : IStyleApplier
{
    private static readonly ConditionalWeakTable<Control, Applied> AppliedTable = new ConditionalWeakTable<Control, Applied>();

    public virtual bool CanApply(Control control) => true;

    public virtual void Apply(Control control, TwStyle style, TwApplyContext context)
    {
        if (control is null) throw new ArgumentNullException(nameof(control));
        if (style is null) throw new ArgumentNullException(nameof(style));
        if (context is null) throw new ArgumentNullException(nameof(context));

        var applied = AppliedTable.GetValue(control, _ => new Applied());
        var original = context.Original;
        style = TwOpacity.Flatten(control, style);

        var (back, fore) = ColorTargets(control, style, context);
        var timing = TransitionTiming(control, style, context);
        ApplyColors(control, back, fore, original, applied, timing.Animates(TwTransitionProperty.Colors) ? timing : TwTiming.None, context.DesignMode);
        // RTF olarak yüklenen metnin "otomatik" rengi ForeColor yerine sistem yazı rengiyle çizilir (bkz. TwRichTextColor).
        if (!context.DesignMode && control is RichTextBox rich) TwRichTextColor.Update(rich, fore.HasValue);
        ApplyFont(control, style, original, applied, context.Theme, context.DesignMode, context.RescaleFontForms);
        ApplySpacing(control, style, original, applied, context.Scale);
        if (!context.DesignMode) WatchSpacing(control, applied);
        ApplySize(control, style, context.Scale);
        FitPadding(control, applied);
        ApplyTextAlign(control, style);
        ApplyCursor(control, style, original, applied);
        if (!context.DesignMode) ApplyHidden(control, style, applied);
        ApplyFlatButton(control, style, original, applied, (context.State & TwState.HighContrast) != 0, context.Scale);
        if (control is Button || control is CheckBox || control is RadioButton || control is Label and not LinkLabel || control is GroupBox)
        {
            var disabledState = (context.State & ~(TwState.Hover | TwState.Active | TwState.Focus | TwState.FocusVisible)) | TwState.Disabled;
            // Yüksek Karşıtlık: ResolveExact sistem renklerine çevirmez; disabled:text-* class rengi kullanılmaz.
            bool forced = (context.State & TwState.HighContrast) != 0;
            bool explicitColor = !forced && context.Parsed.ResolveExactShared(TwState.Disabled, disabledState).ForeColor.HasValue;
            // Onay kutusu, etiket ve grup başlığında yazı rengi class'lardan geliyorsa Windows'un zeminden türettiği devre dışı
            // renk yerine çizilir.
            bool repaint = control is Button ? applied.FlatButton : context.Parsed.ResolveShared(disabledState).ForeColor.HasValue;
            TwDisabledText.Update(control, explicitColor, repaint, forced);
        }
        // Windows'un devre dışıyken sistem renkleriyle çizdiği ListView ve düzenlenebilir ComboBox (bkz. TwDisabledNative).
        if (!context.DesignMode && TwDisabledNative.Supports(control)) TwDisabledNative.Update(control, style.BackColor is Color { A: 255 });
        // Yüksek Karşıtlık'ta accent-* vurgu rengine (Highlight) çevrilir; bağlantılar Windows'un bağlantı rengiyle kalır.
        if (control is LinkLabel link) ApplyLinkColors(link, (context.State & TwState.HighContrast) != 0 ? new TwStyle() : style);
        ApplyChrome(control, style, context, applied, timing);
        if (control is ITwToggle toggle) toggle.SetToggleColors(style.AccentColor, style.FillColor);
        if (control is ITwAnimated animated) animated.SetAnimation(context.DesignMode ? TwAnimation.None : style.Animation ?? TwAnimation.None);
        if (control is ITwTextStyle textStyled) textStyled.SetTextStyle(TwTextStyle.FromStyle(style));
        if (control is ITwTimed timed) timed.SetTiming(new TwTimingClasses(style.Transition, style.DurationMs, style.DelayMs, style.Easing));
        if (!context.DesignMode && TwNativeTheme.Supports(control))
        {
            // Yüksek Karşıtlık'ta Windows'un karşıtlık temaları kalır (koyu tema adları onun renklerini ezerdi).
            bool dark = context.DarkScrollbars && (context.State & TwState.Dark) != 0 && (context.State & TwState.HighContrast) == 0;
            if (dark || TwNativeTheme.IsDark(control)) TwNativeTheme.Apply(control, dark);
        }
        // Windows DateTimePicker'ı temadan çizer ve BackColor'ı yok sayar; koyu zeminde çizim koyuya çevrilir.
        if (!context.DesignMode && control is DateTimePicker dateTime)
        {
            var dateBack = IsColorOverridden(control, back: true) ? control.BackColor : style.BackColor;
            var dateFore = IsColorOverridden(control, back: false) ? control.ForeColor : style.ForeColor;
            TwDateTimePickerPainter.Update(dateTime, dateBack, dateFore, CalendarColors(style, context));
        }
        if (control is TwTextBox textBox)
            textBox.PlaceholderColor = context.Parsed.ResolvePart("placeholder", context.State & ~(TwState.Hover | TwState.Active)).ForeColor;
        else if (control is TextBox nativeBox)
            TwPlaceholder.SetColor(nativeBox, context.Parsed.ResolvePart("placeholder", context.State & ~(TwState.Hover | TwState.Active)).ForeColor);
        if (control is TwPictureBox picture && style.ObjectFit is TwImageFit fit) picture.Fit = fit;
        if (control is TwTabStrip tabs) ApplyTabColors(tabs, style, context);
        if (control is TwPanel panel) panel.BackdropBlur = style.BackdropBlur ?? 0;
        if (control is TwToolbar toolbar)
        {
            // Araç çubuğu: öğe aralığı gap-*, "daha fazla" menüsü menu: ve item:.
            if (style.GapX is int toolbarGap) toolbar.Gap = toolbarGap;
            toolbar.MenuColors = ToolStripApplier.BuildColors(style, context);
        }
        if (control is TwDatePicker picker) picker.CalendarColors = CalendarColors(style, context);
        if (control is TwPeriodPicker period) period.CalendarColors = CalendarColors(style, context);
        if (control is TwCalendar calendar) calendar.Colors = CalendarColors(style, context);
        if (control is TwDataList list) ApplyDataListColors(list, style, context);
        if (control is TwSlider slider) ApplySliderColors(slider, style, context);
        if (control is TwField field) ApplyFieldParts(field, context);
        if (control is TwSettingRow settingRow) ApplySettingRowParts(settingRow, style, context);
        if (control is TwChip chipControl) chipControl.Parts = ChipParts(style, context);
        if (control is TwNumberBox numberBox)
        {
            // ▲▼: arrow:text-* rengi, arrow:w-* boyu.
            var arrow = context.Parsed.ResolvePart("arrow", context.State & ~(TwState.Hover | TwState.Active));
            numberBox.ArrowColor = arrow.ForeColor;
            numberBox.ArrowSize = PartSize(arrow, context.Scale);
        }
        if (control is TwCardStrip cardStrip)
        {
            // Kartlar arası gap-x-*, sayfa düğmeleriyle kartlar arası gap-y-* (96 DPI pikseli; şerit kendisi ölçekler).
            if (style.GapX is int cardGap) cardStrip.Gap = cardGap;
            cardStrip.NavSpacing = style.GapY;
        }
        if (control is TwHeading heading) ApplyHeadingParts(heading, context);
        if (control is TwTextBlock textBlock)
        {
            if (style.GapY is int paragraphGap) textBlock.ParagraphGap = paragraphGap;
            ApplyTitleParts(context, textBlock, textBlock.SetPartStyles);
        }
        if (control is TwPageHeader pageHeader)
        {
            if (style.GapX is int headerGap) pageHeader.Gap = headerGap;
            ApplyTitleParts(context, pageHeader, pageHeader.SetPartStyles);
        }
        if (control is TwCard card) ApplyTitleParts(context, card, card.SetPartStyles);
        if (control is TwPager pager)
        {
            // Geçerli sayfa selected:, hover item:hover:.
            var pagerState = context.State & ~(TwState.Hover | TwState.Active | TwState.Focus | TwState.FocusVisible);
            var selected = context.Parsed.ResolvePart("selected", pagerState);
            var hover = context.Parsed.ResolvePart("item", pagerState | TwState.Hover);
            pager.SelectedBackColor = selected.BackColor ?? style.AccentColor ?? ColorTranslator.FromHtml("#2563eb");
            pager.SelectedForeColor = selected.ForeColor ?? Color.White;
            pager.HoverBackColor = hover.BackColor ?? ColorTranslator.FromHtml("#f3f4f6");
            pager.Invalidate();
        }
        if (control is TwProgress progress)
        {
            progress.TrackColor = style.FillColor ?? ThemeColor(context, "bg-surface-200");
            progress.BarColor = style.AccentColor ?? ThemeColor(context, "bg-primary-600");
            progress.Invalidate();
        }
        if (control is ITwChartControl chart) chart.SetChartColors(ChartColors(style, context));
        if (control is Label label)
        {
            if (style.Truncate is bool truncate) label.AutoEllipsis = truncate;
            // Kesilen metnin tamamı WinForms'un açık renkli ipucu yerine temaya uyan TwToolTip'te görünür.
            if (label.AutoEllipsis && !context.DesignMode) TwTruncationTip.Attach(label, context.Theme, (context.State & TwState.Dark) != 0);
            else TwTruncationTip.Detach(label);
        }
        if (control is TwButton twButton && style.NoWrap is bool noWrap) twButton.WordWrap = !noWrap;
        if (control is TwSelect select)
        {
            var colors = ToolStripApplier.BuildColors(style, context);
            colors.MenuBack = context.Parsed.ResolvePart("menu", context.State & ~(TwState.Hover | TwState.Active)).BackColor
                              ?? style.BackColor ?? colors.MenuBack;
            colors.BottomBorder = null; // kutunun kenarlığı menüye taşınmaz
            select.MenuColors = colors;
            // Ok karesi arrow:bg-* ile accent-*'tan ayrılır; arrow:bg-transparent kareyi kaldırır (accent yalnızca menüde kalır).
            var arrow = context.Parsed.ResolvePart("arrow", context.State & ~(TwState.Hover | TwState.Active));
            select.ArrowBackColor = arrow.BackColor is Color arrowBack
                ? arrowBack.A == 0 ? Color.Empty : arrowBack
                : style.AccentColor ?? Color.Empty;
        }
        TwLayout.Apply(control, style, context.Scale);
    }

    // Takvim: pencere menu:, seçili gün selected:, hover item:hover:, bugün halkası accent-*; metin rengi alanınkinden.
    private static TwCalendarColors CalendarColors(TwStyle style, TwApplyContext context)
    {
        var state = context.State & ~(TwState.Hover | TwState.Active | TwState.Focus);
        var menu = context.Parsed.ResolvePart("menu", state);
        var selected = context.Parsed.ResolvePart("selected", state);
        var hover = context.Parsed.ResolvePart("item", state | TwState.Hover);
        var colors = new TwCalendarColors();
        if ((menu.BackColor ?? style.BackColor) is Color back) colors.Back = back;
        if ((menu.BorderColor ?? style.BorderColor) is Color border) colors.Border = border;
        if ((menu.ForeColor ?? style.ForeColor) is Color fore) colors.Fore = fore;
        if (menu.ForeColor is null && style.ForeColor is Color f) colors.Muted = Color.FromArgb(140, f);
        if ((selected.BackColor ?? style.AccentColor) is Color accent) colors.Accent = accent;
        if (selected.ForeColor is Color accentFore) colors.AccentFore = accentFore;
        if (hover.BackColor is Color hoverBack) colors.Hover = hoverBack;
        return colors;
    }

    // Grafikler: ızgara divide-*, eksen ve gösterge metni label:text-*, ilk seri accent-*; artış/düşüş temanın success/danger renkleri.
    private static TwChartColors ChartColors(TwStyle style, TwApplyContext context)
    {
        var state = context.State & ~(TwState.Hover | TwState.Active | TwState.Focus | TwState.FocusVisible);
        var trend = context.Theme.Parse("text-success-700 dark:text-success-400").Resolve(state & TwState.Dark);
        var fall = context.Theme.Parse("text-danger-700 dark:text-danger-400").Resolve(state & TwState.Dark);
        return new TwChartColors
        {
            Dark = (state & TwState.Dark) != 0,
            Grid = style.DivideColor,
            Label = context.Parsed.ResolvePart("label", state).ForeColor,
            Accent = style.AccentColor,
            Positive = trend.ForeColor,
            Negative = fall.ForeColor,
        };
    }

    // Form alanı: etiket label:, ipucu hint:, hata error: (renk ve font).
    private static void ApplyFieldParts(TwField field, TwApplyContext context)
    {
        var state = context.State & ~(TwState.Hover | TwState.Active | TwState.Focus | TwState.FocusVisible);
        var label = context.Parsed.ResolvePart("label", state);
        var hint = context.Parsed.ResolvePart("hint", state);
        var error = context.Parsed.ResolvePart("error", state);
        float scale = TwDpi.FontScale(field);
        var captionFont = label.HasFont ? TwFonts.Create(label, field.Font, context.Theme, scale) : null;
        var messageStyle = error.HasFont ? error : hint;
        var messageFont = messageStyle.HasFont ? TwFonts.Create(messageStyle, field.Font, context.Theme, scale) : null;
        // Class vermeyen alanların yedekleri temanın anlamsal renkleridir; hazır görünüm değişince onlar da değişir.
        field.SetPartStyles(label.ForeColor, captionFont, hint.ForeColor ?? ThemeColor(context, "text-surface-500"),
            error.ForeColor ?? ThemeColor(context, "text-danger-600"), messageFont);
    }

    // Çip: simge icon:, durum noktası dot:, ✕ remove: (hover: yalnızca ✕'in üstündeyken), öğe aralığı gap-*.
    private static TwChipParts ChipParts(TwStyle style, TwApplyContext context)
    {
        var parsed = context.Parsed;
        var state = context.State;
        // Çipin üstünde olmak ✕'in üstünde olmak değildir: ✕'in hover'ı ayrıca çözülür.
        var removeState = state & ~(TwState.Hover | TwState.Active);
        var icon = parsed.ResolvePart("icon", state);
        var dot = parsed.ResolvePart("dot", state);
        var remove = parsed.ResolvePart("remove", removeState);
        var removeHover = parsed.ResolvePart("remove", removeState | TwState.Hover);
        var plain = state & ~(TwState.Hover | TwState.Active | TwState.Focus | TwState.FocusVisible | TwState.Disabled);
        return new TwChipParts
        {
            IconColor = icon.ForeColor,
            IconSize = PartSize(icon, context.Scale),
            DotColor = dot.BackColor,
            DotSize = PartSize(dot, context.Scale),
            RemoveColor = remove.ForeColor,
            RemoveHoverColor = removeHover.ForeColor != remove.ForeColor ? removeHover.ForeColor : null,
            RemoveHoverBack = removeHover.BackColor,
            RemoveSize = PartSize(remove, context.Scale),
            Gap = style.GapX is int gap ? TwSides.Scale(gap, context.Scale) : null,
            DisabledFromClasses = parsed.Resolve(plain | TwState.Disabled).ForeColor != parsed.Resolve(plain).ForeColor,
            FocusRingFromClasses = (parsed.Resolve(plain | TwState.Focus | TwState.FocusVisible).RingWidth ?? 0) > 0,
        };
    }

    // Temanın bir rengi (ör. "text-surface-500"): yazı rengi, yoksa zemin rengi.
    private static Color ThemeColor(TwApplyContext context, string classes)
    {
        var style = context.Theme.Parse(classes).Resolve(TwState.None);
        return style.ForeColor ?? style.BackColor ?? Color.Empty;
    }

    // Parçanın w-* (yoksa h-*) piksel değeri, cihaz pikseline ölçeklenmiş.
    private static int? PartSize(TwStyle part, float scale) =>
        (part.Width ?? part.Height) is { IsPixels: true } length ? (int)Math.Round(length.Value * scale) : null;

    // Ayar satırı: etiket label:, açıklama ve birim hint:, satırlar arası ayırıcı divide-*.
    private static void ApplySettingRowParts(TwSettingRow row, TwStyle style, TwApplyContext context)
    {
        var state = context.State & ~(TwState.Hover | TwState.Active | TwState.Focus | TwState.FocusVisible);
        var label = context.Parsed.ResolvePart("label", state);
        var hint = context.Parsed.ResolvePart("hint", state);
        float scale = TwDpi.FontScale(row);
        var labelFont = label.HasFont ? TwFonts.Create(label, row.Font, context.Theme, scale) : null;
        var hintFont = hint.HasFont ? TwFonts.Create(hint, row.Font, context.Theme, scale) : null;
        row.SetPartStyles(label.ForeColor, labelFont, hint.ForeColor, hintFont, style.DivideColor);
        // Satırın kendi etiketi stil uygulamasından geçmez; kesilen başlığın ipucu burada kurulur.
        if (!context.DesignMode) TwTruncationTip.Attach(row.CaptionLabel, context.Theme, (context.State & TwState.Dark) != 0);
    }

    // İki satırlı başlık: alt satır hint:.
    private static void ApplyHeadingParts(TwHeading heading, TwApplyContext context)
    {
        var state = context.State & ~(TwState.Hover | TwState.Active | TwState.Focus | TwState.FocusVisible);
        var hint = context.Parsed.ResolvePart("hint", state);
        heading.SetPartStyles(hint.ForeColor, hint.HasFont ? TwFonts.Create(hint, heading.Font, context.Theme, TwDpi.FontScale(heading)) : null);
    }

    // Sayfa başlığı ve kart: başlık label:, alt satır hint:.
    private static void ApplyTitleParts(TwApplyContext context, Control control, Action<Color?, Font?, Color?, Font?> apply)
    {
        var state = context.State & ~(TwState.Hover | TwState.Active | TwState.Focus | TwState.FocusVisible);
        var label = context.Parsed.ResolvePart("label", state);
        var hint = context.Parsed.ResolvePart("hint", state);
        float scale = TwDpi.FontScale(control);
        apply(label.ForeColor, label.HasFont ? TwFonts.Create(label, control.Font, context.Theme, scale) : null,
            hint.ForeColor, hint.HasFont ? TwFonts.Create(hint, control.Font, context.Theme, scale) : null);
    }

    // Kaydırıcı: ray fill-*, dolu kısım accent-*, tutamaç item:bg-* (varsayılan beyaz).
    private static void ApplySliderColors(TwSlider slider, TwStyle style, TwApplyContext context)
    {
        var item = context.Parsed.ResolvePart("item", context.State & ~(TwState.Hover | TwState.Active | TwState.Focus | TwState.FocusVisible));
        slider.TrackColor = style.FillColor ?? ColorTranslator.FromHtml("#e5e7eb");
        slider.AccentColor = style.AccentColor ?? ColorTranslator.FromHtml("#2563eb");
        slider.ThumbColor = item.BackColor ?? Color.White;
        slider.Invalidate();
    }

    // Veri listesi: satırlar item: (hover, rounded), seçili satır selected:, ayırıcı row:border-*, kaydırma çubuğu fill-*.
    private static void ApplyDataListColors(TwDataList list, TwStyle style, TwApplyContext context)
    {
        var state = context.State & ~(TwState.Hover | TwState.Active | TwState.Focus);
        var item = context.Parsed.ResolvePart("item", state);
        var hover = context.Parsed.ResolvePart("item", state | TwState.Hover);
        var selected = context.Parsed.ResolvePart("selected", state);
        var row = context.Parsed.ResolvePart("row", state);
        var colors = new TwDataListColors();
        // Yüksek Karşıtlık: Tailwind varsayılanları yerine kontrolün sistem renkleri; ikincil metin soluklaştırılmaz.
        if ((context.State & TwState.HighContrast) != 0)
        {
            colors.Back = list.BackColor;
            colors.Fore = colors.Muted = colors.Thumb = list.ForeColor;
            colors.Hover = colors.Selected = SystemColors.Highlight;
            colors.SelectedFore = SystemColors.HighlightText;
        }
        if (style.BackColor is Color back) colors.Back = back;
        if (style.ForeColor is Color fore)
        {
            colors.Fore = fore;
            // İkincil metin: ön ve arka plan rengin ortası (item:text-* ile değiştirilebilir).
            colors.Muted = Color.FromArgb((fore.R + colors.Back.R) / 2, (fore.G + colors.Back.G) / 2, (fore.B + colors.Back.B) / 2);
        }
        if (item.ForeColor is Color muted) colors.Muted = muted;
        if (hover.BackColor is Color hoverBack) colors.Hover = hoverBack;
        if ((selected.BackColor ?? style.AccentColor) is Color selectedBack) colors.Selected = selectedBack;
        if (selected.ForeColor is Color selectedFore) colors.SelectedFore = selectedFore;
        else if (style.ForeColor is Color f) colors.SelectedFore = f;
        if (row.BorderColor is Color divider) colors.Divider = divider;
        if (style.FillColor is Color thumb) colors.Thumb = thumb;
        colors.Accent = style.AccentColor;
        // Grup başlıkları header:, iskelet satırlar zemin ile metin renginin %12 karışımı.
        var header = context.Parsed.ResolvePart("header", state);
        if (header.BackColor is Color groupBack) colors.GroupBack = groupBack;
        colors.GroupFore = header.ForeColor ?? colors.Muted;
        colors.Skeleton = Color.FromArgb(
            (colors.Fore.R * 12 + colors.Back.R * 88) / 100, (colors.Fore.G * 12 + colors.Back.G * 88) / 100, (colors.Fore.B * 12 + colors.Back.B * 88) / 100);
        list.Colors = colors;
        if (item.Radius is int radius) list.ItemRadius = radius;
    }

    private static Color SurfaceShade(TwTheme theme, string shade, string fallback) =>
        theme.TryGetColor("surface", shade, out var color) || theme.TryGetColor("gray", shade, out color) ? color : ColorTranslator.FromHtml(fallback);

    private static void ApplyTabColors(TwTabStrip tabs, TwStyle style, TwApplyContext context)
    {
        var state = context.State & ~(TwState.Hover | TwState.Active);
        var selected = context.Parsed.ResolvePart("selected", state);
        var hover = context.Parsed.ResolvePart("item", state | TwState.Hover);
        var colors = new TwTabColors();
        // Yüksek Karşıtlık: Tailwind gri varsayılanları yerine kontrolün sistem renkleri.
        if ((context.State & TwState.HighContrast) != 0)
        {
            colors.Fore = tabs.ForeColor;
            colors.ActiveFore = SystemColors.Highlight;
        }
        if (style.ForeColor is Color fore) colors.Fore = fore;
        if (selected.ForeColor is Color activeFore) colors.ActiveFore = activeFore;
        if (selected.BackColor is Color activeBack) colors.ActiveBack = activeBack;
        if ((selected.BorderColor ?? style.AccentColor) is Color accent) colors.Accent = accent;
        if (selected.FontWeight is int weight) colors.ActiveWeight = weight;
        colors.HoverFore = hover.ForeColor ?? colors.ActiveFore;
        if (hover.BackColor is Color hoverBack) colors.HoverBack = hoverBack;
        if (style.FillColor is Color track) colors.Track = track;
        // Koyu temada etkin hap / bölme ve bölmeli ray class verilmemişse koyu tonlara iner; yoksa açık varsayılanlar kalır ve
        // beyaz zemine beyaz yazı (dark:selected:text-white) düşer.
        if ((context.State & TwState.Dark) != 0 && (context.State & TwState.HighContrast) == 0)
        {
            if (selected.BackColor is null) colors.ActiveBack = SurfaceShade(context.Theme, "700", "#374151");
            if (style.FillColor is null) colors.Track = SurfaceShade(context.Theme, "800", "#1f2937");
        }
        tabs.Colors = colors;
        // Taşma menüsü: menu: ve item: class'ları; yazı rengi verilmemişse etkin sekmeninki, koyu menüde hover ve kenarlık
        // menü zemininden türetilir.
        var menuColors = ToolStripApplier.BuildColors(style, context);
        if (context.Parsed.ResolvePart("item", state).ForeColor is null) menuColors.Fore = colors.ActiveFore;
        if (context.Parsed.ResolvePart("item", state | TwState.Hover).ForeColor is null) menuColors.ItemHoverFore = colors.ActiveFore;
        if (menuColors.MenuBack.GetBrightness() < 0.5f && hover.BackColor is null)
        {
            menuColors.ItemHoverBack = TwCharts.Blend(menuColors.MenuBack, menuColors.Fore, 0.12f);
            if (context.Parsed.ResolvePart("menu", state).BorderColor is null) menuColors.MenuBorder = TwCharts.Blend(menuColors.MenuBack, menuColors.Fore, 0.2f);
        }
        tabs.MenuColors = menuColors;
        tabs.Gap = style.GapX is int gap ? TwSides.Scale(gap, context.Scale) : -1;
    }

    // transition yalnızca çalışma zamanında ve görünen (handle'ı oluşmuş) kontrollerde anlamlıdır.
    internal static TwTiming TransitionTiming(Control control, TwStyle style, TwApplyContext context) =>
        style.Transition == true && TwMotion.Enabled && !context.DesignMode && control.IsHandleCreated
            ? new TwTiming(style.DurationMs ?? TwTiming.DefaultDuration, style.DelayMs ?? 0, style.Easing ?? TwEasing.Out,
                style.TransitionProperty ?? TwTransitionProperty.All)
            : TwTiming.None;

    private static void ApplyColors(Control control, Color? back, Color? fore, TwOriginal original, Applied applied, TwTiming duration, bool designMode)
    {
        bool backApplied = applied.Back.Applied;
        ApplyColor(control, TwColorChannel.Back, back, original.BackColor, applied.Back, duration, designMode);
        ApplyColor(control, TwColorChannel.Fore, fore, original.ForeColor, applied.Fore, duration, designMode);
        // BackColor atanınca buton UseVisualStyleBackColor'ı kapatır; zemin geri verilince özgün değeri döner (Designer.cs'e
        // UseVisualStyleBackColor = false yazılıyordu).
        if (backApplied && !applied.Back.Applied && control is ButtonBase button) RestoreVisualStyleBackColor(button, original.UseVisualStyleBackColor);
    }

    private static readonly System.Reflection.MethodInfo? ResetUseVisualStyleBackColor =
        typeof(ButtonBase).GetMethod("ResetUseVisualStyleBackColor", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public, null, Type.EmptyTypes, null);

    private static void RestoreVisualStyleBackColor(ButtonBase button, bool? original)
    {
        if (original is bool value) button.UseVisualStyleBackColor = value;
        else if (ResetUseVisualStyleBackColor != null) ResetUseVisualStyleBackColor.Invoke(button, null);
        else button.UseVisualStyleBackColor = true;
    }

    /// <summary>
    /// A disabled RichTextBox ignores its background color (Windows paints the system background, #F0F0F0, even after
    /// EM_SETBKGNDCOLOR) but uses its text color, which produced light text on a light background in dark mode. So while
    /// disabled only the colors of the <c>disabled:</c> variants are applied; otherwise the original colors (Windows' disabled
    /// look) stay. Other text boxes (TextBox, MaskedTextBox) follow the background while disabled and draw the text in the
    /// system gray (measured: before and after disabling, and after toggling); they keep the classes' colors.
    /// </summary>
    internal static (Color? Back, Color? Fore) ColorTargets(Control control, TwStyle style, TwApplyContext context)
    {
        if (context.DesignMode || !(control is RichTextBox) || control.Enabled) return (style.BackColor, style.ForeColor);
        var disabled = context.Parsed.ResolveExact(TwState.Disabled, context.State);
        return (disabled.BackColor, disabled.ForeColor);
    }

    private static bool IsDark(Color color) => (color.R * 299 + color.G * 587 + color.B * 114) / 1000 < 128;

    // Kenarlık class'ı olmayan koyu DropDownList kutusu: zeminden yazıya doğru %25'lik 1 px'lik kenarlık.
    private static TwChrome DefaultComboChrome(Color back, Color fore, float scale, float radius)
    {
        var border = Color.FromArgb(back.R + (fore.R - back.R) / 4, back.G + (fore.G - back.G) / 4, back.B + (fore.B - back.B) / 4);
        float width = Math.Max(1f, (float)Math.Floor(scale));
        return new TwChrome(radius, width, width, width, width, border);
    }

    /// <summary>If application code changed a channel's color (e.g. a status color), the classes no longer touch that channel.</summary>
    internal static bool IsColorOverridden(Control control, bool back) =>
        AppliedTable.TryGetValue(control, out var applied) && (back ? applied.Back : applied.Fore).Overridden;

    /// <summary>
    /// Application code reset the channel to its default (<c>ResetBackColor</c>), which is where it was when the classes were
    /// assigned, after taking it over or over FormWind's color: the channel goes back to the classes.
    /// </summary>
    internal static bool IsColorReleased(Control control, bool back, TwOriginal? original)
    {
        if (!AppliedTable.TryGetValue(control, out var applied)) return false;
        var state = back ? applied.Back : applied.Fore;
        return (state.Overridden || state.Left is Color) && Released(control, back, back ? original?.BackColor : original?.ForeColor);
    }

    private static bool Released(Control control, bool back, Color? original) =>
        original is null && !TwOriginal.IsExplicit(control, back ? nameof(Control.BackColor) : nameof(Control.ForeColor));

    /// <summary>When classes are assigned again, the color channels go back to FormWind.</summary>
    internal static void ResetColorOverrides(Control control)
    {
        if (!AppliedTable.TryGetValue(control, out var applied)) return;
        applied.Back.Rebase(control, back: true);
        applied.Fore.Rebase(control, back: false);
    }

    // Renk kanalı: FormWind'in kontrolde bıraktığı değer izlenir. Bir sonraki uygulamada değer farklıysa (ya da
    // kalıtıma bırakılmışken açıkça atanmışsa) uygulama kodu değiştirmiştir; kanal uygulamaya geçer ve hover:/dark:
    // varyantları bu rengi ezmez. Ebeveynden kalıtılan renk değişimleri değişiklik sayılmaz.
    private static void ApplyColor(Control control, TwColorChannel channel, Color? target, Color? original, ChannelState state, TwTiming duration, bool designMode)
    {
        bool back = channel == TwColorChannel.Back;
        string property = back ? nameof(Control.BackColor) : nameof(Control.ForeColor);
        // KeePass şifre tekrarı: uyuşmazlıkta zemini kırmızı yapar, eşleşince ResetBackColor çağırır. Varsayılana dönen kanal
        // (class'lar atandığında da varsayılandaydı) yeniden class'lara geçer.
        bool released = !designMode && Released(control, back, original);
        if (state.Overridden)
        {
            if (!released) return;
            state.Overridden = false;
            state.Left = null;
        }
        // İzleme class'ların atandığı andaki özgün değerle başlar: FormWind kanala henüz dokunmamışken (örn. yalnızca
        // dark:hover: varyantı varken) uygulamanın yaptığı atama da değişiklik sayılır. İlk uygulama geçişsizdir: geçiş
        // uygulamanın kendi renginden başlar, açılışta renk kayar ve geçiş süresince ara renkler görünürdü.
        if (!state.Tracked && !designMode)
        {
            duration = TwTiming.None;
            state.Tracked = true;
            state.Left = original;
        }
        if (!designMode && state.Tracked && !TwAnimator.IsAnimating(control, channel))
        {
            bool changed = state.Left is Color left
                ? !released && Current(control, back).ToArgb() != left.ToArgb()
                : TwOriginal.IsExplicit(control, property);
            if (changed)
            {
                state.Overridden = true;
                state.Applied = false;
                return;
            }
        }

        if (target is Color color)
        {
            SetColor(control, channel, color, duration, () => Remember(control, back, state, inherited: false));
            state.Applied = true;
        }
        else if (state.Applied)
        {
            if (original is Color restore)
                SetColor(control, channel, restore, duration, () => Remember(control, back, state, inherited: false));
            else if (duration.TotalMs > 0)
                SetColor(control, channel, control.Parent is Control parent ? Current(parent, back) : back ? Control.DefaultBackColor : Control.DefaultForeColor, duration, () =>
                {
                    if (back) control.ResetBackColor();
                    else control.ResetForeColor();
                    Remember(control, back, state, inherited: true);
                });
            else
            {
                if (back) control.ResetBackColor();
                else control.ResetForeColor();
                Remember(control, back, state, inherited: true);
            }
            state.Applied = false;
        }
    }

    private static readonly ConditionalWeakTable<LinkLabel, LinkOriginal> LinkOriginals = new ConditionalWeakTable<LinkLabel, LinkOriginal>();

    // LinkLabel bağlantılarını LinkColor ile çizer, ForeColor'ı yalnızca bağlantı dışındaki yazıya uygular: accent-* bağlantı
    // renkleridir. Devre dışı bağlantı, yazı rengiyle zeminin ortası. accent-* yoksa özgün renkler geri gelir.
    private static void ApplyLinkColors(LinkLabel link, TwStyle style)
    {
        var original = LinkOriginals.GetValue(link, l => new LinkOriginal(l));
        if (style.AccentColor is Color accent && accent.A == 255)
        {
            if (link.LinkColor.ToArgb() != accent.ToArgb()) link.LinkColor = accent;
            if (link.ActiveLinkColor.ToArgb() != accent.ToArgb()) link.ActiveLinkColor = accent;
            if (link.VisitedLinkColor.ToArgb() != accent.ToArgb()) link.VisitedLinkColor = accent;
            var fore = link.ForeColor;
            var back = link.BackColor.A == 255 ? link.BackColor : link.Parent?.BackColor ?? SystemColors.Control;
            var disabled = Color.FromArgb((fore.R + back.R) / 2, (fore.G + back.G) / 2, (fore.B + back.B) / 2);
            if (link.DisabledLinkColor.ToArgb() != disabled.ToArgb()) link.DisabledLinkColor = disabled;
        }
        else original.Restore(link);
    }

    // Açıkça atanmamış renk (null) Color.Empty ile varsayılanına döner; varsayılan değeri atamak onu Designer.cs'e yazdırırdı.
    private sealed class LinkOriginal
    {
        private readonly Color? _link, _active, _visited, _disabled;

        public LinkOriginal(LinkLabel link)
        {
            _link = Explicit(link, nameof(LinkLabel.LinkColor), link.LinkColor);
            _active = Explicit(link, nameof(LinkLabel.ActiveLinkColor), link.ActiveLinkColor);
            _visited = Explicit(link, nameof(LinkLabel.VisitedLinkColor), link.VisitedLinkColor);
            _disabled = Explicit(link, nameof(LinkLabel.DisabledLinkColor), link.DisabledLinkColor);
        }

        private static Color? Explicit(LinkLabel link, string property, Color value) =>
            TwOriginal.IsExplicit(link, property) ? value : null;

        public void Restore(LinkLabel link)
        {
            if (link.LinkColor != (_link ?? Color.Empty)) link.LinkColor = _link ?? Color.Empty;
            if (link.ActiveLinkColor != (_active ?? Color.Empty)) link.ActiveLinkColor = _active ?? Color.Empty;
            if (link.VisitedLinkColor != (_visited ?? Color.Empty)) link.VisitedLinkColor = _visited ?? Color.Empty;
            if (link.DisabledLinkColor != (_disabled ?? Color.Empty)) link.DisabledLinkColor = _disabled ?? Color.Empty;
        }
    }

    // hidden/visible: FormWind'in gizlediği kontrol, class kaldırılınca yeniden görünür olur.
    private static void ApplyHidden(Control control, TwStyle style, Applied applied)
    {
        if (style.Hidden is bool hidden)
        {
            control.Visible = !hidden;
            applied.Hidden = hidden;
        }
        else if (applied.Hidden)
        {
            control.Visible = true;
            applied.Hidden = false;
        }
    }

    private static Color Current(Control control, bool back) => back ? control.BackColor : control.ForeColor;

    // Hedef değil kontrolün gerçekte aldığı değer saklanır: saydamlığı desteklemeyen kontrol atamayı reddedebilir.
    private static void Remember(Control control, bool back, ChannelState state, bool inherited)
    {
        state.Tracked = true;
        // Atama reddedildiyse ya da yapılmadıysa değer kalıtılmıştır; o zaman ebeveynden gelen değişim değişiklik sayılmaz.
        bool explicitValue = !inherited && TwOriginal.IsExplicit(control, back ? nameof(Control.BackColor) : nameof(Control.ForeColor));
        state.Left = explicitValue ? Current(control, back) : null;
    }

    // Geçiş bitince miras değere dönmek için completed ile Reset çağrılır.
    private static void SetColor(Control control, TwColorChannel channel, Color target, TwTiming duration, Action? completed)
    {
        if (duration.TotalMs > 0)
        {
            TwAnimator.Animate(control, channel, target, duration, completed);
            return;
        }

        TwAnimator.Cancel(control, channel);
        if (channel == TwColorChannel.Back) SetBackColor(control, target);
        // Kalıtılan renk hedefe eşit olsa da atanır: aksi halde ebeveynin rengi değişince class rengi de değişirdi.
        else if (control.ForeColor.ToArgb() != target.ToArgb() || !TwOriginal.IsExplicit(control, nameof(Control.ForeColor))) control.ForeColor = target;
        completed?.Invoke();
    }

    private static void SetBackColor(Control control, Color color)
    {
        if (control.BackColor.ToArgb() == color.ToArgb() && TwOriginal.IsExplicit(control, nameof(Control.BackColor))) return;
        try
        {
            // Tasarım modunda ButtonBase.BackColor, UseVisualStyleBackColor'ı PropertyDescriptor ile atar; bu ComponentChanged
            // bildirir ve Visual Studio önizleme her uygulandığında (Designer.cs kaydedilirken de) formu değişmiş sayar.
            // Çalışma anındaki yol izlenir: UseVisualStyleBackColor doğrudan, BackColor Control'ün setter'ıyla atanır.
            if (control is ButtonBase button && button.Site?.DesignMode == true && color != Color.Empty && ControlBackColorSetter.Value is { } setBase)
            {
                button.UseVisualStyleBackColor = false;
                setBase(button, color);
            }
            else control.BackColor = color;
        }
        catch (ArgumentException)
        {
            // Kontrol saydam arka planı desteklemiyor (örn. TextBox + bg-transparent).
        }
    }

    // Control.BackColor'ın setter'ı sanal olmayan çağrıyla (ButtonBase'in override'ı atlanır); kurulamazsa null.
    private static readonly Lazy<Action<Control, Color>?> ControlBackColorSetter = new Lazy<Action<Control, Color>?>(() =>
    {
        try
        {
            var setter = typeof(Control).GetProperty(nameof(Control.BackColor))!.GetSetMethod()!;
            var method = new System.Reflection.Emit.DynamicMethod("FormWindSetControlBackColor", null, new[] { typeof(Control), typeof(Color) }, typeof(Control).Module, skipVisibility: true);
            var il = method.GetILGenerator();
            il.Emit(System.Reflection.Emit.OpCodes.Ldarg_0);
            il.Emit(System.Reflection.Emit.OpCodes.Ldarg_1);
            il.Emit(System.Reflection.Emit.OpCodes.Call, setter);
            il.Emit(System.Reflection.Emit.OpCodes.Ret);
            return (Action<Control, Color>)method.CreateDelegate(typeof(Action<Control, Color>));
        }
        catch (Exception ex) when (ex is MemberAccessException or NotSupportedException or InvalidOperationException or System.Security.SecurityException)
        {
            return null;
        }
    });

    internal static Font ScaleFont(Font font, float factor) =>
        System.Math.Abs(factor - 1f) < 0.01f ? font : TwFonts.Get(font.FontFamily.Name, font.SizeInPoints * factor, font.Style);

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Control, object> FontRescaleWarned =
        new System.Runtime.CompilerServices.ConditionalWeakTable<Control, object>();

    // In the Designer the font is still given the WinForms way (the AutoScaleDimensions written to Designer.cs must stay the
    // form's own), so an AutoScaleMode.Font container rescales there: worth a warning (once).
    private static void WarnFontRescales(Control control)
    {
        if (control is not ContainerControl { AutoScaleMode: AutoScaleMode.Font } || FontRescaleWarned.TryGetValue(control, out _)) return;
        FontRescaleWarned.Add(control, new object());
        System.Diagnostics.Trace.TraceWarning(
            $"FormWind: font classes on '{control.Name}' ({control.GetType().Name}, AutoScaleMode.Font) make the Designer rescale it and its "
            + "children. Use AutoScaleMode.Dpi, or give the font classes to the children instead.");
    }

    /// <summary>
    /// Sets the font of an AutoScaleMode.Font container without WinForms scaling it and its children to the new font (the
    /// Designer's sizes changed and layout classes had to be turned off). A DPI scaling still pending keeps its factor.
    /// </summary>
    internal static void SetFontKeepingScale(ContainerControl container, Font? font)
    {
        var saved = container.AutoScaleDimensions;
        var before = container.CurrentAutoScaleDimensions;
        container.AutoScaleMode = AutoScaleMode.None;
        if (font is null) container.ResetFont();
        else container.Font = font;
        container.AutoScaleMode = AutoScaleMode.Font;
        if (saved.IsEmpty || before.IsEmpty) return;
        var after = container.CurrentAutoScaleDimensions;
        // Bekleyen ölçek (before / saved) korunur: yeni boyutlar after / (before / saved).
        container.AutoScaleDimensions = new SizeF(after.Width * saved.Width / before.Width, after.Height * saved.Height / before.Height);
    }

    // font null = ResetFont (the inherited font).
    private static void SetFont(Control control, Font? font, bool designMode, bool rescaleFontForms)
    {
        if (!designMode && !rescaleFontForms && control is ContainerControl { AutoScaleMode: AutoScaleMode.Font } container)
        {
            SetFontKeepingScale(container, font);
            return;
        }
        if (designMode) WarnFontRescales(control);
        if (font is null) control.ResetFont();
        else control.Font = font;
    }

    private static void ApplyFont(Control control, TwStyle style, TwOriginal original, Applied applied, TwTheme theme, bool designMode, bool rescaleFontForms)
    {
        if (style.HasFont)
        {
            // Açıkça atanmış özgün font, yakalandığı DPI'dan bu ekranın DPI'ına ölçeklenir (PerMonitorV2'de ekran değişince);
            // ebeveynin fontu zaten bu ekrana göredir. Ebeveyni olmayan (form) kontrolde varsayılan font sistem DPI'ına göredir;
            // WinForms onu ekranın DPI'ına ölçekler, aynısı yapılmazsa her yenileme bu ölçeklemeyi geri alır (DPI'ı farklı
            // monitörde yazı büyük kalır ve font değişimi tüm alt kontrollere yayılıp yerleşimi yeniden çalıştırır).
            var baseFont = original.Font is Font own ? ScaleFont(own, TwDpi.DeviceDpi(control) / (float)original.FontDpi)
                : control.Parent?.Font ?? ScaleFont(Control.DefaultFont, TwDpi.FontScale(control));
            var font = TwFonts.Create(style, baseFont, theme, TwDpi.FontScale(control));
            if (!control.Font.Equals(font)) SetFont(control, font, designMode, rescaleFontForms);
            applied.Font = true;
        }
        else if (applied.Font)
        {
            if (original.Font is Font restore) SetFont(control, ScaleFont(restore, TwDpi.DeviceDpi(control) / (float)original.FontDpi), designMode, rescaleFontForms);
            else SetFont(control, null, designMode, rescaleFontForms);
            applied.Font = false;
        }
    }

    private static void ApplySpacing(Control control, TwStyle style, TwOriginal original, Applied applied, float scale)
    {
        // DesiredPadding atamadan önce güncellenir: AutoSize kontrolde Padding ataması boyutu hemen değiştirir ve
        // SizeChanged'deki yeniden sığdırma eski değeri geri yazmasın.
        if (!style.Padding.IsEmpty)
        {
            var padding = style.Padding.ApplyTo(original.Padding, scale);
            applied.Padding = true;
            applied.DesiredPadding = padding;
            // Butonda ve etikette yazıya sığdırılmış değer yazılır (FitPadding). İstenen değeri yazıp FitPadding'de geri almak her
            // yenilemede (hover, tema) Padding'i iki kez değiştirir ve ebeveynin yerleşimini (tüm kardeşleriyle) iki kez çalıştırır.
            var target = control is ButtonBase || control is Label ? FitToText(control, padding) : padding;
            if (control.Padding != target) control.Padding = target;
        }
        else if (applied.Padding)
        {
            applied.Padding = false;
            applied.DesiredPadding = null;
            control.Padding = original.Padding;
        }

        if (!style.Margin.IsEmpty)
        {
            var margin = style.Margin.ApplyTo(original.Margin, scale);
            applied.Margin = true;
            applied.DesiredMargin = margin;
            if (control.Margin != margin) control.Margin = margin;
        }
        else if (applied.Margin)
        {
            applied.Margin = false;
            applied.DesiredMargin = null;
            control.Margin = original.Margin;
        }
    }

    // Class'lar padding/margin tanımlıyorsa değer başka biri değiştirince geri yazılır. WinForms'un AutoScale'i değerleri
    // FormWind'den sonra ölçekleyebilir; kendi AutoScaleMode'u olan iç içe UserControl'lerde bu, handle oluştuktan sonra da
    // olur (%125'te p-2: 8 → 10 → 12 px). Uygulama kodunun çalışma anındaki atamaları da geri alınır: class'lar o özelliği
    // yönettiği sürece class kazanır (FW001 bu atamaları uyarır). Class'lar kaldırılınca izleme durur. Ekran değişiminde
    // WinForms'un ölçeklemesi bir an geri alınır; ardından DPI yenilemesi yeni ölçekle uygular.
    private static void WatchSpacing(Control control, Applied applied)
    {
        if (applied.SpacingWatched || (!applied.Padding && !applied.Margin)) return;
        applied.SpacingWatched = true;
        control.PaddingChanged += (_, _) =>
        {
            if (applied.DesiredPadding is not Padding desired) return;
            var expected = control is ButtonBase || control is Label ? FitToText(control, desired) : desired;
            if (control.Padding != expected) control.Padding = expected;
        };
        control.MarginChanged += (_, _) =>
        {
            if (applied.DesiredMargin is Padding desired && control.Margin != desired) control.Margin = desired;
        };
    }

    // CSS'te padding kutuyu büyütür; AutoSize kapalı bir buton ya da etikette ise içeriği daraltır. Kalan yükseklik
    // bir satıra yetmezse WinForms yazıyı hiç çizmez (örn. 25 px'lik butona py-2), genişlik yetmezse son harfleri alt
    // satıra kaydırıp kırpar. Padding yazı tek satıra sığacak kadar kısılır; kontrol büyüyünce istenen değere döner.
    private static void FitPadding(Control control, Applied applied)
    {
        if (applied.DesiredPadding is not Padding desired || !(control is ButtonBase || control is Label)) return;

        var fitted = FitToText(control, desired);
        if (control.Padding != fitted) control.Padding = fitted;

        if (applied.FitHooked) return;
        applied.FitHooked = true;
        EventHandler refit = (_, _) =>
        {
            if (applied.DesiredPadding is Padding current)
            {
                var value = FitToText(control, current);
                if (control.Padding != value) control.Padding = value;
            }
        };
        control.SizeChanged += refit;
        control.FontChanged += refit;
        control.TextChanged += refit;
        // Görselin değiştiğini bildiren olay yok; KeePass görseli form yüklenirken atar. Form görünür olunca yeniden ölçülür.
        control.VisibleChanged += refit;
    }

    internal static Padding FitToText(Control control, Padding desired)
    {
        // AutoSize kontrol padding'e göre büyür; ama kenetlendiği (Dock) eksende boyutunu ebeveyn belirler. Bulk Crap
        // Uninstaller'ın sihirbazında Dock=Right, AutoSize butonlar 28 px'te kaldı ve btn'in dikey boşluğu yazıyı kırptı.
        bool fixedWidth = !control.AutoSize || control.Dock is DockStyle.Top or DockStyle.Bottom or DockStyle.Fill;
        bool fixedHeight = !control.AutoSize || control.Dock is DockStyle.Left or DockStyle.Right or DockStyle.Fill;
        if (!fixedWidth && !fixedHeight || string.IsNullOrEmpty(control.Text)) return desired;

        var text = MeasureSingleLine(control);
        // Buton yazıyı kenarlık ve odak çerçevesi kadar içeriden çizer (flat butonda her eksende ~8 px).
        bool button = control is ButtonBase;
        int roomX = control.ClientSize.Width - text.Width - (button ? 8 : 0);
        int roomY = control.ClientSize.Height - Math.Max(text.Height, control.Font.Height) - (button ? 8 : 0);
        // Görsel yazının yanında ya da üstündeyse onun yeri de ayrılır (KeePass'in görselli "Araçlar" butonunda yazı kesiliyordu).
        if (control is ButtonBase { TextImageRelation: not TextImageRelation.Overlay } withImage && ImageSize(withImage) is { IsEmpty: false } image)
        {
            if (withImage.TextImageRelation is TextImageRelation.ImageBeforeText or TextImageRelation.TextBeforeImage) roomX -= image.Width;
            else roomY -= image.Height;
        }
        var (left, right) = fixedWidth ? Shrink(desired.Left, desired.Right, roomX) : (desired.Left, desired.Right);
        var (top, bottom) = fixedHeight ? Shrink(desired.Top, desired.Bottom, roomY) : (desired.Top, desired.Bottom);
        return new Padding(left, top, right, bottom);
    }

    private static Size ImageSize(ButtonBase button)
    {
        if (button.Image != null) return button.Image.Size;
        if (button.ImageList != null && (button.ImageIndex >= 0 || !string.IsNullOrEmpty(button.ImageKey))) return button.ImageList.ImageSize;
        return Size.Empty;
    }

    private static readonly ConditionalWeakTable<Control, TextMeasure> Measures = new ConditionalWeakTable<Control, TextMeasure>();

    // FitToText her Refresh'te (hover, tema geçişi) çağrılır; ölçüm yazı ve font değişmedikçe tekrarlanmaz.
    // Font nesneleri değişmezdir, yeni font yeni nesnedir.
    private static Size MeasureSingleLine(Control control)
    {
        var measure = Measures.GetValue(control, _ => new TextMeasure());
        string text = control.Text;
        var font = control.Font;
        if (!ReferenceEquals(measure.Font, font) || !string.Equals(measure.Text, text, System.StringComparison.Ordinal))
        {
            measure.Size = TextRenderer.MeasureText(text, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.SingleLine);
            measure.Text = text;
            measure.Font = font;
        }
        return measure.Size;
    }

    private sealed class TextMeasure
    {
        public string? Text;
        public Font? Font;
        public Size Size;
    }

    // İki kenarın toplamı room'u aşıyorsa oranlarını koruyarak room'a indirir.
    private static (int First, int Second) Shrink(int first, int second, int room)
    {
        int total = first + second;
        if (total <= room || total == 0) return (first, second);
        room = Math.Max(0, room);
        int shrunk = first * room / total;
        return (shrunk, room - shrunk);
    }

    // Boyutlar geri alınmaz: layout (Anchor/Dock) kontrolü sonradan yeniden boyutlandırmış olabilir.
    // Oransal boyutlar (w-1/2, w-full) yalnızca flex/grid konteyneri içinde, yerleşim motoru tarafından uygulanır.
    private static void ApplySize(Control control, TwStyle style, float scale)
    {
        if (style.Width is { IsPixels: true } width)
        {
            var value = (int)Math.Round(width.Value * scale);
            if (control.Width != value) control.Width = value;
        }
        int? classHeight = style.Height is { IsPixels: true } height ? (int)Math.Round(height.Value * scale) : null;
        // AutoSize çipin boyunu üst yerleşim (FlowLayoutPanel) GetPreferredSize'dan alır; h-* tercih edilen boya da girer.
        if (control is TwChip chip) chip.ClassHeight = classHeight;
        // Tek satırlı kutu yüksekliğini yazısından hesaplar; h-* sonraki font ve boşluk değişimlerinde de kalır.
        if (control is TwTextBox box) box.ClassHeight = classHeight;
        // Ayar satırı kendi boyunu içerikten hesaplar; h-* en küçük yüksekliğidir.
        if (control is TwSettingRow row)
        {
            row.ClassHeight = classHeight;
            return;
        }
        if (classHeight is int pixels && control.Height != pixels) control.Height = pixels;
    }

    private static void ApplyTextAlign(Control control, TwStyle style)
    {
        if (style.TextAlign is not TwTextAlign align) return;

        switch (control)
        {
            case ButtonBase button: button.TextAlign = ToContentAlignment(align, button.TextAlign); break;
            case Label label: label.TextAlign = ToContentAlignment(align, label.TextAlign); break;
            // TextAlign handle'ı yeniden oluşturur; yeniden oluşturma sürerken iç içe başlatılmamalı (bkz. TwBinding.Refresh).
            case TextBox textBox when !textBox.RecreatingHandle: textBox.TextAlign = ToHorizontalAlignment(align); break;
            case TwTextBox twTextBox when !twTextBox.InnerTextBox.RecreatingHandle: twTextBox.InnerTextBox.TextAlign = ToHorizontalAlignment(align); break;
        }
    }

    private static void ApplyCursor(Control control, TwStyle style, TwOriginal original, Applied applied)
    {
        if (style.Cursor is Cursor cursor)
        {
            if (control.Cursor != cursor) control.Cursor = cursor;
            applied.Cursor = true;
        }
        else if (applied.Cursor)
        {
            if (original.Cursor is Cursor restore) control.Cursor = restore;
            else control.ResetCursor();
            applied.Cursor = false;
        }
    }

    // Flat buton hover'da kendi rengini üretir; hesapladığımız renge sabitlenir.
    private static void ApplyFlatButton(Control control, TwStyle style, TwOriginal original, Applied applied, bool highContrast, float scale)
    {
        if (control is not Button button || control is ITwChrome) return;

        if (style.BackColor.HasValue || style.HasChrome)
        {
            button.FlatStyle = FlatStyle.Flat;
            // Yüksek Karşıtlık'ta zemin sistem rengine döner; kenarlıksız düz buton düz yazıya benziyordu (TwButton'daki gibi
            // sistem yazı renginde kenarlık alır).
            button.FlatAppearance.BorderSize = highContrast ? Math.Max(1, (int)Math.Floor(scale)) : 0;
            button.FlatAppearance.BorderColor = highContrast ? SystemColors.ControlText : original.FlatBorderColor;
            button.FlatAppearance.MouseOverBackColor = button.BackColor;
            button.FlatAppearance.MouseDownBackColor = button.BackColor;
            applied.FlatButton = true;
        }
        else if (applied.FlatButton)
        {
            button.FlatStyle = original.FlatStyle ?? FlatStyle.Standard;
            button.FlatAppearance.BorderSize = original.FlatBorderSize ?? 1;
            button.FlatAppearance.BorderColor = original.FlatBorderColor;
            button.FlatAppearance.MouseOverBackColor = Color.Empty;
            button.FlatAppearance.MouseDownBackColor = Color.Empty;
            applied.FlatButton = false;
        }
    }

    private static void ApplyChrome(Control control, TwStyle style, TwApplyContext context, Applied applied, TwTiming timing)
    {
        var chrome = TwChrome.FromStyle(style, context.Scale, context.Theme.DefaultBorderColor);
        var outset = TwOutsetSpec.FromStyle(style, context.Scale);

        // Yüksek Karşıtlık: zemini kalkan butonlar düz metne benzemesin diye kenarlık alır.
        if ((context.State & TwState.HighContrast) != 0 && control is ITwChrome && control is IButtonControl && !chrome.HasBorder)
        {
            float width = Math.Max(1f, context.Scale);
            chrome = new TwChrome(chrome.Radius, width, width, width, width, SystemColors.WindowText);
        }

        Action<TwChrome>? show = control is ITwChrome owner ? owner.SetChrome
            : (style.HasChrome || style.HasGradient || TwDecorator.IsAttached(control)) && SupportsDecoration(control) ? TwDecorator.For(control).Update
            : null;
        if (show != null) ShowChrome(control, chrome, applied, timing.Animates(TwTransitionProperty.Colors) ? timing : TwTiming.None, show);

        // Gölge ve halka ebeveyn tarafından çizilir; native kontrollerde de çalışır (TextBox'ın focus halkası gibi).
        // TextBox kendi kenarlığını çizer ve Paint olayı çalışmaz: native kenarlık kapatılır, class'ların kenarlığı ve
        // köşesi ebeveynde, kontrolün etrafına (zemin rengiyle doldurulmuş bir çerçeve olarak) çizilir.
        if (control is TextBoxBase textBox && control is not ITwChrome)
        {
            // BorderStyle değişimi handle'ı yeniden oluşturur; yeniden oluşturma sürerken ertelenir (bkz. TwBinding.Refresh).
            bool canRecreate = !textBox.RecreatingHandle;
            // frame-inside: çerçeve ebeveyne değil kutunun kendi kenar alanına çizilir (Designer'da dışarıda kalır: AutoSize
            // ve yükseklik değişimi Designer.cs'e yazılırdı).
            bool inside = chrome.HasBorder && style.FrameInside == true && !context.DesignMode;
            if (chrome.HasBorder)
            {
                if (canRecreate)
                {
                    applied.NativeBorder ??= textBox.BorderStyle;
                    if (textBox.BorderStyle != BorderStyle.None) textBox.BorderStyle = BorderStyle.None;
                }
                if (inside) TwInsideFrame.Attach(textBox, chrome, FrameGap * context.Scale);
                else outset = outset.WithFrame(chrome, FrameGap * context.Scale);
            }
            else if (applied.NativeBorder is BorderStyle restore && canRecreate)
            {
                textBox.BorderStyle = restore;
                applied.NativeBorder = null;
            }
            if (!inside) TwInsideFrame.Detach(textBox);
        }

        // DropDownList ComboBox'ın kapalı kutusu tümüyle FormWind tarafından çizilir (kenarlık, köşe, ok). Koyu bir zemin de
        // yeterlidir: temalı kutu BackColor'ı yok sayar ve etkinken de devre dışıyken de açık kalırdı; kenarlık class'larda
        // yoksa zeminle yazının arasından 1 px'lik bir kenarlık çizilir.
        if (control is ComboBox combo)
        {
            if (TwComboPainter.Supports(combo) && (chrome.HasBorder || chrome.Radius > 0)) TwComboPainter.Attach(combo, chrome);
            else if (TwComboPainter.Supports(combo) && !context.DesignMode && style.BackColor is Color { A: 255 } comboBack && IsDark(comboBack))
                TwComboPainter.Attach(combo, DefaultComboChrome(comboBack, style.ForeColor ?? combo.ForeColor, context.Scale, chrome.Radius));
            else TwComboPainter.Detach(combo);
        }

        if (style.HasOutset || !outset.IsEmpty || TwOutset.IsAttached(control))
            TwOutset.For(control).Update(outset, timing.Animates(TwTransitionProperty.Shadow) ? timing : TwTiming.None);
    }

    // Kenarlık rengi transition-colors ile geçer; kalınlık, köşe ve gradyan hemen yeni değerini alır. Geçiş, o an gösterilen
    // renkten başlar (önceki geçiş sürüyorsa onun ara renginden).
    private static void ShowChrome(Control control, TwChrome chrome, Applied applied, TwTiming timing, Action<TwChrome> show)
    {
        var shown = applied.Chrome;
        // Geçiş aynı hedefe sürüyorsa (hover sırasında yenileme) baştan başlatılmaz.
        if (shown is TwChrome current && current.WithBorderColor(chrome.BorderColor).Equals(chrome)
            && TwAnimator.TryGetTarget(control, TwColorChannel.Border, out var target) && target.ToArgb() == chrome.BorderColor.ToArgb())
            return;
        bool animate = shown is TwChrome previous && previous.HasBorder && chrome.HasBorder
                       && previous.BorderColor.ToArgb() != chrome.BorderColor.ToArgb() && timing.TotalMs > 0 && TwMotion.CanAnimate(control);
        if (!animate)
        {
            TwAnimator.Cancel(control, TwColorChannel.Border);
            applied.Chrome = chrome;
            show(chrome);
            return;
        }
        TwAnimator.Animate(control, TwColorChannel.Border, shown!.Value.BorderColor, chrome.BorderColor, timing, color =>
        {
            var frame = chrome.WithBorderColor(color);
            applied.Chrome = frame;
            show(frame);
        });
    }

    /// <summary>Space between a native TextBox frame and its text (96 DPI pixels).</summary>
    internal const float FrameGap = 3f;

    // Native çizilen kontrollerde Paint olayı çalışmaz; Form'da Region başlık çubuğunu keser.
    private static bool SupportsDecoration(Control control) =>
        !(control is Form
          || control is TextBoxBase
          || control is ComboBox
          || control is ListBox
          || control is DateTimePicker
          || control is UpDownBase
          || control is ListView
          || control is TreeView);

    private static ContentAlignment ToContentAlignment(TwTextAlign align, ContentAlignment current)
    {
        int row = ((int)current & 0x7) != 0 ? 1 : ((int)current & 0x70) != 0 ? 16 : 256;
        int column = align == TwTextAlign.Left ? 1 : align == TwTextAlign.Center ? 2 : 4;
        return (ContentAlignment)(row * column);
    }

    private static HorizontalAlignment ToHorizontalAlignment(TwTextAlign align) =>
        align == TwTextAlign.Left ? HorizontalAlignment.Left
        : align == TwTextAlign.Center ? HorizontalAlignment.Center
        : HorizontalAlignment.Right;

    private sealed class Applied
    {
        public readonly ChannelState Back = new ChannelState();
        public readonly ChannelState Fore = new ChannelState();
        public bool Font;
        public bool Padding;
        public bool Margin;
        public bool Cursor;
        public bool FlatButton;
        /// <summary>Original border of a TextBox with a painted frame; <c>null</c> = no frame.</summary>
        public BorderStyle? NativeBorder;
        public bool Hidden;
        /// <summary>The chrome last shown (an intermediate border color during a transition).</summary>
        public TwChrome? Chrome;
        public Padding? DesiredPadding;
        public Padding? DesiredMargin;
        public bool FitHooked;
        public bool SpacingWatched;
    }

    private sealed class ChannelState
    {
        /// <summary>Renk class'lardan geliyor.</summary>
        public bool Applied;
        /// <summary>FormWind has touched this channel at least once; <see cref="Left"/> is valid.</summary>
        public bool Tracked;
        /// <summary>The explicit value FormWind left behind; <c>null</c> = left to inheritance.</summary>
        public Color? Left;
        /// <summary>Application code changed the color; the classes do not touch this channel.</summary>
        public bool Overridden;

        // Kanal yeniden FormWind'e geçer; kontrolün o anki değeri (uygulamanın ya da FormWind'in atadığı) yeni başlangıçtır,
        // yoksa bir sonraki uygulamada değişiklik sayılırdı.
        public void Rebase(Control control, bool back)
        {
            Overridden = false;
            Tracked = true;
            Left = TwOriginal.IsExplicit(control, back ? nameof(Control.BackColor) : nameof(Control.ForeColor))
                ? (back ? control.BackColor : control.ForeColor)
                : null;
        }
    }
}
