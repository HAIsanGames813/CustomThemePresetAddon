using System.Collections.ObjectModel;
using YukkuriMovieMaker.Plugin;

namespace CustomThemePresetAddon.Setting
{
    public class CustomThemePresetSettings : SettingsBase<CustomThemePresetSettings>
    {
        [Newtonsoft.Json.JsonIgnore]
        public override SettingsCategory Category => SettingsCategory.None;

        [Newtonsoft.Json.JsonIgnore]
        public override string Name => "カスタムテーマ プリセット";

        [Newtonsoft.Json.JsonIgnore]
        public override bool HasSettingView => false;

        [Newtonsoft.Json.JsonIgnore]
        public override object? SettingView => null;

        public ObservableCollection<ThemePreset> Presets { get; set; } = [];

        public string? ActivePresetName { get; set => Set(ref field, value); }

        public override void Initialize()
        {
            Presets ??= [];
        }
    }
}
