using System;
using System.Collections.Generic;

namespace HoryTweaks;

internal static class SeekerSelection
{
    internal static readonly List<int> Manual = new();

    internal static HashSet<int> Choose(int limit, bool gameMaster)
    {
        var candidates = new List<int>();
        foreach (var player in PlayerControl.AllPlayerControls)
        {
            if (!player || gameMaster && player.AmOwner) continue;
            var data = player.Data;
            if (data && !data.Disconnected && data.ClientId >= 0 && !candidates.Contains(data.ClientId))
                candidates.Add(data.ClientId);
        }

        var selected = new HashSet<int>();
        foreach (int id in Manual)
        {
            if (selected.Count >= limit) break;
            if (candidates.Remove(id)) selected.Add(id);
        }
        for (int i = candidates.Count - 1; i >= 0 && selected.Count < limit; --i)
        {
            int chosen = Random.Shared.Next(i + 1);
            selected.Add(candidates[chosen]);
            candidates[chosen] = candidates[i];
        }
        return selected;
    }
}
