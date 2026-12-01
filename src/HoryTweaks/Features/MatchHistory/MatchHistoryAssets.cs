using HoryTweaks.Core.MatchHistory;
using HoryTweaks.Infrastructure.UnityInterop;
using HoryTweaks.Utilities;
using UnityEngine;

namespace HoryTweaks.Features.MatchHistory;

/// <summary>
/// Real Among Us visuals for the replay: player markers cloned from a loaded
/// <see cref="PoolablePlayer"/> (or the player prefab's cosmetics layer), real dead-body and
/// role-icon sprites, and embedded wiki artwork as a fallback when game assets are unavailable.
/// </summary>
internal static class MatchHistoryAssets
{
    private const string LogTag = "MatchHistory";
    private const string ResourcePrefix = "HoryTweaks.Resources.Images.MatchHistory.";

    private const float SearchRetrySeconds = 2f;
    private const float ScanRetrySeconds = 30f;

    private static PoolablePlayer? poolableTemplate;
    private static float poolableNextSearch;
    private static GameObject? cosmeticsTemplate;
    private static float cosmeticsNextSearch;
    private static Sprite? deadBodySprite;
    private static float deadBodyNextSearch;
    private static Sprite? crewmateFallback;
    private static Sprite? deadBodyFallback;
    private static Sprite? ghostFallback;
    private static Material? bodyMaterial;
    private static float bodyMaterialNextSearch;
    private static readonly Dictionary<int, Sprite> roleIcons = new();
    private static float roleIconsNextSearch;
    private static readonly Dictionary<byte, Sprite?> mapFallbacks = new();
    private static readonly HashSet<byte> mapSearched = [];

    /// <summary>
    /// One replay marker: a cloned crewmate when game cosmetics are available, else a tinted sprite.
    /// </summary>
    internal sealed class PlayerMarker
    {
        internal GameObject Root = null!;
        internal PoolablePlayer? Poolable;
        internal CosmeticsLayer? Cosmetics;
        internal SpriteRenderer? Fallback;
        internal SpriteRenderer[] Renderers = [];
        internal float NaturalHeight = 1f;
        internal int AppliedKey = -1;
        internal int SortingLayerId;
        internal int SortingOrder;
        internal SpriteMaskInteraction MaskInteraction;
        internal int HierarchyCount;
        internal int AnimationKey = -1;
    }

    /// <summary>
    /// Forces the next call to re-scan the scene for live templates. Scene searches otherwise
    /// stay cached between matches, so a match opened at the main menu no longer sticks to
    /// fallback art for the whole session.
    /// </summary>
    internal static void RefreshSceneAssets()
    {
        poolableNextSearch = 0f;
        cosmeticsNextSearch = 0f;
        deadBodyNextSearch = 0f;
    }

    /// <summary>
    /// Creates a player marker under <paramref name="parent"/>. Prefers a real cloned crewmate
    /// (full outfit via <see cref="PoolablePlayer.UpdateFromPlayerOutfit"/>), then the player
    /// prefab's cosmetics layer, and finally an embedded white crewmate sprite.
    /// </summary>
    internal static PlayerMarker? CreatePlayerMarker(
        Transform parent,
        byte playerId,
        int layer,
        int sortingLayerId,
        int sortingOrder,
        SpriteMaskInteraction maskInteraction = SpriteMaskInteraction.None)
    {
        var root = new GameObject($"Player{playerId}")
        {
            layer = layer
        };
        root.transform.SetParent(parent, false);

        var marker = new PlayerMarker
        {
            Root = root,
            SortingLayerId = sortingLayerId,
            SortingOrder = sortingOrder,
            MaskInteraction = maskInteraction
        };
        try
        {
            var template = PoolableTemplate();
            if (template != null)
            {
                var clone = UnityEngine.Object.Instantiate(template, root.transform);
                clone.gameObject.SetActive(true);
                clone.transform.localPosition = Vector3.zero;
                clone.transform.localRotation = Quaternion.identity;
                clone.transform.localScale = Vector3.one;
                clone.ToggleName(false);
                clone.TogglePet(false);
                foreach (var pet in clone.GetComponentsInChildren<PetBehaviour>(true))
                {
                    pet.gameObject.DestroyObj();
                }

                marker.Poolable = clone;
            }
            else if (CosmeticsTemplate() != null)
            {
                var clone = UnityEngine.Object.Instantiate(cosmeticsTemplate, root.transform);
                clone!.SetActive(true);
                clone.transform.localPosition = Vector3.zero;
                clone.transform.localRotation = Quaternion.identity;
                clone.transform.localScale = Vector3.one;
                var cosmetics = clone.GetComponent<CosmeticsLayer>();
                if (cosmetics != null)
                {
                    cosmetics.ToggleName(false);
                    cosmetics.TogglePet(false);
                    cosmetics.SetNameMask(false);
                    cosmetics.SetEnabledColorblind(false);
                }

                marker.Cosmetics = cosmetics;
            }
            else
            {
                var sprite = CrewmateFallback();
                if (sprite == null)
                {
                    root.DestroyObj();
                    return null;
                }

                var renderer = root.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                if (BodyMaterial() != null)
                {
                    renderer.sharedMaterial = bodyMaterial;
                }

                marker.Fallback = renderer;
            }
        }
        catch (Exception ex)
        {
            BAUPlugin.Logger.Error(ex, LogTag);
            root.DestroyObj();
            return null;
        }

        RefreshRenderers(marker);
        marker.HierarchyCount = root.transform.hierarchyCount;
        marker.NaturalHeight = MeasureHeight(marker);
        return marker;
    }

