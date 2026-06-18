using System;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;
using MyJellyfinPlugin.Configuration;

namespace ComfyTime;

public class ComfyTime : BasePlugin<ComfyTimeConfiguration>, IHasWebPages
{
    public override Guid Id => new Guid("c5a00036-7d01-433d-a619-9d10c3caf677");

    // The name of your plugin that will show up in the Jellyfin dashboard.
    public override string Name => "Comfy Time";
    public override string Description => "Generates a randomized, balanced playlist of Comfy TV Shows.";

    public static ComfyTime Instance { get; private set; }

    public ComfyTime(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer) : base(applicationPaths, xmlSerializer)
    {
        Instance = this;
    }

    public IEnumerable<PluginPageInfo> GetPages()
    {
        return new[]
        {
            new PluginPageInfo
            {
                Name = this.Name,
                // This must match your namespace and folder structure exactly
                EmbeddedResourcePath = string.Format("{0}.Configuration.configPage.html", GetType().Namespace)
            }
        };
    }
}