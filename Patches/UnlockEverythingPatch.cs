using System;
using Il2CppInterop.Runtime.InteropTypes;

namespace HoryTweaks;

// Cosmetics unlocking adapted from https://github.com/astra1dev/AUnlocker/blob/main/src/Patches/CosmeticsPatches.cs
public static class UnlockEverything
{
    private static readonly Dictionary<IntPtr, bool> OriginalFreeStates = [];
    private static readonly Dictionary<IntPtr, float> OriginalStarBundlePrices = [];

    public static void SyncExistingManager()
    {
        HatManager manager = DestroyableSingleton<HatManager>.Instance;
        if (manager == null) return;

        Sync(manager);
    }

    public static void Sync(HatManager manager)
    {
        if (Main.UnlockEverything.Value) Apply(manager);
        else Restore(manager);
    }

    private static void Apply(HatManager manager)
    {
        foreach (var bundle in manager.allBundles) SetFree(bundle);
        foreach (var featuredBundle in manager.allFeaturedBundles) SetFree(featuredBundle);
        foreach (var featuredCube in manager.allFeaturedCubes) SetFree(featuredCube);
        foreach (var featuredItem in manager.allFeaturedItems) SetFree(featuredItem);
        foreach (var hat in manager.allHats) SetFree(hat);
        foreach (var nameplate in manager.allNamePlates) SetFree(nameplate);
        foreach (var pet in manager.allPets) SetFree(pet);
        foreach (var skin in manager.allSkins) SetFree(skin);
        foreach (var visor in manager.allVisors) SetFree(visor);
        foreach (var starBundle in manager.allStarBundles) SetStarBundleFree(starBundle);
    }

    private static void Restore(HatManager manager)
    {
        foreach (var bundle in manager.allBundles) RestoreFree(bundle);
        foreach (var featuredBundle in manager.allFeaturedBundles) RestoreFree(featuredBundle);
        foreach (var featuredCube in manager.allFeaturedCubes) RestoreFree(featuredCube);
        foreach (var featuredItem in manager.allFeaturedItems) RestoreFree(featuredItem);
        foreach (var hat in manager.allHats) RestoreFree(hat);
        foreach (var nameplate in manager.allNamePlates) RestoreFree(nameplate);
        foreach (var pet in manager.allPets) RestoreFree(pet);
        foreach (var skin in manager.allSkins) RestoreFree(skin);
        foreach (var visor in manager.allVisors) RestoreFree(visor);
        foreach (var starBundle in manager.allStarBundles) RestoreStarBundlePrice(starBundle);
    }

    private static void SetFree(CosmeticData cosmetic) => SetFreeState(cosmetic, cosmetic.Free, value => cosmetic.Free = value);
    private static void SetFree(BundleData bundle) => SetFreeState(bundle, bundle.Free, value => bundle.Free = value);
    private static void SetFree(CosmicubeData cosmicube) => SetFreeState(cosmicube, cosmicube.Free, value => cosmicube.Free = value);

    private static void RestoreFree(CosmeticData cosmetic) => RestoreFreeState(cosmetic, value => cosmetic.Free = value);
    private static void RestoreFree(BundleData bundle) => RestoreFreeState(bundle, value => bundle.Free = value);
    private static void RestoreFree(CosmicubeData cosmicube) => RestoreFreeState(cosmicube, value => cosmicube.Free = value);

    private static void SetFreeState<T>(T item, bool currentFree, Action<bool> setFree) where T : Il2CppObjectBase
    {
        OriginalFreeStates.TryAdd(item.Pointer, currentFree);
        setFree(true);
    }

    private static void RestoreFreeState<T>(T item, Action<bool> setFree) where T : Il2CppObjectBase
    {
        if (OriginalFreeStates.TryGetValue(item.Pointer, out bool originalFree)) setFree(originalFree);
    }

    private static void SetStarBundleFree(StarBundle starBundle)
    {
        OriginalStarBundlePrices.TryAdd(starBundle.Pointer, starBundle.price);
        starBundle.price = 0f;
    }

    private static void RestoreStarBundlePrice(StarBundle starBundle)
    {
        if (OriginalStarBundlePrices.TryGetValue(starBundle.Pointer, out float originalPrice)) starBundle.price = originalPrice;
    }
}

[HarmonyPatch(typeof(HatManager), nameof(HatManager.Initialize))]
public static class HatManagerInitializeUnlockEverythingPatch
{
    public static void Postfix(HatManager __instance)
    {
        UnlockEverything.Sync(__instance);
    }
}

[HarmonyPatch(typeof(PlayerPurchasesData), nameof(PlayerPurchasesData.GetPurchase))]
public static class PlayerPurchasesDataGetPurchasePatch
{
    public static bool Prefix(PlayerPurchasesData __instance, string itemKey, string bundleKey, ref bool __result)
    {
        if (!Main.UnlockEverything.Value) return true;

        __result = true;
        return false;
    }
}