    // Outfit application can lazily create hat/skin/visor renderers, so the fixup runs again
    // after every ApplyOutfit rather than only at creation.
    private static void RefreshRenderers(PlayerMarker marker)
    {
        marker.Renderers = marker.Root.GetComponentsInChildren<SpriteRenderer>(true);
        foreach (var renderer in marker.Renderers)
        {
            if (renderer == null)
                continue;

            renderer.maskInteraction = marker.MaskInteraction;
            renderer.sortingLayerID = marker.SortingLayerId;
            renderer.sortingOrder = marker.SortingOrder;
        }
    }

    /// <summary>
    /// Re-applies renderer sorting only when the marker hierarchy changed. Pets and some cosmetics
    /// finish loading asynchronously after the outfit call, and this cheap hierarchy-count check
    /// avoids allocating a fresh component array in every playback frame.
    /// </summary>
    internal static void RefreshRenderersIfHierarchyChanged(PlayerMarker marker)
    {
        if (marker.Root == null)
            return;

        int hierarchyCount = marker.Root.transform.hierarchyCount;
        if (hierarchyCount == marker.HierarchyCount)
            return;

        marker.HierarchyCount = hierarchyCount;
        RefreshRenderers(marker);
        // A late-loading skin or pet needs the current locomotion state applied once more.
        marker.AnimationKey = -1;
    }

    /// <summary>
    /// Applies a recorded outfit (color, hat, skin, visor, pet) and ghost state to a marker.
    /// </summary>
    internal static void ApplyOutfit(PlayerMarker marker, MatchPlayer appearance, bool dead)
    {
        try
        {
            bool showPet = HasPet(appearance.PetId) && !dead;
            if (marker.Poolable != null)
            {
                marker.Poolable.UpdateFromPlayerOutfit(ToOutfit(appearance), PlayerMaterial.MaskType.None, dead, showPet);
                marker.Poolable.ToggleName(false);
                marker.Poolable.TogglePet(showPet);
            }
            else if (marker.Cosmetics != null)
            {
                var cosmetics = marker.Cosmetics;
                cosmetics.SetColor(appearance.ColorId);
                if (!string.IsNullOrEmpty(appearance.HatId))
                {
                    cosmetics.SetHat(appearance.HatId, appearance.ColorId);
                }

                if (!string.IsNullOrEmpty(appearance.SkinId))
                {
                    cosmetics.SetSkin(appearance.SkinId, appearance.ColorId);
                }

                if (!string.IsNullOrEmpty(appearance.VisorId))
                {
                    cosmetics.SetVisor(appearance.VisorId, appearance.ColorId);
                }

                if (dead)
                {
                    cosmetics.SetBodyAsGhost();
                }

                if (showPet)
                {
                    cosmetics.SetPetIdle(appearance.PetId, appearance.ColorId);
                }

                cosmetics.ToggleName(false);
                cosmetics.TogglePet(showPet);
            }
            else if (marker.Fallback != null)
            {
                var body = dead ? GhostFallback() ?? CrewmateFallback() : CrewmateFallback();
                if (body != null)
                {
                    marker.Fallback.sprite = body;
                }

                if (BodyMaterial() != null)
                {
                    PlayerMaterial.SetColors(appearance.ColorId, marker.Fallback);
                    marker.Fallback.color = Color.white;
                }
                else
                {
                    marker.Fallback.color = BodyColor(appearance.ColorId);
                }
            }

            RefreshRenderers(marker);
            marker.AnimationKey = -1;
        }
        catch (Exception ex)
        {
            BAUPlugin.Logger.Error(ex, LogTag);
        }
    }

    /// <summary>
    /// Tints every renderer of a marker toward <paramref name="alpha"/> (ghosts, vents, invisibility).
    /// </summary>
    internal static void SetAlpha(PlayerMarker marker, float alpha)
    {
        foreach (var renderer in marker.Renderers)
        {
            if (renderer == null)
                continue;

            var color = renderer.color;
            color.a = alpha;
            renderer.color = color;
        }
    }

