using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CustomThemePresetAddon.Setting;
using YukkuriMovieMaker.Commons;

namespace CustomThemePresetAddon
{
    public partial class PresetListEditorWindow : Window
    {
        public sealed class EditablePresetRow : Bindable
        {
            private string editingName;

            public ThemePreset Preset { get; }

            public string EditingName
            {
                get => editingName;
                set => Set(ref editingName, value ?? string.Empty);
            }

            public string IconColorLabel => string.Equals(Preset.IconColor, "Dark", StringComparison.OrdinalIgnoreCase) ? "黒" : "白";
            public Brush PreviewColor900Brush { get; }
            public Brush PreviewColor850Brush { get; }
            public Brush PreviewColor800Brush { get; }
            public Brush PreviewForegroundBrush { get; }
            public Brush PreviewSelection1Brush { get; }
            public Brush PreviewSelection2Brush { get; }

            public EditablePresetRow(ThemePreset preset)
            {
                Preset = preset;
                editingName = preset.Name;
                PreviewColor900Brush = CreateBrush(preset.Color900);
                PreviewColor850Brush = CreateBrush(preset.Color850);
                PreviewColor800Brush = CreateBrush(preset.Color800);
                PreviewForegroundBrush = CreateBrush(preset.ForegroundColor);
                PreviewSelection1Brush = CreateBrush(preset.SelectionColor1);
                PreviewSelection2Brush = CreateBrush(preset.SelectionColor2);
            }

            private static Brush CreateBrush(string hex)
            {
                var color = ThemePreset.TryParseColor(hex, out var parsed) ? parsed : Colors.Transparent;
                var brush = new SolidColorBrush(color);
                brush.Freeze();
                return brush;
            }
        }

        public ObservableCollection<EditablePresetRow> Rows { get; } = [];
        public bool HasChanges { get; private set; }
        public bool ActivePresetWasDeleted { get; private set; }

        public PresetListEditorWindow(Window? owner)
        {
            InitializeComponent();
            DataContext = this;

            if (owner is not null)
            {
                Owner = owner;
                WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            else
            {
                WindowStartupLocation = WindowStartupLocation.CenterScreen;
            }

            if (Application.Current?.TryFindResource("Color900") is Color bgColor)
            {
                Background = new SolidColorBrush(bgColor);
            }
            else if (owner?.Background is not null && owner.Background != Brushes.Transparent)
            {
                Background = owner.Background;
            }

            if (Application.Current?.TryFindResource("ForegroundColor") is Color fgColor)
            {
                Foreground = new SolidColorBrush(fgColor);
            }
            else if (owner?.Foreground is not null)
            {
                Foreground = owner.Foreground;
            }

            LoadRows();
            UpdateButtons();
        }

        private void LoadRows()
        {
            Rows.Clear();
            foreach (var preset in CustomThemePresetSettings.Default.Presets)
            {
                Rows.Add(new EditablePresetRow(preset));
            }
        }

        private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            var index = PresetDataGrid.SelectedIndex;
            var hasSelection = index >= 0;
            MoveUpButton.IsEnabled = hasSelection && index > 0;
            MoveDownButton.IsEnabled = hasSelection && index < Rows.Count - 1;
            DeleteButton.IsEnabled = hasSelection;
        }

        private void OnBeginningEdit(object? sender, DataGridBeginningEditEventArgs e)
        {
            if (e.Row.Item is EditablePresetRow row)
            {
                row.EditingName = row.Preset.Name;
            }
        }

        private void OnCellEditEnding(object? sender, DataGridCellEditEndingEventArgs e)
        {
            if (e.Row.Item is not EditablePresetRow row)
            {
                return;
            }

            if (e.EditAction == DataGridEditAction.Cancel)
            {
                row.EditingName = row.Preset.Name;
                return;
            }

            var text = (e.EditingElement as TextBox)?.Text ?? row.EditingName;
            CommitRename(row, text, e);
        }

        public bool CommitRename(EditablePresetRow row, string candidateName, DataGridCellEditEndingEventArgs? editArgs = null)
        {
            var newName = (candidateName ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(newName) || string.Equals(newName, row.Preset.Name, StringComparison.Ordinal))
            {
                row.EditingName = row.Preset.Name;
                return false;
            }

            var settings = CustomThemePresetSettings.Default;
            if (settings.Presets.Any(p => !ReferenceEquals(p, row.Preset) && string.Equals(p.Name, newName, StringComparison.Ordinal)))
            {
                if (editArgs is not null)
                {
                    editArgs.Cancel = true;
                }
                row.EditingName = row.Preset.Name;
                MessageBox.Show(
                    this,
                    $"同名のプリセット「{newName}」が既に存在します。",
                    "プリセット名の変更",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return false;
            }

            var oldName = row.Preset.Name;
            row.Preset.Name = newName;
            row.EditingName = newName;

            if (string.Equals(settings.ActivePresetName, oldName, StringComparison.Ordinal))
            {
                settings.ActivePresetName = newName;
            }

            settings.Save();
            HasChanges = true;
            AddonLogger.Info($"プリセット名を変更しました: {oldName} -> {newName}");
            return true;
        }

        private void OnMoveUpClick(object sender, RoutedEventArgs e)
        {
            PresetDataGrid.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true);
            var index = PresetDataGrid.SelectedIndex;
            if (index <= 0)
            {
                return;
            }

            Rows.Move(index, index - 1);
            CustomThemePresetSettings.Default.Presets.Move(index, index - 1);
            CustomThemePresetSettings.Default.Save();
            PresetDataGrid.SelectedIndex = index - 1;
            HasChanges = true;
            UpdateButtons();
        }

        private void OnMoveDownClick(object sender, RoutedEventArgs e)
        {
            PresetDataGrid.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true);
            var index = PresetDataGrid.SelectedIndex;
            if (index < 0 || index >= Rows.Count - 1)
            {
                return;
            }

            Rows.Move(index, index + 1);
            CustomThemePresetSettings.Default.Presets.Move(index, index + 1);
            CustomThemePresetSettings.Default.Save();
            PresetDataGrid.SelectedIndex = index + 1;
            HasChanges = true;
            UpdateButtons();
        }

        private void OnDeleteClick(object sender, RoutedEventArgs e)
        {
            PresetDataGrid.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true);
            if (PresetDataGrid.SelectedItem is not EditablePresetRow row)
            {
                return;
            }

            var confirm = MessageBox.Show(
                this,
                $"プリセット「{row.Preset.Name}」をリストから削除しますか？",
                "登録済みプリセット一覧",
                MessageBoxButton.OKCancel,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.OK)
            {
                return;
            }

            var settings = CustomThemePresetSettings.Default;
            if (string.Equals(settings.ActivePresetName, row.Preset.Name, StringComparison.Ordinal))
            {
                ActivePresetWasDeleted = true;
            }

            var index = PresetDataGrid.SelectedIndex;
            settings.Presets.Remove(row.Preset);
            settings.Save();
            Rows.Remove(row);

            if (Rows.Count > 0)
            {
                PresetDataGrid.SelectedIndex = Math.Min(index, Rows.Count - 1);
            }

            HasChanges = true;
            UpdateButtons();
        }

        private void OnCloseClick(object sender, RoutedEventArgs e)
        {
            PresetDataGrid.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true);
            Close();
        }
    }
}
