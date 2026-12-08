using System.ComponentModel;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using CustomThemePresetAddon.Setting;
using YukkuriMovieMaker.Plugin;
using YukkuriMovieMaker.Settings;

namespace CustomThemePresetAddon
{
    internal static class CustomThemeBridge
    {
        private const string SettingsTypeName = "CustomThemePlugin.Setting.CustomThemeSettings";
        private const string ThemeEnumName = "CustomThemePlugin.ColorTheme";

        private sealed class ReflectionTarget
        {
            public required Type SettingsType { get; init; }
            public required PropertyInfo DefaultProperty { get; init; }
            public required PropertyInfo ThemeProperty { get; init; }
            public required PropertyInfo Color900Property { get; init; }
            public required PropertyInfo Color850Property { get; init; }
            public required PropertyInfo Color800Property { get; init; }
            public required PropertyInfo Color700Property { get; init; }
            public required PropertyInfo Color600Property { get; init; }
            public required PropertyInfo ForegroundColorProperty { get; init; }
            public required PropertyInfo ForegroundDisabledColorProperty { get; init; }
            public required PropertyInfo ControlBrushKeyProperty { get; init; }
            public required PropertyInfo SelectionColor1Property { get; init; }
            public required PropertyInfo SelectionColor2Property { get; init; }
            public required PropertyInfo IconColorProperty { get; init; }
            public required Type ColorThemeType { get; init; }
            public required object LightThemeValue { get; init; }
            public required object DarkThemeValue { get; init; }
        }

        private static ReflectionTarget? cachedTarget;
        private static ResourceDictionary? activePresetDictionary;
        private static bool subscribedToSettings;
        private static bool isApplyingRegisteredPreset;

        public static bool IsAvailable => GetTarget() is not null;

        public static void EnsureInitialized()
        {
            var target = GetTarget();
            if (target is null)
            {
                return;
            }

            if (!subscribedToSettings)
            {
                var settings = target.DefaultProperty.GetValue(null);
                if (settings is INotifyPropertyChanged notify)
                {
                    notify.PropertyChanged += OnCustomThemePropertyChanged;
                    subscribedToSettings = true;
                }
            }
        }

        public static void RestoreActivePresetIfAny()
        {
            if (!IsAvailable)
            {
                return;
            }

            var presetSettings = CustomThemePresetSettings.Default;
            if (string.IsNullOrWhiteSpace(presetSettings.ActivePresetName))
            {
                return;
            }

            var preset = presetSettings.Presets.FirstOrDefault(p =>
                string.Equals(p.Name, presetSettings.ActivePresetName, StringComparison.Ordinal));

            if (preset is not null)
            {
                ApplyRegisteredPreset(preset, saveSettings: false);
            }
            else
            {
                presetSettings.ActivePresetName = null;
                presetSettings.Save();
            }
        }

        public static object? GetCurrentThemeValue()
        {
            var target = GetTarget();
            var settings = target?.DefaultProperty.GetValue(null);
            return settings is not null ? target!.ThemeProperty.GetValue(settings) : null;
        }

        public static ThemePreset? CaptureUserCustomTheme(string name)
        {
            var target = GetTarget();
            var settings = target?.DefaultProperty.GetValue(null);
            if (target is null || settings is null)
            {
                return null;
            }

            var preset = new ThemePreset { Name = name };
            preset.Color900 = ReadColorHex(target.Color900Property, settings, preset.Color900);
            preset.Color850 = ReadColorHex(target.Color850Property, settings, preset.Color850);
            preset.Color800 = ReadColorHex(target.Color800Property, settings, preset.Color800);
            preset.Color700 = ReadColorHex(target.Color700Property, settings, preset.Color700);
            preset.Color600 = ReadColorHex(target.Color600Property, settings, preset.Color600);
            preset.ForegroundColor = ReadColorHex(target.ForegroundColorProperty, settings, preset.ForegroundColor);
            preset.ForegroundDisabledColor = ReadColorHex(target.ForegroundDisabledColorProperty, settings, preset.ForegroundDisabledColor);
            preset.ControlBrushKey = ReadColorHex(target.ControlBrushKeyProperty, settings, preset.ControlBrushKey);
            preset.SelectionColor1 = ReadColorHex(target.SelectionColor1Property, settings, preset.SelectionColor1);
            preset.SelectionColor2 = ReadColorHex(target.SelectionColor2Property, settings, preset.SelectionColor2);
            preset.IconColor = target.IconColorProperty.GetValue(settings)?.ToString() ?? "Light";
            return preset;
        }