    /// <summary>
    /// Applies the replay's derived locomotion state to the cloned cosmetics. Calls are keyed and
    /// idempotent because SetRun/SetIdle restart their clips; invoking them every frame would make
    /// walking look frozen on frame zero even though the data itself is moving smoothly.
    /// </summary>
    internal static void SetAnimationState(PlayerMarker marker, bool moving, bool facingLeft)
    {
        int key = (moving ? 1 : 0) | (facingLeft ? 2 : 0);
        if (marker.AnimationKey == key)
            return;

        marker.AnimationKey = key;
        try
        {
            var cosmetics = marker.Poolable != null ? marker.Poolable.Cosmetics : marker.Cosmetics;
            if (marker.Poolable != null)
            {
                marker.Poolable.SetFlipX(facingLeft);
            }
            else if (cosmetics != null)
            {
                cosmetics.SetFlipX(facingLeft);
            }

            var skin = cosmetics != null ? cosmetics.CurrentSkin : null;
            if (skin != null)
            {
                if (moving)
                {
                    skin.SetRun(facingLeft);
                }
                else
                {
                    skin.SetIdle(facingLeft);
                }
            }

            var pet = cosmetics != null ? cosmetics.CurrentPet : null;
            if (pet != null)
            {
                if (moving)
                {
                    pet.StartWalkAnim();
                }
                else
                {
                    pet.SetIdle();
                }
            }

            if (marker.Fallback != null)
            {
                marker.Fallback.flipX = facingLeft;
            }
        }
        catch (Exception ex)
        {
            BAUPlugin.Logger.Error(ex, LogTag);
        }
    }

    /// <summary>
    /// The real dead-body sprite from a loaded <see cref="DeadBody"/> prefab, else embedded art.
    /// </summary>
    internal static Sprite? DeadBodySprite()
    {
        if (deadBodySprite == null && Time.unscaledTime >= deadBodyNextSearch)
        {
            deadBodyNextSearch = Time.unscaledTime + ScanRetrySeconds;
            try
            {
                var prefab = UnityEngine.Object.FindObjectsOfType<DeadBody>(true)
                    .FirstOrDefault(body => body != null && body.bodyRenderers != null && body.bodyRenderers.Length > 0);
                var renderer = prefab?.bodyRenderers[0];
                if (renderer != null && renderer.sprite != null)
                {
                    deadBodySprite = renderer.sprite;
                }
            }
            catch (Exception ex)
            {
                BAUPlugin.Logger.Error(ex, LogTag);
            }
        }

        if (deadBodySprite != null)
            return deadBodySprite;

        if (deadBodyFallback == null)
        {
            deadBodyFallback = Utils.LoadSprite($"{ResourcePrefix}DeadBody.png", 100f);
        }

        return deadBodyFallback;
    }

