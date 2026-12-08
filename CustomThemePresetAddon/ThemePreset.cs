using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows.Media;
using YukkuriMovieMaker.Commons;

namespace CustomThemePresetAddon
{
    public sealed class ThemePreset : Bindable
    {
        private string name = string.Empty;
        private string iconColor = "Light";
        private string color900 = "#FF444444";
        private string color850 = "#FF5F5F5F";
        private string color800 = "#FF7A7A7A";
        private string color700 = "#FF909090";
        private string color600 = "#FFB0B0B0";
        private string foregroundColor = "#FFFFFFFF";
        private string foregroundDisabledColor = "#FFABABAB";
        private string controlBrushKey = "#FF5F5F5F";
        private string selectionColor1 = "#FF4E4E4E";
        private string selectionColor2 = "#FF000000";

        public string Name
        {
            get => name;
            set => Set(ref name, value ?? string.Empty);
        }

        public string IconColor
        {
            get => iconColor;
            set => Set(ref iconColor, string.Equals(value, "Dark", StringComparison.OrdinalIgnoreCase) ? "Dark" : "Light");
        }

        public string Color900
        {
            get => color900;
            set => Set(ref color900, NormalizeOrKeep(value, color900));
        }

        public string Color850
        {
            get => color850;
            set => Set(ref color850, NormalizeOrKeep(value, color850));
        }

        public string Color800
        {
            get => color800;
            set => Set(ref color800, NormalizeOrKeep(value, color800));
        }

        public string Color700
        {
            get => color700;
            set => Set(ref color700, NormalizeOrKeep(value, color700));
        }

        public string Color600
        {
            get => color600;
            set => Set(ref color600, NormalizeOrKeep(value, color600));
        }

        public string ForegroundColor
        {
            get => foregroundColor;
            set => Set(ref foregroundColor, NormalizeOrKeep(value, foregroundColor));
        }

        public string ForegroundDisabledColor
        {
            get => foregroundDisabledColor;
            set => Set(ref foregroundDisabledColor, NormalizeOrKeep(value, foregroundDisabledColor));
        }

        public string ControlBrushKey
        {
            get => controlBrushKey;
            set => Set(ref controlBrushKey, NormalizeOrKeep(value, controlBrushKey));
        }

        public string SelectionColor1
        {
            get => selectionColor1;
            set => Set(ref selectionColor1, NormalizeOrKeep(value, selectionColor1));
        }

        public string SelectionColor2
        {
            get => selectionColor2;
            set => Set(ref selectionColor2, NormalizeOrKeep(value, selectionColor2));
        }

        public void CopyColorsFrom(ThemePreset source)
        {
            IconColor = source.IconColor;
            Color900 = source.Color900;
            Color850 = source.Color850;
            Color800 = source.Color800;
            Color700 = source.Color700;
            Color600 = source.Color600;
            ForegroundColor = source.ForegroundColor;
            ForegroundDisabledColor = source.ForegroundDisabledColor;
            ControlBrushKey = source.ControlBrushKey;
            SelectionColor1 = source.SelectionColor1;
            SelectionColor2 = source.SelectionColor2;
        }

        public static string ToHex(Color color) => $"#{color.A:X2}{color.R:X2}{color.G:X2}{color.B:X2}";

        public static bool TryParseColor(string? text, out Color color)
        {
            color = default;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            var hex = text.Trim();
            if (hex.StartsWith('#'))
            {
                hex = hex[1..];
            }

            if (hex.Length == 6)
            {
                hex = "FF" + hex;
            }

            if (hex.Length != 8 ||
                !uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value))
            {
                return false;
            }

            color = Color.FromArgb(
                (byte)((value >> 24) & 0xFF),
                (byte)((value >> 16) & 0xFF),
                (byte)((value >> 8) & 0xFF),
                (byte)(value & 0xFF));
            return true;
        }

        private static string NormalizeOrKeep(string? value, string fallback)
        {
            return TryParseColor(value, out var color) ? ToHex(color) : fallback;
        }
    }

    internal sealed class ThemeExportData
    {
        public string? IconColor { get; set; }
        public string? Color900 { get; set; }
        public string? Color850 { get; set; }
        public string? Color800 { get; set; }
        public string? Color700 { get; set; }
        public string? Color600 { get; set; }
        public string? ForegroundColor { get; set; }
        public string? ForegroundDisabledColor { get; set; }
        public string? ControlBrushKey { get; set; }
        public string? SelectionColor1 { get; set; }
        public string? SelectionColor2 { get; set; }

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
        };

        public static ThemePreset ImportFromFile(string path, string presetName)
        {
            var json = File.ReadAllText(path);
            ThemeExportData? data;
            try
            {
                data = JsonSerializer.Deserialize<ThemeExportData>(json, JsonOptions);
            }
            catch (JsonException ex)
            {
                throw new InvalidDataException("テーマファイルの形式が正しくありません。", ex);
            }

            if (data is null)
            {
                throw new InvalidDataException("テーマファイルを読み込めませんでした。");
            }

            var preset = new ThemePreset { Name = presetName };
            if (!string.IsNullOrWhiteSpace(data.IconColor)) preset.IconColor = data.IconColor;
            if (ThemePreset.TryParseColor(data.Color900, out var c900)) preset.Color900 = ThemePreset.ToHex(c900);
            if (ThemePreset.TryParseColor(data.Color850, out var c850)) preset.Color850 = ThemePreset.ToHex(c850);
            if (ThemePreset.TryParseColor(data.Color800, out var c800)) preset.Color800 = ThemePreset.ToHex(c800);
            if (ThemePreset.TryParseColor(data.Color700, out var c700)) preset.Color700 = ThemePreset.ToHex(c700);
            if (ThemePreset.TryParseColor(data.Color600, out var c600)) preset.Color600 = ThemePreset.ToHex(c600);
            if (ThemePreset.TryParseColor(data.ForegroundColor, out var fg)) preset.ForegroundColor = ThemePreset.ToHex(fg);
            if (ThemePreset.TryParseColor(data.ForegroundDisabledColor, out var fgd)) preset.ForegroundDisabledColor = ThemePreset.ToHex(fgd);
            if (ThemePreset.TryParseColor(data.ControlBrushKey, out var ctrl)) preset.ControlBrushKey = ThemePreset.ToHex(ctrl);
            if (ThemePreset.TryParseColor(data.SelectionColor1, out var s1)) preset.SelectionColor1 = ThemePreset.ToHex(s1);
            if (ThemePreset.TryParseColor(data.SelectionColor2, out var s2)) preset.SelectionColor2 = ThemePreset.ToHex(s2);
            return preset;
        }

        public static void ExportToFile(ThemePreset preset, string path)
        {
            var data = new ThemeExportData
            {
                IconColor = preset.IconColor,
                Color900 = preset.Color900,
                Color850 = preset.Color850,
                Color800 = preset.Color800,
                Color700 = preset.Color700,
                Color600 = preset.Color600,
                ForegroundColor = preset.ForegroundColor,
                ForegroundDisabledColor = preset.ForegroundDisabledColor,
                ControlBrushKey = preset.ControlBrushKey,
                SelectionColor1 = preset.SelectionColor1,
                SelectionColor2 = preset.SelectionColor2,
            };

            var json = JsonSerializer.Serialize(data, JsonOptions);
            File.WriteAllText(path, json, new UTF8Encoding(false));
        }
    }
}