        private static string ReadColorHex(PropertyInfo prop, object settings, string fallback)
        {
            return prop.GetValue(settings) is Color color ? ThemePreset.ToHex(color) : fallback;
        }

        public static bool ApplyRegisteredPreset(ThemePreset preset, bool saveSettings = true)
        {
            var target = GetTarget();
            if (target is null)
            {
                return false;
            }

            var settings = target.DefaultProperty.GetValue(null);
            if (settings is null)
            {
                return false;
            }

            var app = Application.Current;
            if (app is null)
            {
                return false;
            }

            void ApplyOnUi()
            {
                isApplyingRegisteredPreset = true;
                try
                {
                    RemoveActivePresetDictionary(app);

                    // Built-in Light/Dark keeps CustomThemeSettings's UserCustom colors untouched
                    // and clears CustomThemePlugin's customOverrides & built-in custom theme XAMLs.
                    var isDarkIcon = string.Equals(preset.IconColor, "Dark", StringComparison.OrdinalIgnoreCase);
                    var baseThemeValue = isDarkIcon ? target.LightThemeValue : target.DarkThemeValue;
                    target.ThemeProperty.SetValue(settings, baseThemeValue);

                    var dictionary = BuildPresetResourceDictionary(preset);
                    activePresetDictionary = dictionary;
                    app.Resources.MergedDictionaries.Add(dictionary);

                    YMMSettings.Default.Theme = isDarkIcon ? Theme.Light : Theme.Dark;
                    RefreshYmmTheme();
                    app.Resources.MergedDictionaries.Remove(dictionary);
                    app.Resources.MergedDictionaries.Add(dictionary);

                    CustomThemePresetSettings.Default.ActivePresetName = preset.Name;
                    if (saveSettings)
                    {
                        CustomThemePresetSettings.Default.Save();
                        if (settings is ISetting isetting)
                        {
                            isetting.Save();
                        }
                    }

                    AddonLogger.Info($"登録プリセットを適用しました: {preset.Name}");
                }
                finally
                {
                    isApplyingRegisteredPreset = false;
                }
            }

            if (app.Dispatcher.CheckAccess())
            {
                ApplyOnUi();
            }
            else
            {
                app.Dispatcher.Invoke(ApplyOnUi);
            }

            return true;
        }

        public static void SelectBuiltInTheme(object themeEnumValue)
        {
            var target = GetTarget();
            if (target is null)
            {
                return;
            }

            var settings = target.DefaultProperty.GetValue(null);
            if (settings is null)
            {
                return;
            }

            var app = Application.Current;
            if (app is not null)
            {
                RemoveActivePresetDictionary(app);
            }

            if (!string.IsNullOrEmpty(CustomThemePresetSettings.Default.ActivePresetName))
            {
                CustomThemePresetSettings.Default.ActivePresetName = null;
                CustomThemePresetSettings.Default.Save();
            }

            var current = target.ThemeProperty.GetValue(settings);
            if (!Equals(current, themeEnumValue))
            {
                target.ThemeProperty.SetValue(settings, themeEnumValue);
            }
            else if (app is not null)
            {
                RefreshYmmTheme();
            }

            if (settings is ISetting isetting)
            {
                isetting.Save();
            }
        }

        private static void OnCustomThemePropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (isApplyingRegisteredPreset || e.PropertyName != "Theme")
            {
                return;
            }

            var app = Application.Current;
            if (app is not null)
            {
                if (app.Dispatcher.CheckAccess())
                {
                    RemoveActivePresetDictionary(app);
                }
                else
                {
                    app.Dispatcher.Invoke(() => RemoveActivePresetDictionary(app));
                }
            }

            if (!string.IsNullOrEmpty(CustomThemePresetSettings.Default.ActivePresetName))
            {
                CustomThemePresetSettings.Default.ActivePresetName = null;
                CustomThemePresetSettings.Default.Save();
            }
        }

        private static void RemoveActivePresetDictionary(Application app)
        {
            if (activePresetDictionary is not null)
            {
                app.Resources.MergedDictionaries.Remove(activePresetDictionary);
                activePresetDictionary = null;
            }
        }

