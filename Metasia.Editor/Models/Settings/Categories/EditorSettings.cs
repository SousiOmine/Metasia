using Metasia.Editor.Services.Notification;
using Metasia.Editor.Models.States;
using Metasia.Editor.Models.EditCommands;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Metasia.Editor.Models.Settings
{
    public class EditorBehaviorSettings
    {
        [JsonPropertyName("snapToGrid")]
        public bool SnapToGrid { get; set; } = true;

        [JsonPropertyName("mediaAccessorPriorityOrder")]
        public List<string> MediaAccessorPriorityOrder { get; set; } = [];

        /// <summary>
        /// 直近で指定したフォント。新しい順に保持する
        /// </summary>
        [JsonPropertyName("recentFonts")]
        public List<string> RecentFonts { get; set; } = [];

        /// <summary>
        /// 同時に実行するエンコードの上限。1以上。
        /// </summary>
        [JsonPropertyName("maxConcurrentEncodes")]
        public int MaxConcurrentEncodes { get; set; } = 2;
    }
}
