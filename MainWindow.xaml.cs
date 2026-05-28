using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace RichEditPro
{
    public partial class MainWindow : Window
    {
        private bool _suppressEvents = false;
        private int  _tabCounter     = 0;

        // ── Локалізація ───────────────────────────────────────────────
        private string _lang = "uk";

        private static readonly Dictionary<string, Dictionary<string, string>> _i18n = new()
        {
            ["uk"] = new() { ["Words"] = "Слів", ["Chars"] = "Символів", ["NewDoc"] = "Новий документ", ["Lang"] = "Мова: Українська" },
            ["en"] = new() { ["Words"] = "Words", ["Chars"] = "Chars",   ["NewDoc"] = "New Document",    ["Lang"] = "Language: English"  },
            ["de"] = new() { ["Words"] = "Wörter",["Chars"] = "Zeichen", ["NewDoc"] = "Neues Dokument",  ["Lang"] = "Sprache: Deutsch"   },
            ["pl"] = new() { ["Words"] = "Słów",  ["Chars"] = "Znaków",  ["NewDoc"] = "Nowy dokument",   ["Lang"] = "Język: Polski"      },
        };

        private string T(string key) =>
            _i18n.TryGetValue(_lang, out var d) && d.TryGetValue(key, out var v) ? v : key;

        // ─────────────────────────────────────────────────────────────
        public MainWindow()
        {
            InitializeComponent();

            // Заповнити шрифти
            cmbFontFamily.ItemsSource = Fonts.SystemFontFamilies
                .OrderBy(f => f.Source)
                .Select(f => f.Source)
                .ToList();

            // Заповнити розміри
            cmbFontSize.ItemsSource = new List<double>
                { 8, 9, 10, 11, 12, 14, 16, 18, 20, 22, 24, 26, 28, 36, 48, 72 };

            AddNewTab();
        }

        // ── Отримати активний RichTextBox ─────────────────────────────
        private RichTextBox? ActiveRtb =>
            tabControl.SelectedItem is TabItem { Content: RichTextBox rtb } ? rtb : null;

        // ── Нова вкладка ──────────────────────────────────────────────
        private TabItem AddNewTab(string title = "", string rtfPath = "")
        {
            _tabCounter++;
            string name = string.IsNullOrEmpty(title)
                ? $"{T("NewDoc")} {_tabCounter}"
                : title;

            var rtb = new RichTextBox
            {
                FontFamily = new FontFamily("Segoe UI"),
                FontSize   = 14,
                Padding    = new Thickness(20),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                AcceptsReturn = true,
                AcceptsTab    = true,
            };

            // Завантажити RTF якщо вказано
            if (!string.IsNullOrEmpty(rtfPath) && File.Exists(rtfPath))
            {
                using var fs = new FileStream(rtfPath, FileMode.Open, FileAccess.Read);
                new TextRange(rtb.Document.ContentStart, rtb.Document.ContentEnd)
                    .Load(fs, DataFormats.Rtf);
            }

            rtb.SelectionChanged += RtbEditor_SelectionChanged;
            rtb.TextChanged      += RtbEditor_TextChanged;

            // Заголовок з кнопкою закрити
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center });
            var closeBtn = new Button
            {
                Content    = " ✕ ",
                Padding    = new Thickness(2, 0, 2, 0),
                Margin     = new Thickness(4, 0, 0, 0),
                Background = Brushes.Transparent,
                BorderBrush= Brushes.Transparent,
                Cursor     = Cursors.Hand,
                FontSize   = 10,
            };

            var tab = new TabItem { Header = sp, Content = rtb, Tag = name };
            closeBtn.Click += (_, _) => CloseTabItem(tab);
            sp.Children.Add(closeBtn);

            tabControl.Items.Add(tab);
            tabControl.SelectedItem = tab;
            rtb.Focus();
            return tab;
        }

        private void CloseTabItem(TabItem tab)
        {
            if (tabControl.Items.Count == 1)
                AddNewTab();
            tabControl.Items.Remove(tab);
        }

        // ── Команди ───────────────────────────────────────────────────
        private void New_Executed(object sender, ExecutedRoutedEventArgs e)
            => AddNewTab();

        private void Close_Executed(object sender, ExecutedRoutedEventArgs e)
        {
            if (tabControl.SelectedItem is TabItem tab)
                CloseTabItem(tab);
        }

        private void Open_Executed(object sender, ExecutedRoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Filter = "Rich Text Format (*.rtf)|*.rtf|Текстові файли (*.txt)|*.txt|Усі файли (*.*)|*.*"
            };
            if (dlg.ShowDialog() != true) return;

            string ext  = Path.GetExtension(dlg.FileName).ToLower();
            string name = Path.GetFileName(dlg.FileName);

            if (ext == ".rtf")
            {
                var tab = AddNewTab(name, dlg.FileName);
                tab.Tag = dlg.FileName;
            }
            else
            {
                var tab = AddNewTab(name);
                var rtb = (RichTextBox)tab.Content;
                string text = File.ReadAllText(dlg.FileName);
                rtb.Document.Blocks.Clear();
                rtb.Document.Blocks.Add(new Paragraph(new Run(text)));
                tab.Tag = dlg.FileName;
            }
        }

        private void Save_Executed(object sender, ExecutedRoutedEventArgs e)
        {
            var rtb = ActiveRtb;
            if (rtb == null) return;

            if (tabControl.SelectedItem is not TabItem tab) return;
            string path = tab.Tag as string ?? "";

            // Якщо шлях не виглядає як реальний файл — показати діалог
            if (!Path.IsPathRooted(path))
            {
                var dlg = new SaveFileDialog
                {
                    Filter = "Rich Text Format (*.rtf)|*.rtf|Текстові файли (*.txt)|*.txt"
                };
                if (dlg.ShowDialog() != true) return;
                path    = dlg.FileName;
                tab.Tag = path;
                if (tab.Header is StackPanel sp && sp.Children[0] is TextBlock tb)
                    tb.Text = Path.GetFileName(path);
            }

            string fmt = Path.GetExtension(path).ToLower() == ".rtf"
                ? DataFormats.Rtf : DataFormats.Text;

            using var fs = new FileStream(path, FileMode.Create);
            new TextRange(rtb.Document.ContentStart, rtb.Document.ContentEnd)
                .Save(fs, fmt);

            sbFilename.Text = Path.GetFileName(path);
        }

        private void Exit_Click(object sender, RoutedEventArgs e)
            => Application.Current.Shutdown();

        // ── Вставка зображення ────────────────────────────────────────
        private void InsertImage_Click(object sender, RoutedEventArgs e)
        {
            var rtb = ActiveRtb;
            if (rtb == null) return;

            var dlg = new OpenFileDialog
            {
                Title  = "Вставити зображення",
                Filter = "Зображення (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif|Усі файли (*.*)|*.*"
            };
            if (dlg.ShowDialog() != true) return;

            try
            {
                var bitmap = new BitmapImage(new System.Uri(dlg.FileName));

                // Масштабування: не більше 500px по ширині
                double w = bitmap.PixelWidth;
                double h = bitmap.PixelHeight;
                if (w > 500) { h = h * 500 / w; w = 500; }

                var img = new System.Windows.Controls.Image
                {
                    Source  = bitmap,
                    Width   = w,
                    Height  = h,
                    Stretch = System.Windows.Media.Stretch.Uniform,
                };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);

                // Вставляємо у позицію каретки
                new InlineUIContainer(img, rtb.CaretPosition);
            }
            catch (System.Exception ex)
            {
                MessageBox.Show("Помилка вставки зображення:\n" + ex.Message,
                    "Помилка", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        // ── Вирівнювання ──────────────────────────────────────────────
        private void AlignLeft_Click(object sender, RoutedEventArgs e)
            => ApplyAlignment(TextAlignment.Left);
        private void AlignCenter_Click(object sender, RoutedEventArgs e)
            => ApplyAlignment(TextAlignment.Center);
        private void AlignRight_Click(object sender, RoutedEventArgs e)
            => ApplyAlignment(TextAlignment.Right);
        private void AlignJustify_Click(object sender, RoutedEventArgs e)
            => ApplyAlignment(TextAlignment.Justify);

        private void ApplyAlignment(TextAlignment align)
        {
            var rtb = ActiveRtb;
            if (rtb == null) return;

            // Застосовуємо до всіх параграфів у виділенні
            var selStart = rtb.Selection.Start.Paragraph;
            var selEnd   = rtb.Selection.End.Paragraph;

            Block? b = selStart;
            while (b != null)
            {
                if (b is Paragraph p) p.TextAlignment = align;
                if (b == selEnd) break;
                b = b.NextBlock;
            }

            RefreshAlignButtons(align);
        }

        private void RefreshAlignButtons(TextAlignment align)
        {
            btnAlignLeft.IsChecked    = align == TextAlignment.Left;
            btnAlignCenter.IsChecked  = align == TextAlignment.Center;
            btnAlignRight.IsChecked   = align == TextAlignment.Right;
            btnAlignJustify.IsChecked = align == TextAlignment.Justify;
        }

        // ── Шрифти ────────────────────────────────────────────────────
        private void cmbFontFamily_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressEvents) return;
            var rtb = ActiveRtb;
            if (rtb == null || cmbFontFamily.SelectedItem == null) return;
            rtb.Selection.ApplyPropertyValue(
                TextElement.FontFamilyProperty,
                new FontFamily(cmbFontFamily.SelectedItem.ToString()!));
            rtb.Focus();
        }

        private void cmbFontSize_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_suppressEvents) return;
            var rtb = ActiveRtb;
            if (rtb == null) return;
            if (double.TryParse(cmbFontSize.Text, out double sz) && sz > 0)
            {
                rtb.Selection.ApplyPropertyValue(TextElement.FontSizeProperty, sz);
                rtb.Focus();
            }
        }

        // ── Оновлення стану тулбару при зміні виділення ──────────────
        private void RtbEditor_SelectionChanged(object sender, RoutedEventArgs e)
        {
            var rtb = ActiveRtb;
            if (rtb == null) return;

            _suppressEvents = true;

            // Bold
            var fw = rtb.Selection.GetPropertyValue(TextElement.FontWeightProperty);
            btnBold.IsChecked =
                fw != DependencyProperty.UnsetValue && fw.Equals(FontWeights.Bold);

            // Italic
            var fs = rtb.Selection.GetPropertyValue(TextElement.FontStyleProperty);
            btnItalic.IsChecked =
                fs != DependencyProperty.UnsetValue && fs.Equals(FontStyles.Italic);

            // Underline
            var td = rtb.Selection.GetPropertyValue(Inline.TextDecorationsProperty);
            btnUnderline.IsChecked =
                td != DependencyProperty.UnsetValue && td.Equals(TextDecorations.Underline);

            // FontFamily
            var ff = rtb.Selection.GetPropertyValue(TextElement.FontFamilyProperty);
            if (ff != DependencyProperty.UnsetValue && ff is FontFamily fontFamily)
            {
                var match = cmbFontFamily.Items.Cast<string>()
                    .FirstOrDefault(f => f.Equals(fontFamily.Source, System.StringComparison.OrdinalIgnoreCase));
                cmbFontFamily.SelectedItem = match;
            }

            // FontSize
            var fz = rtb.Selection.GetPropertyValue(TextElement.FontSizeProperty);
            if (fz != DependencyProperty.UnsetValue)
                cmbFontSize.Text = ((double)fz).ToString("0");

            // Alignment
            var para = rtb.Selection.Start.Paragraph;
            if (para != null)
                RefreshAlignButtons(para.TextAlignment);

            _suppressEvents = false;
        }

        // ── Лічильник слів і символів ─────────────────────────────────
        private void RtbEditor_TextChanged(object sender, TextChangedEventArgs e)
        {
            var rtb = ActiveRtb;
            if (rtb == null) return;

            string text = new TextRange(
                rtb.Document.ContentStart,
                rtb.Document.ContentEnd).Text;

            int words = string.IsNullOrWhiteSpace(text)
                ? 0
                : text.Trim().Split(new[] { ' ', '\n', '\r', '\t' },
                    System.StringSplitOptions.RemoveEmptyEntries).Length;

            int chars = text.Replace("\r", "").Replace("\n", "").Length;

            sbWords.Text = $"{T("Words")}: {words}";
            sbChars.Text = $"{T("Chars")}: {chars}";
        }

        private void tabControl_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (tabControl.SelectedItem is TabItem tab)
                sbFilename.Text = tab.Tag as string ?? T("NewDoc");
        }

        // ── Вибір мови інтерфейсу ─────────────────────────────────────
        private void Lang_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem { Tag: string tag })
            {
                _lang = tag;
                sbLang.Text  = T("Lang");
                sbWords.Text = $"{T("Words")}: 0";
                sbChars.Text = $"{T("Chars")}: 0";
            }
        }
    }
}