    /// <summary>
    /// The game's own role icon for an impostor-role player; null for crewmates or missing icons.
    /// </summary>
    internal static Sprite? RoleIcon(MatchPlayer player)
    {
        if (!player.IsImpostor)
            return null;

        if (roleIcons.Count == 0 && Time.unscaledTime >= roleIconsNextSearch)
        {
            roleIconsNextSearch = Time.unscaledTime + SearchRetrySeconds;
            try
            {
                var manager = RoleManager.Instance;
                if (manager != null && manager.AllRoles != null)
                {
                    foreach (var role in manager.AllRoles)
                    {
                        if (role != null && role.RoleIconWhite != null)
                        {
                            roleIcons[(int)role.Role] = role.RoleIconWhite;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                BAUPlugin.Logger.Error(ex, LogTag);
            }
        }

        return roleIcons.TryGetValue(player.RoleType, out var icon) ? icon : null;
    }

    /// <summary>
    /// Embedded top-down map render for a map id; null when the map has no bundled image.
    /// </summary>
    internal static Sprite? EmbeddedMap(byte mapId)
    {
        if (!mapSearched.Contains(mapId))
        {
            mapSearched.Add(mapId);
            string? name = mapId switch
            {
                0 => "Skeld",
                1 => "MiraHQ",
                2 => "Polus",
                4 => "Airship",
                5 => "Fungle",
                _ => null
            };

            mapFallbacks[mapId] = name == null ? null : Utils.LoadSprite($"{ResourcePrefix}{name}.jpg", 100f);
        }

        return mapFallbacks.TryGetValue(mapId, out var sprite) ? sprite : null;
    }

    /// <summary>
    /// The material the game uses on player body sprites, so <see cref="PlayerMaterial.SetColors"/>
    /// produces a properly colored body on the embedded white artwork.
    /// </summary>
    internal static Material? BodyMaterial()
    {
        if (bodyMaterial != null || Time.unscaledTime < bodyMaterialNextSearch)
            return bodyMaterial;

        bodyMaterialNextSearch = Time.unscaledTime + SearchRetrySeconds;
        try
        {
            // The prefab chain is full of Unity-engine-null objects outside of matches; those are
            // expected, so probing stays quiet instead of spamming errors after every disconnect.
            var prefab = AmongUsClient.Instance?.PlayerPrefab;
            var cosmetics = prefab != null ? prefab.cosmetics : null;
            var bodySprite = cosmetics != null ? cosmetics.currentBodySprite : null;
            bodyMaterial = bodySprite != null && bodySprite.BodySprite != null ? bodySprite.BodySprite.sharedMaterial : null;
        }
        catch (Exception ex)
        {
            BAUPlugin.Logger.Error(ex, LogTag);
        }

        return bodyMaterial;
    }

    internal static Color32 BodyColor(int colorId)
    {
        return colorId >= 0 && colorId < Palette.PlayerColors.Length
            ? Palette.PlayerColors[colorId]
            : new Color32(255, 255, 255, 255);
    }

    private static NetworkedPlayerInfo.PlayerOutfit ToOutfit(MatchPlayer player)
    {
        return new NetworkedPlayerInfo.PlayerOutfit
        {
            ColorId = player.ColorId,
            HatId = string.IsNullOrEmpty(player.HatId) ? HatData.EmptyId : player.HatId,
            SkinId = string.IsNullOrEmpty(player.SkinId) ? SkinData.EmptyId : player.SkinId,
            VisorId = string.IsNullOrEmpty(player.VisorId) ? VisorData.EmptyId : player.VisorId,
            PetId = HasPet(player.PetId) ? player.PetId : PetData.EmptyId,
            NamePlateId = string.IsNullOrEmpty(player.NamePlateId) ? NamePlateData.EmptyId : player.NamePlateId,
            PlayerName = player.Name ?? string.Empty
        };
    }

    private static bool HasPet(string? petId)
    {
        return !string.IsNullOrEmpty(petId)
            && !string.Equals(petId, PetData.EmptyId, StringComparison.Ordinal)
            && !string.Equals(petId, CosmeticsLayer.EMPTY_PET_ID, StringComparison.Ordinal);
    }

    private static PoolablePlayer? PoolableTemplate()
    {
        if (poolableTemplate != null || Time.unscaledTime < poolableNextSearch)
            return poolableTemplate;

        poolableNextSearch = Time.unscaledTime + ScanRetrySeconds;
        try
        {
            poolableTemplate = UnityEngine.Object.FindObjectsOfType<PoolablePlayer>(true)
                .FirstOrDefault(candidate => candidate != null && candidate.Cosmetics != null);
        }
        catch (Exception ex)
        {
            BAUPlugin.Logger.Error(ex, LogTag);
        }

        return poolableTemplate;
    }

    private static GameObject? CosmeticsTemplate()
    {
        if (cosmeticsTemplate != null || Time.unscaledTime < cosmeticsNextSearch)
            return cosmeticsTemplate;

        cosmeticsNextSearch = Time.unscaledTime + ScanRetrySeconds;
        try
        {
            var cosmetics = AmongUsClient.Instance?.PlayerPrefab?.cosmetics;
            if (cosmetics != null)
            {
                cosmeticsTemplate = UnityEngine.Object.Instantiate(cosmetics.gameObject);
                cosmeticsTemplate!.name = "MatchHistoryCosmeticsTemplate";
                cosmeticsTemplate.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(cosmeticsTemplate);
            }
        }
        catch (Exception ex)
        {
            BAUPlugin.Logger.Error(ex, LogTag);
        }

        return cosmeticsTemplate;
    }

    private static Sprite? CrewmateFallback()
    {
        if (crewmateFallback == null)
        {
            crewmateFallback = Utils.LoadSprite($"{ResourcePrefix}Crewmate.png", 100f);
        }

        return crewmateFallback;
    }

    private static Sprite? GhostFallback()
    {
        if (ghostFallback == null)
        {
            ghostFallback = Utils.LoadSprite($"{ResourcePrefix}Ghost.png", 100f);
        }

        return ghostFallback;
    }

    private static float MeasureHeight(PlayerMarker marker)
    {
        try
        {
            var body = marker.Poolable != null
                ? marker.Poolable.Cosmetics?.currentBodySprite.BodySprite
                : marker.Cosmetics?.currentBodySprite.BodySprite;
            if (body != null && body.sprite != null)
            {
                return Mathf.Max(body.sprite.bounds.size.y, 0.01f);
            }

            float height = 0f;
            foreach (var renderer in marker.Renderers)
            {
                if (renderer != null && renderer.sprite != null)
                {
                    height = Mathf.Max(height, renderer.sprite.bounds.size.y);
                }
            }

            return Mathf.Max(height, 0.01f);
        }
        catch
        {
            return 1f;
        }
    }
}
