using AmongUs.GameOptions;
using HoryTweaks.Utilities;

namespace HoryTweaks.Game;

/// <summary>
/// Provides helper methods for working with Among Us roles and their properties.
/// </summary>
internal static class RoleUtils
{
    /// <summary>
    /// Provides a lazily initialized lookup dictionary that maps each role type to its corresponding role behavior.
    /// </summary>
    private static readonly Lazy<Dictionary<RoleTypes, RoleBehaviour>> roleLookup =
        new(() =>
        {
            var dict = new Dictionary<RoleTypes, RoleBehaviour>();
            foreach (var r in RoleManager.Instance.AllRoles)
            {
                dict[r.Role] = r;
            }
            return dict;
        });

    /// <summary>
    /// Gets the RoleBehaviour associated with a RoleTypes enum value.
    /// </summary>
    /// <param name="role">The role type to look up.</param>
    /// <returns>The RoleBehaviour if found, null otherwise.</returns>
    internal static RoleBehaviour? GetBehaviourPrefab(this RoleTypes role)
    {
        var lookup = roleLookup.Value;
        return lookup.TryGetValue(role, out var behaviour) ? behaviour : null;
    }

    /// <summary>
    /// Determines whether a role type belongs to the impostor team.
    /// </summary>
    /// <param name="role">The role type to check.</param>
    /// <returns>True if the role is part of the impostor team, false otherwise.</returns>
    internal static bool IsImpostorRole(this RoleTypes role) =>
        role.GetBehaviourPrefab().TeamType is RoleTeamTypes.Impostor;

    /// <summary>
    /// Determines whether the specified role is considered a ghost role.
    /// </summary>
    /// <param name="role">The role type to check.</param>
    /// <returns>true if the role is classified as a ghost role; otherwise, false.</returns>
    internal static bool IsGhostRole(this RoleTypes role) =>
        RoleManager.IsGhostRole(role);

    /// <summary>
    /// Gets the display name of a role type.
    /// </summary>
    /// <param name="role">The role type to get the name for.</param>
    /// <returns>The display name of the role, or "???" if not found.</returns>
    internal static string GetRoleName(this RoleTypes role)
    {
        if (role is RoleTypes.ImpostorGhost)
        {
            return RoleTypes.Impostor.GetBehaviourPrefab()?.NiceName ?? "???";
        }
        else if (role is RoleTypes.CrewmateGhost)
        {
            return RoleTypes.Crewmate.GetBehaviourPrefab()?.NiceName ?? "???";
        }

        return role.GetBehaviourPrefab()?.NiceName ?? "???";
    }

    /// <summary>
    /// Gets the hexadecimal color code associated with a role type.
    /// </summary>
    /// <param name="role">The role type to get the color for.</param>
    /// <returns>The hexadecimal color string, or empty string if not found.</returns>
    internal static string GetRoleHex(this RoleTypes role)
    {
        if (RoleColor.TryGetValue(role, out var color))
        {
            return color;
        }

        return "#ffffff";
    }

    /// <summary>
    /// Gets the role information for a specified player, optionally including task progress.
    /// </summary>
    /// <param name="player">The player to get role information for.</param>
    /// <param name="displayTask">Whether to display the player's task completion progress.</param>
    /// <returns>Returns role info or <see cref="string.Empty"/> if the player's role information cannot be displayed.</returns>
    internal static string GetRoleInfo(this PlayerControl player, bool displayTask)
    {
        return player.Data.GetRoleInfo(displayTask);
    }

