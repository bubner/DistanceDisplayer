using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Vintagestory.API.Common;
using Vintagestory.API.Util;
using Vintagestory.GameContent;

namespace DistanceDisplayer;

/// <summary>
/// Accepts everything a world position argument does, or otherwise the name of one of the player's waypoints.
/// </summary>
public class TargetArgParser(string argName, ICoreAPI api, Func<IReadOnlyList<Waypoint>> ownWaypoints)
    : WorldPositionArgParser(argName, api, true)
{
    // The base parser takes any word starting with p, e, l or s as a selector, which would swallow
    // waypoint names such as "spawn", so only complete selectors may reach it.
    private static readonly Regex Selector = new(@"^[pels](\[.*)?$");

    private readonly ICoreAPI _api = api;

    public override string GetSyntaxExplanation(string indent)
    {
        return base.GetSyntaxExplanation(indent) + indent +
               "&nbsp;&nbsp;Alternatively, the (start of the) name of one of your waypoints, for example <code>Home</code>\n";
    }

    public override EnumParseResult TryProcess(TextCommandCallingArgs args,
        Action<AsyncParseResults>? onReady = null)
    {
        if (IsWorldPosition(args.RawArgs))
            return base.TryProcess(args, onReady);

        var name = args.RawArgs.PopAll();
        var waypoints = ownWaypoints();
        var waypoint = FindWaypoint(waypoints, name);
        if (waypoint == null)
        {
            // The server only sends waypoints once the map or minimap has been opened
            lastErrorMessage = waypoints.Count == 0
                ? "No waypoints known. If you have some, open the map once and try again"
                : $"No waypoint found starting with \"{name}\", and it is not a valid world position";
            return EnumParseResult.Bad;
        }

        SetValue(waypoint.Position.Clone());
        return EnumParseResult.Good;
    }

    private bool IsWorldPosition(CmdArgs args)
    {
        if (Selector.IsMatch(args[0]))
            return true;
        if (args.Length == 1)
            return _api.World.AllOnlinePlayers.Any(p =>
                p.PlayerName.Equals(args[0], StringComparison.InvariantCultureIgnoreCase));
        return args.Length == 3 && Enumerable.Range(0, 3).All(i => IsCoordinate(args[i]));
    }

    private static bool IsCoordinate(string word)
    {
        if (word == "~")
            return true;
        var number = word.StartsWith('~') || word.StartsWith('=') ? word[1..] : word;
        return number.ToDoubleOrNull(null).HasValue;
    }

    /// <summary>
    /// Matches like /tpwp (first title starting with the name, ignoring case), except that a full match wins.
    /// </summary>
    private static Waypoint? FindWaypoint(IReadOnlyList<Waypoint> waypoints, string name)
    {
        return waypoints.FirstOrDefault(w =>
                   string.Equals(w.Title, name, StringComparison.InvariantCultureIgnoreCase))
               ?? waypoints.FirstOrDefault(w =>
                   w.Title != null && w.Title.StartsWith(name, StringComparison.InvariantCultureIgnoreCase));
    }
}
