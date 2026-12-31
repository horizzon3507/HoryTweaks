namespace UnityEngine
{
    public readonly struct Color
    {
        public static Color white => default;
    }
}

namespace HoryTweaks
{
    internal static class Utils
    {
        internal static bool IsLobby;
        internal static string ConvertPlatform(InnerNet.Platforms platform) => platform.ToString();
        internal static string ColorString(UnityEngine.Color color, string text) => text;
    }
}

namespace InnerNet
{
    public enum Platforms { Unknown, Steam, Android }
}