    /// <summary>
    /// Gets the role information for a specified player, optionally including task progress.
    /// </summary>
    /// <param name="playerData">The player data to get role information for.</param>
    /// <param name="displayTask">Whether to display the player's task completion progress.</param>
    /// <returns>Returns role info or <see cref="string.Empty"/> if the player's role information cannot be displayed.</returns>
    internal static string GetRoleInfo(this NetworkedPlayerInfo playerData, bool displayTask)
    {
        if (!GameState.IsInGamePlay)
        {
            return string.Empty;
        }

        if (playerData.PlayerId != PlayerControl.LocalPlayer.PlayerId && !playerData.IsImpostorTeammate())
        {
            if (PlayerControl.LocalPlayer.IsAlive())
            {
                return string.Empty;
            }

            if (PlayerControl.LocalPlayer.IsGhostRole())
            {
                return string.Empty;
            }
        }

        string roleInfo = playerData.RoleType.GetRoleName().ToColor(playerData.Role.TeamColor);

        if (!playerData.IsImpostorTeam() && playerData.Tasks.Count > 0)
        {
            if (displayTask)
            {
                int completedTasks = 0;
                foreach (var task in playerData.Tasks)
                {
                    if (task.Complete)
                        completedTasks++;
                }
                roleInfo += $" <color=#cbcbcb>({completedTasks}/{playerData.Tasks.Count})</color>";
            }
        }

        return roleInfo;
    }

    /// <summary>
    /// Dictionary mapping role types to their hexadecimal color codes.
    /// </summary>
    internal static readonly Dictionary<RoleTypes, string> RoleColor = new()
    {
        { RoleTypes.CrewmateGhost, Colors.CrewmateBlue.ColorToHex() },
        { RoleTypes.GuardianAngel, "#8cffff" },
        { RoleTypes.SpiritGuide, "#ff0066" },
        { RoleTypes.Crewmate, Colors.CrewmateBlue.ColorToHex() },
        { RoleTypes.Scientist, "#00d9d9" },
        { RoleTypes.Engineer, "#8f8f8f" },
        { RoleTypes.Noisemaker, "#fc7c7c" },
        { RoleTypes.Tracker, "#59f002" },
        { RoleTypes.Detective, "#0027ff" },
        { RoleTypes.Judge, "#e3d12b" },
        { RoleTypes.ImpostorGhost, Colors.ImpostorRed.ColorToHex() },
        { RoleTypes.Impostor, Colors.ImpostorRed.ColorToHex() },
        { RoleTypes.Shapeshifter, "#f06102" },
        { RoleTypes.Phantom, "#d100b9" },
        { RoleTypes.Viper, "#367400" }
    };
}

/// <summary>
/// Per-display cache for role/task text. Task completion is the only frequent input; role,
/// visibility state, and language are part of the cache key so deaths/locale changes still refresh.
/// </summary>
internal sealed class RoleInfoCache
{
    private string _cachedText = string.Empty;
    private int _cachedCompletedTasks = -1;
    private int _cachedTotalTasks = -1;
    private bool _cachedLocalAlive;
    private bool _cachedInGamePlay;
    private int _cachedLanguageId = -1;
    private RoleTypes _cachedLocalRole = RoleTypes.Crewmate;
    private bool _hasCache;

    internal string Get(NetworkedPlayerInfo playerData, bool displayTask)
    {
        int completedTasks = 0;
        int totalTasks = 0;
        if (displayTask)
        {
            foreach (var task in playerData.Tasks)
            {
                totalTasks++;
                if (task.Complete)
                    completedTasks++;
            }
        }

        var localPlayer = PlayerControl.LocalPlayer;
        bool localAlive = localPlayer == null || localPlayer.IsAlive();
        bool inGamePlay = GameState.IsInGamePlay;
        RoleTypes localRole = localPlayer != null && localPlayer.Data != null ? localPlayer.Data.RoleType : RoleTypes.Crewmate;
        int languageId = TranslationController.InstanceExists ? (int)TranslationController.Instance.currentLanguage.languageID : -1;

        if (_hasCache
            && completedTasks == _cachedCompletedTasks
            && totalTasks == _cachedTotalTasks
            && localAlive == _cachedLocalAlive
            && inGamePlay == _cachedInGamePlay
            && localRole == _cachedLocalRole
            && languageId == _cachedLanguageId)
        {
            return _cachedText;
        }

        _cachedText = playerData.GetRoleInfo(displayTask);
        _cachedCompletedTasks = completedTasks;
        _cachedTotalTasks = totalTasks;
        _cachedLocalAlive = localAlive;
        _cachedInGamePlay = inGamePlay;
        _cachedLocalRole = localRole;
        _cachedLanguageId = languageId;
        _hasCache = true;
        return _cachedText;
    }
}

