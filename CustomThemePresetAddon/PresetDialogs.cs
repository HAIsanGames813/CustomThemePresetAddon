using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using YukkuriMovieMaker.Commons;

namespace CustomThemePresetAddon
{
    internal static class PresetDialogs
    {
        public sealed class ExportCandidate(string displayName, ThemePreset preset, bool isChecked = false) : Bindable
        {
            private bool isChecked = isChecked;

            public string DisplayName { get; } = displayName;
            public ThemePreset Preset { get; } = preset;

            public bool IsChecked
            {
                get => isChecked;
                set => Set(ref isChecked, value);
            }
        }

        public static string? ShowNameInputDialog(
            Window? owner,
            string title,
            string prompt,
            string initialText,
            string confirmButtonText)
        {
            var dialog = CreateBaseDialog(owner, title, width: 360);

            var root = new StackPanel { Margin = new Thickness(16) };
            root.Children.Add(new TextBlock
            {
                Text = prompt,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8),
            });

            var textBox = new TextBox
            {
                Text = initialText,
                Padding = new Thickness(6, 4, 6, 4),
                Margin = new Thickness(0, 0, 0, 14),
            };
            root.Children.Add(textBox);

            var okButton = new Button
            {
                Content = confirmButtonText,
                Width = 85,
                Margin = new Thickness(0, 0, 8, 0),
                IsDefault = true,
            };
            var cancelButton = new Button
            {
                Content = "キャンセル",
                Width = 85,
                IsCancel = true,
            };

            string? result = null;
            okButton.Click += (_, _) =>
            {
                var trimmed = textBox.Text.Trim();
                if (string.IsNullOrEmpty(trimmed))
                {
                    MessageBox.Show(dialog, "プリセット名を入力してください。", title,
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    textBox.Focus();
                    return;
                }

                result = trimmed;
                dialog.DialogResult = true;
            };

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
            };
            buttons.Children.Add(okButton);
            buttons.Children.Add(cancelButton);
            root.Children.Add(buttons);

            dialog.Content = root;
            dialog.Loaded += (_, _) =>
            {
                textBox.Focus();
                textBox.SelectAll();
            };

            return dialog.ShowDialog() == true ? result : null;
        }

        public static IReadOnlyList<ExportCandidate>? ShowExportSelectionDialog(
            Window? owner,
            IReadOnlyList<ExportCandidate> candidates)
        {
            var dialog = CreateBaseDialog(owner, "エクスポートするプリセットを選択", width: 400);

            var root = new StackPanel { Margin = new Thickness(16) };
            root.Children.Add(new TextBlock
            {
                Text = "エクスポートするプリセットを選択してください（複数選択可・ダブルクリックで切替）：",
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8),
            });

            var listBox = new ListBox
            {
                ItemsSource = candidates,
                Height = 220,
                Margin = new Thickness(0, 0, 0, 14),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                ItemTemplate = CreateExportItemTemplate(),
            };
            root.Children.Add(listBox);

            var exportButton = new Button
            {
                Content = "エクスポート",
                Width = 95,
                Margin = new Thickness(0, 0, 8, 0),
                IsDefault = true,
            };
            var cancelButton = new Button
            {
                Content = "キャンセル",
                Width = 85,
                IsCancel = true,
            };

            IReadOnlyList<ExportCandidate>? result = null;
            exportButton.Click += (_, _) =>
            {
                var checkedItems = candidates.Where(c => c.IsChecked).ToList();
                if (checkedItems.Count == 0)
                {
                    MessageBox.Show(
                        dialog,
                        "エクスポートするプリセットを1つ以上選択してください。",
                        "エクスポート",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                    return;
                }

                result = checkedItems;
                dialog.DialogResult = true;
            };

            listBox.MouseDoubleClick += (_, e) =>
            {
                if (e.OriginalSource is not DependencyObject dep)
                {
                    return;
                }

                // CheckBox clicks already toggle IsChecked directly.
                if (FindVisualAncestor<CheckBox>(dep) is not null)
                {
                    return;
                }

                if (ItemsControl.ContainerFromElement(listBox, dep) is ListBoxItem item &&
                    item.DataContext is ExportCandidate candidate)
                {
                    candidate.IsChecked = !candidate.IsChecked;
                    e.Handled = true;
                }
            };

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
            };
            buttons.Children.Add(exportButton);
            buttons.Children.Add(cancelButton);
            root.Children.Add(buttons);

            dialog.Content = root;
            dialog.Loaded += (_, _) =>
            {
                var firstChecked = candidates.FirstOrDefault(c => c.IsChecked);
                if (firstChecked is not null)
                {
                    listBox.SelectedItem = firstChecked;
                    listBox.ScrollIntoView(firstChecked);
                }
                listBox.Focus();
            };

            return dialog.ShowDialog() == true ? result : null;
        }

        private static DataTemplate CreateExportItemTemplate()
        {
            var template = new DataTemplate(typeof(ExportCandidate));

            var panelFactory = new FrameworkElementFactory(typeof(DockPanel));
            panelFactory.SetValue(Panel.BackgroundProperty, Brushes.Transparent);
            panelFactory.SetValue(FrameworkElement.MarginProperty, new Thickness(2, 3, 2, 3));

            var checkBoxFactory = new FrameworkElementFactory(typeof(CheckBox));
            checkBoxFactory.SetValue(DockPanel.DockProperty, Dock.Left);
            checkBoxFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            checkBoxFactory.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 8, 0));
            checkBoxFactory.SetBinding(
                ToggleButton.IsCheckedProperty,
                new Binding(nameof(ExportCandidate.IsChecked)) { Mode = BindingMode.TwoWay });

            var textFactory = new FrameworkElementFactory(typeof(TextBlock));
            textFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            textFactory.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            textFactory.SetBinding(
                TextBlock.TextProperty,
                new Binding(nameof(ExportCandidate.DisplayName)));

            panelFactory.AppendChild(checkBoxFactory);
            panelFactory.AppendChild(textFactory);
            template.VisualTree = panelFactory;
            return template;
        }

        private static T? FindVisualAncestor<T>(DependencyObject? current) where T : DependencyObject
        {
            while (current is not null)
            {
                if (current is T match)
                {
                    return match;
                }
                current = VisualTreeHelper.GetParent(current);
            }
            return null;
        }

        private static Window CreateBaseDialog(Window? owner, string title, double width)
        {
            var dialog = new Window
            {
                Title = title,
                Width = width,
                SizeToContent = SizeToContent.Height,
                ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false,
                WindowStartupLocation = owner is not null
                    ? WindowStartupLocation.CenterOwner
                    : WindowStartupLocation.CenterScreen,
            };

            if (owner is not null)
            {
                dialog.Owner = owner;
            }

            if (Application.Current?.TryFindResource("Color900") is Color bgColor)
            {
                dialog.Background = new SolidColorBrush(bgColor);
            }
            else if (owner?.Background is not null && owner.Background != Brushes.Transparent)
            {
                dialog.Background = owner.Background;
            }

            if (Application.Current?.TryFindResource("ForegroundColor") is Color fgColor)
            {
                dialog.Foreground = new SolidColorBrush(fgColor);
            }
            else if (owner?.Foreground is not null)
            {
                dialog.Foreground = owner.Foreground;
            }

            return dialog;
        }
    }
}
