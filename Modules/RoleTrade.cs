using System;

namespace HoryTweaks;

// Gives one seat the wanted role after the draw, keeping the number of impostors.
internal static class RoleTrade
{
    internal static void Give(ushort[] roles, int seat, ushort wanted, Func<ushort, bool> impostor, Random random)
    {
        ushort own = roles[seat];
        if (own == wanted) return;
        // Someone who already drew it trades places. Otherwise a player from the wanted team takes our team.
        int other = Array.IndexOf(roles, wanted);
        if (other < 0 && impostor(own) != impostor(wanted))
        {
            var team = Enumerable.Range(0, roles.Length).Where(i => i != seat && impostor(roles[i]) == impostor(wanted)).ToArray();
            if (team.Length > 0) other = team[random.Next(team.Length)];
        }
        if (other >= 0) roles[other] = own;
        roles[seat] = wanted;
    }
}
