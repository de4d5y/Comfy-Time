using MediaBrowser.Model.Plugins;
using System;

namespace MyJellyfinPlugin.Configuration
{
    public class ComfyTimeConfiguration : BasePluginConfiguration
    {
        // Store IDs as strings for easier serialization with the web UI
        public string[] ComfyShowIds { get; set; }
        public string TargetUserId { get; set; }

        public ComfyTimeConfiguration()
        {
            // Set default values so the plugin doesn't crash on first run
            ComfyShowIds = Array.Empty<string>();
            TargetUserId = string.Empty;
        }
    }
}