using Il2CppInterop.Runtime.InteropTypes;

namespace HoryTweaks;

// Credit: TommyXL
public static class Il2CppCastHelper
{
    public static T CastFast<T>(this Il2CppObjectBase obj) where T : Il2CppObjectBase =>
        obj as T ?? obj.Cast<T>();
}
