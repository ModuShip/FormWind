using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace FormWind.Showcase
{
    /// <summary>
    /// Bileşen galerisi: her kontrol bir kartta, adı ve verilen class'larıyla; sağ üstteki anahtar açık ve koyu temayı değiştirir
    /// (<c>--gallery</c>). Kontrolü adıyla bilmeyen geliştirici aradığını burada görerek bulur.
    /// </summary>
    public sealed class GalleryForm : Form
    {
        private const int CardWidth = 372, ContentWidth = 340;

        private readonly TailwindProvider _tw;
        private readonly TwSwitch _dark;
        private readonly FlowLayoutPanel _cards;

        public GalleryForm()
        {
            _tw = new TailwindProvider();
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "FormWind galeri";
            Font = new Font("Segoe UI", 9f);
            ClientSize = new Size(1200, 1180);
            StartPosition = FormStartPosition.CenterScreen;

            var header = new TwPageHeader { Dock = DockStyle.Top, Title = "Galeri", Subtitle = "Kontroller ve class'ları" };
            _dark = new TwSwitch { AutoSize = true, Text = "Koyu" };
            _dark.CheckedChanged += (_, _) => _tw.DarkMode = _dark.Checked;
            header.Controls.Add(_dark);
            _cards = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(8) };
            Controls.Add(_cards);
            Controls.Add(header);

            _tw.SetClasses(this, "bg-surface-50 dark:bg-surface-950 text-surface-900 dark:text-surface-50");
            _tw.SetClasses(header, "page-header p-4");
            _tw.SetClasses(_cards, "bg-surface-50 dark:bg-surface-950");
            _tw.SetClasses(_dark, "toggle");
            foreach (var (name, classes, control) in Examples()) AddCard(name, classes, control);
            ResumeLayout(true);
        }

        public bool DarkMode
        {
            get => _dark.Checked;
            set => _dark.Checked = value;
        }

        private void AddCard(string name, string classes, Control control)
        {
            var card = new TwPanel { Width = CardWidth, Margin = new Padding(8) };
            var title = new Label { AutoSize = true, Text = name, Location = new Point(16, 12) };
            control.Location = new Point(16, 40);
            if (control is not TwTextBlock) control.AccessibleName = name;
            var caption = new Label { AutoSize = true, Text = classes, MaximumSize = new Size(ContentWidth, 0), Location = new Point(16, 0) };
            card.Controls.AddRange(new[] { title, control, caption });
            _cards.Controls.Add(card);

            _tw.SetClasses(card, "bg-white dark:bg-surface-900 border border-surface-200 dark:border-surface-700 rounded-lg");
            _tw.SetClasses(title, "text-sm font-semibold");
            _tw.SetClasses(caption, "text-xs font-mono text-surface-500 dark:text-surface-400");
            _tw.SetClasses(control, classes);
            // Yükseklik class'lardan sonra bellidir.
            caption.Top = control.Bottom + 10;
            card.Height = caption.Bottom + 12;
        }

        private static IEnumerable<(string Name, string Classes, Control Control)> Examples()
        {
            yield return ("TwButton", "btn-primary", new TwButton { Text = "Kaydet", AutoSize = true });
            yield return ("TwTextBox", "input h-[36px]", new TwTextBox { Text = "Metin", Width = 220 });
            yield return ("TwSelect", "select", MachineSelect());
            yield return ("TwNumberBox", "input", new TwNumberBox { Value = 12, ButtonLayout = TwNumberBoxLayout.Stepper, Width = 140 });
            yield return ("TwDatePicker", "input", new TwDatePicker { Value = new DateTime(2026, 10, 15), Width = 180 });
            yield return ("TwPeriodPicker", "select", new TwPeriodPicker { Width = 220 });
            yield return ("TwCheckBox", "toggle", new TwCheckBox { Text = "Onaylandı", Checked = true, AutoSize = true });
            yield return ("TwSwitch", "toggle", new TwSwitch { Text = "Bildirim", Checked = true, AutoSize = true });
            yield return ("TwSlider", "range", new TwSlider { Value = 60, Size = new Size(220, 24) });
            yield return ("TwProgress", "accent-primary-600 fill-surface-200 dark:fill-surface-700 rounded-full", new TwProgress { Value = 65, Size = new Size(220, 8) });
            yield return ("TwTabStrip", "text-surface-600 fill-surface-100 selected:bg-white selected:text-surface-900 dark:text-surface-300 dark:fill-surface-800 dark:selected:bg-surface-600 dark:selected:text-white", Tabs());
            yield return ("TwPager", "text-sm item:rounded-md", new TwPager { TotalItems = 240, PageSize = 20, AutoSize = true });
            yield return ("TwChip (KeepDotWhenChecked)", "chip checked:bg-primary-600",
                new TwChip { Text = "Mekanik", DotColor = Color.Orange, Checkable = true, Checked = true, KeepDotWhenChecked = true });
            yield return ("TwInfoTip", "text-surface-500 dark:text-surface-400", new TwInfoTip { Title = "OEE", Description = "Kullanılabilirlik × performans × kalite" });
            yield return ("TwStat", "stat", new TwStat
            {
                Title = "Duruş", Value = "412", Unit = "dk", Delta = -0.08, PositiveIsGood = false, Caption = "geçen haftaya göre",
                Trend = new[] { 520.0, 480, 505, 450, 412 }, Size = new Size(ContentWidth, 110),
            });
            yield return ("TwTextBlock", "text-sm label:font-semibold hint:text-surface-500 dark:hint:text-surface-400 gap-2", TextBlock());
            yield return ("TwTimeline (Lane, ShowIntervals)", "chart accent-primary-600", Timeline());
            yield return ("TwHeatmap (toplamlar, IsDimmed)", "chart accent-primary-600", Heatmap());
            yield return ("TwChart (StackedBar100)", "chart", Chart());
            yield return ("TwRingChart", "chart", Rings());
            yield return ("TwStepper", "chart accent-primary-600", Stepper());
        }

        private static TwSelect MachineSelect()
        {
            var select = new TwSelect { Width = 180, SizeToSelection = false };
            select.Items.AddRange(new[] { "Hat 1", "Hat 2", "Hat 3" });
            select.SelectedIndex = 0;
            return select;
        }

        private static TwTabStrip Tabs()
        {
            var tabs = new TwTabStrip { AutoSize = true, Variant = TwTabVariant.Segmented };
            foreach (var text in new[] { "Gün", "Hafta", "Ay" }) tabs.Tabs.Add(text);
            return tabs;
        }

        private static TwTextBlock TextBlock()
        {
            var block = new TwTextBlock { Width = ContentWidth };
            block.Paragraphs.Add("MTBF", TwTextParagraphKind.Heading);
            block.Paragraphs.Add("Aynı makinenin iki arızası arasındaki ortalama süre; planlı duruşlar hariç.");
            block.Paragraphs.Add("Birim: saat", TwTextParagraphKind.Muted);
            return block;
        }

        private static TwTimeline Timeline()
        {
            var timeline = new TwTimeline { Size = new Size(ContentWidth, 230), ValueFormat = "0 'dk'", ShowIntervals = true };
            var start = new DateTime(2026, 9, 1);
            var events = new[] { (0, 22, "Eksen-3"), (9, 31, "Soğutma"), (14, 12, "Eksen-3"), (24, 40, "Soğutma"), (29, 18, "Eksen-3") };
            foreach (var (day, minutes, lane) in events)
                timeline.Items.Add(new TwTimelineEvent(start.AddDays(day), minutes, "DR-" + (24410 + day)) { Lane = lane });
            return timeline;
        }

        private static TwHeatmap Heatmap()
        {
            var heatmap = new TwHeatmap { Size = new Size(ContentWidth, 230), ShowRowTotals = true, ShowColumnTotals = true, ShowValues = true };
            heatmap.SetData(new[] { "Hat 1", "Hat 2", "Hat 3" }, new[] { "Pzt", "Sal", "Çar", "Per", "Cum" },
                new double[,] { { 12, 40, 8, 25, 31 }, { 5, 95, 30, 18, 44 }, { 22, 10, 61, 37, 9 } });
            heatmap.IsDimmed = (_, column) => column is 0 or 4;
            return heatmap;
        }

        private static TwChart Chart()
        {
            var chart = new TwChart { Kind = TwChartKind.StackedBar100, Size = new Size(ContentWidth, 170) };
            chart.SetData(new[] { "A", "B", "C" }, new TwChartSeries("Planlı", new[] { 30.0, 45, 20 }), new TwChartSeries("Plansız", new[] { 70.0, 40, 35 }));
            return chart;
        }

        private static TwRingChart Rings()
        {
            var rings = new TwRingChart { Size = new Size(ContentWidth, 170), CenterText = "71,4", CenterLabel = "OEE %" };
            rings.SetData(("Kullanılabilirlik", 82.1), ("Performans", 91.3), ("Kalite", 95.2));
            return rings;
        }

        private static TwStepper Stepper()
        {
            var stepper = new TwStepper { Size = new Size(ContentWidth, 170) };
            foreach (var text in new[] { "Operatör girişi", "Amir onayı", "Kapanış" }) stepper.Steps.Add(new TwStep(text));
            stepper.SetCurrent(1);
            return stepper;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _tw.Dispose();
            base.Dispose(disposing);
        }
    }
}
