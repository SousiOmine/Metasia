using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Metasia.Editor.Models.Settings
{
    public class PluginSettings
    {
        /// <summary>
        /// 次回起動時に初期化しないプラグインの識別子。
        /// </summary>
        [JsonPropertyName("disabledPlugins")]
        public List<string> DisabledPlugins { get; set; } = [];
    }
}
