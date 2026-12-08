using System.Collections.ObjectModel;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using CustomThemePresetAddon.Setting;
using Microsoft.Win32;
using YukkuriMovieMaker.Controls;
using YukkuriMovieMaker.Plugin;
using Path = System.IO.Path;

namespace CustomThemePresetAddon
{
    [PluginOrder(int.MaxValue)]
    public class CustomThemePresetPlugin : IPlugin
    {
        private const string TargetSettingsViewTypeName = "CustomThemePlugin.Setting.CustomThemeSettingsView";
        private const string ColorThemeEnumTypeName = "CustomThemePlugin.ColorTheme";
        private const string RegisterRowTag = "CustomThemePresetAddon.RegisterRow";
        private const string PencilButtonTag = "CustomThemePresetAddon.RenameButton";
        private const string DialogCaption = "カスタムテーマ";
        private const string FileFilter = "JSON (*.json)|*.json|すべてのファイル (*.*)|*.*";
        // Material Design Icons: mdi-pencil
        private const string MdiPencilPathData = "M20.71,7.04C21.1,6.65 21.1,6 20.71,5.63L18.37,3.29C18,2.9 17.35,2.9 16.96,3.29L15.12,5.12L18.87,8.87M3,17.25V21H6.75L17.81,9.93L14.06,6.18L3,17.25Z";

        private static readonly ConditionalWeakTable<UserControl, ViewHookState> HookedViews = new();
        private static bool initialized;

        public string Name => "カスタムテーマ プリセットアドオン";

        public CustomThemePresetPlugin()
        {
            Initialize();
        }

        private static void Initialize()
        {
            if (initialized)
            {
                return;
            }
            initialized = true;

            try
            {
                CustomThemeBridge.EnsureInitialized();
                CustomThemeBridge.RestoreActivePresetIfAny();

                EventManager.RegisterClassHandler(
                    typeof(UserControl),
                    FrameworkElement.SizeChangedEvent,
                    new SizeChangedEventHandler(OnUserControlSizeChanged),
                    handledEventsToo: true);

                AddonLogger.Info("CustomThemePresetAddon の初期化が完了しました。");
            }
            catch (Exception ex)
            {
                AddonLogger.Error("CustomThemePresetAddon の初期化中に例外が発生しました。", ex);
            }
        }

        private static void OnUserControlSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (sender is not UserControl view || view.GetType().FullName != TargetSettingsViewTypeName)
            {
                return;
            }

            if (!CustomThemeBridge.IsAvailable)
            {
                return;
            }

            CustomThemeBridge.EnsureInitialized();
            TryAttachWithRetry(view, attempt: 0);
        }

        private static void TryAttachWithRetry(UserControl view, int attempt)
        {
            if (AttachToCustomThemeSettingsView(view))
            {
                return;
            }

            if (attempt >= 3)
            {
                AddonLogger.Warn("CustomThemeSettingsView のコントロール検出に失敗しました。");
                return;
            }

            var priority = attempt == 0 ? DispatcherPriority.Loaded : DispatcherPriority.ContextIdle;
            view.Dispatcher.BeginInvoke(priority, () => TryAttachWithRetry(view, attempt + 1));
        }

        private static bool AttachToCustomThemeSettingsView(UserControl view)
        {
            if (HookedViews.TryGetValue(view, out var existingState))
            {
                RefreshPresetComboItems(existingState);
                return true;
            }

            var enumComboBox = FindDescendant<EnumComboBox>(view, cb => cb.EnumType?.FullName == ColorThemeEnumTypeName);
            var importButton = FindDescendant<Button>(view, b => string.Equals(b.Content as string, "インポート", StringComparison.Ordinal));
            var exportButton = FindDescendant<Button>(view, b => string.Equals(b.Content as string, "エクスポート", StringComparison.Ordinal));
            if (enumComboBox is null || importButton is null || exportButton is null)
            {
                return false;
            }

            enumComboBox.ApplyTemplate();
            var comboBox = enumComboBox.Template?.FindName("PART_ComboBox", enumComboBox) as ComboBox
                ?? FindDescendant<ComboBox>(enumComboBox, _ => true);
            if (comboBox is null || comboBox.ItemsSource is null)
            {
                return false;
            }

            var baseItems = comboBox.ItemsSource.Cast<object>().ToList();
            if (baseItems.Count == 0)
            {
                return false;
            }

            var state = new ViewHookState(view, enumComboBox, comboBox, baseItems);
            HookedViews.Add(view, state);

            HookPresetComboBox(state);
            HookImportButton(view, importButton, state);
            HookExportButton(view, exportButton, state);
            AddPresetControls(state);
            RefreshPresetComboItems(state);

            AddonLogger.Info("CustomThemeSettingsView のプリセット機能を有効化しました。");
            return true;
        }