        private static ResourceDictionary BuildPresetResourceDictionary(ThemePreset preset)
        {
            var dict = new ResourceDictionary();
            AddColor(dict, "Color900", preset.Color900);
            AddColor(dict, "Color850", preset.Color850);
            AddColor(dict, "Color800", preset.Color800);
            AddColor(dict, "Color700", preset.Color700);
            AddColor(dict, "Color600", preset.Color600);
            AddColor(dict, "ForegroundColor", preset.ForegroundColor);
            AddColor(dict, "ForegroundDisabledColor", preset.ForegroundDisabledColor);
            AddColor(dict, "SelectionColor1", preset.SelectionColor1);
            AddColor(dict, "SelectionColor2", preset.SelectionColor2);

            if (ThemePreset.TryParseColor(preset.ControlBrushKey, out var controlColor))
            {
                var brush = new SolidColorBrush(controlColor);
                brush.Freeze();
                dict[SystemColors.ControlBrushKey] = brush;
            }

            return dict;
        }

        private static void AddColor(ResourceDictionary dict, string key, string hex)
        {
            if (ThemePreset.TryParseColor(hex, out var color))
            {
                dict[key] = color;
            }
        }

        private static void RefreshYmmTheme()
        {
            var originalTheme = YMMSettings.Default.Theme;
            YMMSettings.Default.Theme = originalTheme switch
            {
                Theme.Windows => Theme.Light,
                Theme.Light => Theme.Windows,
                Theme.Dark => Theme.Black,
                Theme.Black => Theme.Dark,
                _ => originalTheme,
            };
            YMMSettings.Default.Theme = originalTheme;
        }

        private static ReflectionTarget? GetTarget()
        {
            if (cachedTarget is not null)
            {
                return cachedTarget;
            }

            try
            {
                var assembly = PluginAssemblyLoader.Assemblies
                    .Concat(AppDomain.CurrentDomain.GetAssemblies())
                    .Distinct()
                    .FirstOrDefault(a => a.GetType(SettingsTypeName, throwOnError: false) is not null);

                if (assembly is null)
                {
                    return null;
                }

                var settingsType = assembly.GetType(SettingsTypeName, throwOnError: false);
                var colorThemeType = assembly.GetType(ThemeEnumName, throwOnError: false);
                if (settingsType is null || colorThemeType is null)
                {
                    return null;
                }

                var defaultProp = settingsType.BaseType?.GetProperty("Default", BindingFlags.Public | BindingFlags.Static);
                PropertyInfo? P(string name) => settingsType.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
                var themeProp = P("Theme");
                var c900 = P("Color900");
                var c850 = P("Color850");
                var c800 = P("Color800");
                var c700 = P("Color700");
                var c600 = P("Color600");
                var fg = P("ForegroundColor");
                var fgd = P("ForegroundDisabledColor");
                var ctrl = P("ControlBrushKey");
                var s1 = P("SelectionColor1");
                var s2 = P("SelectionColor2");
                var icon = P("IconColor");

                if (defaultProp is null || themeProp is null || c900 is null || c850 is null || c800 is null ||
                    c700 is null || c600 is null || fg is null || fgd is null || ctrl is null ||
                    s1 is null || s2 is null || icon is null)
                {
                    return null;
                }

                if (!Enum.TryParse(colorThemeType, "Light", out var lightValue) || lightValue is null ||
                    !Enum.TryParse(colorThemeType, "Dark", out var darkValue) || darkValue is null)
                {
                    return null;
                }

                cachedTarget = new ReflectionTarget
                {
                    SettingsType = settingsType,
                    DefaultProperty = defaultProp,
                    ThemeProperty = themeProp,
                    Color900Property = c900,
                    Color850Property = c850,
                    Color800Property = c800,
                    Color700Property = c700,
                    Color600Property = c600,
                    ForegroundColorProperty = fg,
                    ForegroundDisabledColorProperty = fgd,
                    ControlBrushKeyProperty = ctrl,
                    SelectionColor1Property = s1,
                    SelectionColor2Property = s2,
                    IconColorProperty = icon,
                    ColorThemeType = colorThemeType,
                    LightThemeValue = lightValue,
                    DarkThemeValue = darkValue,
                };
                return cachedTarget;
            }
            catch (Exception ex)
            {
                AddonLogger.Error("CustomThemePlugin との連携初期化に失敗しました。", ex);
                return null;
            }
        }
    }
}
