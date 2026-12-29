using System;
using BepInEx.Configuration;

namespace HoryTweaks;

internal static class ConfigBatch
{
    internal static void Bind(ConfigFile config, Action register)
    {
        bool autoSave = config.SaveOnConfigSet;
        config.SaveOnConfigSet = false;
        try
        {
            register();
            if (autoSave) config.Save();
        }
        finally
        {
            config.SaveOnConfigSet = autoSave;
        }
    }
}