        private static void AddPresetControls(ViewHookState state)
        {
            if (state.EnumComboBox.Parent is not Grid presetRowGrid ||
                presetRowGrid.Parent is not StackPanel hostStackPanel)
            {
                return;
            }

            // 1. Add MDI pencil rename button to the right of the Preset ComboBox
            if (!presetRowGrid.Children.OfType<FrameworkElement>().Any(el => Equals(el.Tag, PencilButtonTag)))
            {
                presetRowGrid.Children.Remove(state.EnumComboBox);
                state.EnumComboBox.Width = 172;
                state.EnumComboBox.Margin = new Thickness(0, 0, 4, 0);
                state.EnumComboBox.HorizontalAlignment = HorizontalAlignment.Left;

                var pencilIcon = new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse(MdiPencilPathData),
                    Stretch = Stretch.Uniform,
                    Width = 13,
                    Height = 13,
                };

                var renameButton = new Button
                {
                    Width = 24,
                    Height = 24,
                    Padding = new Thickness(4),
                    ToolTip = "登録済みプリセット一覧を編集",
                    Tag = PencilButtonTag,
                    Content = pencilIcon,
                };
                pencilIcon.SetBinding(
                    System.Windows.Shapes.Shape.FillProperty,
                    new Binding("Foreground") { Source = renameButton });
                renameButton.Click += (_, _) => OnEditPresetListClick(state);

                state.RenameButton = renameButton;

                var presetRightPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                };
                presetRightPanel.Children.Add(state.EnumComboBox);
                presetRightPanel.Children.Add(renameButton);
                presetRowGrid.Children.Add(presetRightPanel);
            }

            // 2. Add "ユーザー設定をプリセットに登録" row right below Preset row
            if (!hostStackPanel.Children.OfType<FrameworkElement>().Any(el => Equals(el.Tag, RegisterRowTag)))
            {
                presetRowGrid.Margin = new Thickness(0, 0, 0, 6);

                var registerButton = new Button
                {
                    Content = "登録",
                    Width = 95,
                    HorizontalAlignment = HorizontalAlignment.Right,
                };
                registerButton.Click += (_, _) => OnRegisterUserCustomClick(state);

                var registerRowGrid = new Grid
                {
                    Margin = new Thickness(0, 0, 0, 25),
                    Tag = RegisterRowTag,
                };
                registerRowGrid.Children.Add(new Label { Content = "ユーザー設定をプリセットに登録" });
                registerRowGrid.Children.Add(registerButton);

                var insertIndex = hostStackPanel.Children.IndexOf(presetRowGrid) + 1;
                hostStackPanel.Children.Insert(insertIndex, registerRowGrid);
            }
        }

        private static void OnRegisterUserCustomClick(ViewHookState state)
        {
            var owner = Window.GetWindow(state.View);
            var name = PresetDialogs.ShowNameInputDialog(
                owner,
                "ユーザー設定をプリセットに登録",
                "登録するプリセット名を入力してください：",
                initialText: string.Empty,
                confirmButtonText: "登録");

            if (string.IsNullOrEmpty(name))
            {
                return;
            }

            var captured = CustomThemeBridge.CaptureUserCustomTheme(name);
            if (captured is null)
            {
                return;
            }

            var settings = CustomThemePresetSettings.Default;
            var existing = settings.Presets.FirstOrDefault(p =>
                string.Equals(p.Name, name, StringComparison.Ordinal));

            ThemePreset saved;
            if (existing is not null)
            {
                var confirm = MessageBox.Show(
                    owner ?? Application.Current?.MainWindow,
                    $"同名のプリセット「{name}」が既に存在します。\n現在の「ユーザー設定」で上書き登録しますか？",
                    DialogCaption,
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (confirm != MessageBoxResult.Yes)
                {
                    return;
                }

                existing.CopyColorsFrom(captured);
                saved = existing;
            }
            else
            {
                settings.Presets.Add(captured);
                saved = captured;
            }

            CustomThemeBridge.ApplyRegisteredPreset(saved);
            RefreshPresetComboItems(state);
            AddonLogger.Info($"ユーザー設定をプリセットに登録しました: {name}");
        }

        private static void OnEditPresetListClick(ViewHookState state)
        {
            var owner = Window.GetWindow(state.View);
            var editor = new PresetListEditorWindow(owner);
            editor.ShowDialog();

            if (editor.ActivePresetWasDeleted)
            {
                var fallback = state.BaseEnumItems.FirstOrDefault();
                var fallbackValue = fallback is not null ? GetEnumItemValue(fallback) : null;
                if (fallbackValue is not null)
                {
                    CustomThemeBridge.SelectBuiltInTheme(fallbackValue);
                }
            }

            if (editor.HasChanges)
            {
                RefreshPresetComboItems(state);
            }
        }

        private static void HookPresetComboBox(ViewHookState state)
        {
            var enumChangedMethod = typeof(EnumComboBox).GetMethod(
                "Combobox_SelectionChanged",
                BindingFlags.Instance | BindingFlags.NonPublic);

            if (enumChangedMethod is not null)
            {
                var handler = (SelectionChangedEventHandler)Delegate.CreateDelegate(
                    typeof(SelectionChangedEventHandler),
                    state.EnumComboBox,
                    enumChangedMethod);
                state.ComboBox.SelectionChanged -= handler;
            }

            BindingOperations.ClearBinding(state.ComboBox, Selector.SelectedValueProperty);
            state.ComboBox.SelectedValuePath = null;

            state.ComboBox.ItemsSource = state.ComboItems;
            state.ComboBox.SelectionChanged += (_, _) => OnPresetComboSelectionChanged(state);
            state.ComboBox.AddHandler(
                UIElement.PreviewMouseRightButtonUpEvent,
                new MouseButtonEventHandler((_, e) => OnComboRightMouseUp(state, e)),
                handledEventsToo: true);
        }

        private static void HookImportButton(UserControl view, Button importButton, ViewHookState state)
        {
            DetachPrivateClickHandler(view, importButton, "OnImportClick");
            importButton.Click += (_, _) => OnAddonImportClick(state);
        }

        private static void HookExportButton(UserControl view, Button exportButton, ViewHookState state)
        {
            DetachPrivateClickHandler(view, exportButton, "OnExportClick");
            exportButton.Click += (_, _) => OnAddonExportClick(state);
        }

        private static void DetachPrivateClickHandler(UserControl view, Button button, string methodName)
        {
            var method = view.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            if (method is not null)
            {
                var originalHandler = (RoutedEventHandler)Delegate.CreateDelegate(typeof(RoutedEventHandler), view, method);
                button.RemoveHandler(ButtonBase.ClickEvent, originalHandler);
            }
        }

        private static void RefreshPresetComboItems(ViewHookState state)
        {
            state.IsUpdatingSelection = true;
            try
            {
                state.ComboItems.Clear();
                foreach (var baseItem in state.BaseEnumItems)
                {
                    state.ComboItems.Add(baseItem);
                }

                var settings = CustomThemePresetSettings.Default;
                foreach (var preset in settings.Presets)
                {
                    state.ComboItems.Add(new RegisteredPresetComboItem(preset));
                }

                object? targetSelection = null;
                if (!string.IsNullOrEmpty(settings.ActivePresetName))
                {
                    targetSelection = state.ComboItems
                        .OfType<RegisteredPresetComboItem>()
                        .FirstOrDefault(x => string.Equals(x.Preset.Name, settings.ActivePresetName, StringComparison.Ordinal));
                }

                if (targetSelection is null)
                {
                    var currentTheme = CustomThemeBridge.GetCurrentThemeValue();
                    targetSelection = state.BaseEnumItems
                        .FirstOrDefault(item => Equals(GetEnumItemValue(item), currentTheme));
                }

                state.ComboBox.SelectedItem = targetSelection;
                UpdateRenameButtonState(state);
            }
            finally
            {
                state.IsUpdatingSelection = false;
            }
        }

        private static void OnPresetComboSelectionChanged(ViewHookState state)
        {
            if (state.IsUpdatingSelection)
            {
                return;
            }

            UpdateRenameButtonState(state);

            var selected = state.ComboBox.SelectedItem;
            if (selected is null)
            {
                return;
            }

            if (selected is RegisteredPresetComboItem registered)
            {
                CustomThemeBridge.ApplyRegisteredPreset(registered.Preset);
                return;
            }

            var enumValue = GetEnumItemValue(selected);
            if (enumValue is not null)
            {
                CustomThemeBridge.SelectBuiltInTheme(enumValue);
            }
        }

        private static void UpdateRenameButtonState(ViewHookState state)
        {
            if (state.RenameButton is not null)
            {
                state.RenameButton.IsEnabled = true;
                state.RenameButton.Opacity = 1.0;
            }
        }

        private static void OnAddonImportClick(ViewHookState state)
        {
            var dialog = new OpenFileDialog
            {
                Title = "テーマをインポート（複数選択でプリセット登録）",
                Filter = FileFilter,
                DefaultExt = ".json",
                CheckFileExists = true,
                Multiselect = true,
            };

            if (dialog.ShowDialog() != true || dialog.FileNames.Length == 0)
            {
                return;
            }

            var settings = CustomThemePresetSettings.Default;
            ThemePreset? lastImported = null;
            var importedCount = 0;

            foreach (var filePath in dialog.FileNames)
            {
                try
                {
                    var presetName = Path.GetFileNameWithoutExtension(filePath);
                    if (string.IsNullOrWhiteSpace(presetName))
                    {
                        presetName = "インポートテーマ";
                    }

                    var imported = ThemeExportData.ImportFromFile(filePath, presetName);
                    var existing = settings.Presets.FirstOrDefault(p =>
                        string.Equals(p.Name, presetName, StringComparison.Ordinal));

                    if (existing is not null)
                    {
                        existing.CopyColorsFrom(imported);
                        lastImported = existing;
                    }
                    else
                    {
                        settings.Presets.Add(imported);
                        lastImported = imported;
                    }

                    importedCount++;
                }
                catch (Exception ex)
                {
                    AddonLogger.Error($"テーマのインポートに失敗しました: {filePath}", ex);
                    MessageBox.Show(
                        $"インポートに失敗しました。\n{filePath}\n\n{ex.Message}",
                        DialogCaption,
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                }
            }

            if (importedCount > 0 && lastImported is not null)
            {
                CustomThemeBridge.ApplyRegisteredPreset(lastImported);
                RefreshPresetComboItems(state);
                AddonLogger.Info($"JSONからプリセットを自動登録しました（{importedCount} 件）。");
            }
        }

        private static void OnAddonExportClick(ViewHookState state)
        {
            var settings = CustomThemePresetSettings.Default;
            var candidates = new List<PresetDialogs.ExportCandidate>();

            foreach (var preset in settings.Presets)
            {
                candidates.Add(new PresetDialogs.ExportCandidate(preset.Name, preset));
            }

            var userCustomPreset = CustomThemeBridge.CaptureUserCustomTheme("カスタムテーマ");
            if (userCustomPreset is not null)
            {
                candidates.Add(new PresetDialogs.ExportCandidate("ユーザー設定（現在のカスタム設定）", userCustomPreset));
            }

            if (candidates.Count == 0)
            {
                return;
            }

            var defaultCandidate =
                (!string.IsNullOrEmpty(settings.ActivePresetName)
                    ? candidates.FirstOrDefault(c => c.Preset != userCustomPreset &&
                        string.Equals(c.Preset.Name, settings.ActivePresetName, StringComparison.Ordinal))
                    : null)
                ?? candidates.FirstOrDefault(c => c.Preset != userCustomPreset)
                ?? candidates[0];
            defaultCandidate.IsChecked = true;

            var owner = Window.GetWindow(state.View);
            var chosen = PresetDialogs.ShowExportSelectionDialog(owner, candidates);
            if (chosen is null || chosen.Count == 0)
            {
                return;
            }

            if (chosen.Count == 1)
            {
                ExportSinglePreset(chosen[0].Preset);
            }
            else
            {
                ExportMultiplePresets(owner, chosen.Select(c => c.Preset).ToList());
            }
        }

        private static void ExportSinglePreset(ThemePreset preset)
        {
            var safeFileName = SanitizeFileName(preset.Name, "カスタムテーマ");
            var saveDialog = new SaveFileDialog
            {
                Title = "テーマをエクスポート",
                Filter = FileFilter,
                FileName = $"{safeFileName}.json",
                DefaultExt = ".json",
                AddExtension = true,
                OverwritePrompt = true,
            };

            if (saveDialog.ShowDialog() != true)
            {
                return;
            }

            try
            {
                ThemeExportData.ExportToFile(preset, saveDialog.FileName);
                AddonLogger.Info($"プリセットをエクスポートしました: {preset.Name} -> {saveDialog.FileName}");
            }
            catch (Exception ex)
            {
                AddonLogger.Error("テーマのエクスポートに失敗しました。", ex);
                MessageBox.Show($"エクスポートに失敗しました。\n\n{ex.Message}", DialogCaption,
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static void ExportMultiplePresets(Window? owner, IReadOnlyList<ThemePreset> presets)
        {
            var folderDialog = new OpenFolderDialog
            {
                Title = "エクスポート先のフォルダを選択",
                Multiselect = false,
            };

            if (folderDialog.ShowDialog() != true || string.IsNullOrWhiteSpace(folderDialog.FolderName))
            {
                return;
            }

            var folder = folderDialog.FolderName;
            var targets = new List<(ThemePreset Preset, string Path)>();
            var usedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var preset in presets)
            {
                var baseName = SanitizeFileName(preset.Name, "カスタムテーマ");
                var targetPath = Path.Combine(folder, $"{baseName}.json");
                var suffix = 2;
                while (!usedPaths.Add(targetPath))
                {
                    targetPath = Path.Combine(folder, $"{baseName} ({suffix}).json");
                    suffix++;
                }
                targets.Add((preset, targetPath));
            }

            var overwriteExists = targets.Any(t => File.Exists(t.Path));
            if (overwriteExists)
            {
                var confirm = MessageBox.Show(
                    owner ?? Application.Current?.MainWindow,
                    "出力先フォルダに同名のファイルが既に存在します。上書きしますか？",
                    DialogCaption,
                    MessageBoxButton.OKCancel,
                    MessageBoxImage.Question);

                if (confirm != MessageBoxResult.OK)
                {
                    return;
                }
            }

            var exportedCount = 0;
            foreach (var (preset, path) in targets)
            {
                try
                {
                    ThemeExportData.ExportToFile(preset, path);
                    exportedCount++;
                }
                catch (Exception ex)
                {
                    AddonLogger.Error($"テーマのエクスポートに失敗しました: {path}", ex);
                    MessageBox.Show($"エクスポートに失敗しました。\n{path}\n\n{ex.Message}", DialogCaption,
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }

            if (exportedCount > 0)
            {
                AddonLogger.Info($"{exportedCount} 件のプリセットをエクスポートしました -> {folder}");
                MessageBox.Show(
                    owner ?? Application.Current?.MainWindow,
                    $"{exportedCount} 件のプリセットをエクスポートしました。",
                    DialogCaption,
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
        }

        private static string SanitizeFileName(string name, string fallback)
        {
            var safe = string.Concat(name.Split(Path.GetInvalidFileNameChars())).Trim();
            return string.IsNullOrWhiteSpace(safe) ? fallback : safe;
        }

        private static void OnComboRightMouseUp(ViewHookState state, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is not DependencyObject dep)
            {
                return;
            }

            var container = ItemsControl.ContainerFromElement(state.ComboBox, dep) as ComboBoxItem;
            if (container?.DataContext is not RegisteredPresetComboItem registered)
            {
                return;
            }

            var menu = new ContextMenu();
            var deleteItem = new MenuItem { Header = $"「{registered.Preset.Name}」を削除" };
            deleteItem.Click += (_, _) => DeleteRegisteredPreset(state, registered.Preset);
            menu.Items.Add(deleteItem);
            menu.PlacementTarget = container;
            menu.IsOpen = true;
            e.Handled = true;
        }

        private static void DeleteRegisteredPreset(ViewHookState state, ThemePreset preset)
        {
            var confirm = MessageBox.Show(
                $"プリセット「{preset.Name}」をリストから削除しますか？",
                DialogCaption,
                MessageBoxButton.OKCancel,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.OK)
            {
                return;
            }

            var settings = CustomThemePresetSettings.Default;
            var wasActive = string.Equals(settings.ActivePresetName, preset.Name, StringComparison.Ordinal);
            settings.Presets.Remove(preset);

            if (wasActive)
            {
                var fallback = state.BaseEnumItems.FirstOrDefault();
                var fallbackValue = fallback is not null ? GetEnumItemValue(fallback) : null;
                if (fallbackValue is not null)
                {
                    CustomThemeBridge.SelectBuiltInTheme(fallbackValue);
                }
            }

            settings.Save();
            RefreshPresetComboItems(state);
        }

        private static object? GetEnumItemValue(object item)
        {
            return item.GetType().GetProperty("Value", BindingFlags.Public | BindingFlags.Instance)?.GetValue(item);
        }

        private static T? FindDescendant<T>(DependencyObject root, Func<T, bool> predicate) where T : DependencyObject
        {
            var visited = new HashSet<object>(ReferenceEqualityComparer.Instance);
            return FindDescendantCore(root, predicate, visited);
        }

        private static T? FindDescendantCore<T>(object node, Func<T, bool> predicate, HashSet<object> visited) where T : DependencyObject
        {
            if (!visited.Add(node))
            {
                return null;
            }

            if (node is Visual || node is Visual3D)
            {
                var visualCount = VisualTreeHelper.GetChildrenCount((DependencyObject)node);
                for (var i = 0; i < visualCount; i++)
                {
                    var child = VisualTreeHelper.GetChild((DependencyObject)node, i);
                    if (child is T typed && predicate(typed))
                    {
                        return typed;
                    }

                    var nested = FindDescendantCore(child, predicate, visited);
                    if (nested is not null)
                    {
                        return nested;
                    }
                }
            }

            if (node is DependencyObject dep)
            {
                foreach (var logicalChild in LogicalTreeHelper.GetChildren(dep))
                {
                    if (logicalChild is T typed && predicate(typed))
                    {
                        return typed;
                    }

                    var nested = FindDescendantCore(logicalChild, predicate, visited);
                    if (nested is not null)
                    {
                        return nested;
                    }
                }
            }

            return null;
        }

        private sealed class ViewHookState(
            UserControl view,
            EnumComboBox enumComboBox,
            ComboBox comboBox,
            List<object> baseEnumItems)
        {
            public UserControl View { get; } = view;
            public EnumComboBox EnumComboBox { get; } = enumComboBox;
            public ComboBox ComboBox { get; } = comboBox;
            public List<object> BaseEnumItems { get; } = baseEnumItems;
            public ObservableCollection<object> ComboItems { get; } = [];
            public Button? RenameButton { get; set; }
            public bool IsUpdatingSelection { get; set; }
        }

        public sealed class RegisteredPresetComboItem(ThemePreset preset)
        {
            public ThemePreset Preset { get; } = preset;
            public object Value => Preset;
            public string Display => Preset.Name;
            public string Description => Preset.Name;
            public bool IsYMM4Only => false;
            public bool IsVisible => true;
            public int Order => 0;
        }
    }
}
