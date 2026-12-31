using Moq;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using Xunit;

namespace DistanceDisplayer.Tests;

public class TargetArgParserTests
{
    private static readonly Vec3d CallerPos = new(10, 20, 30);

    private readonly List<Waypoint> _waypoints =
    [
        new() { Title = null, Position = new Vec3d(9, 9, 9) },
        new() { Title = "Homestead", Position = new Vec3d(1, 1, 1) },
        new() { Title = "Home", Position = new Vec3d(2, 2, 2) },
        new() { Title = "spawn point", Position = new Vec3d(3, 3, 3) },
        new() { Title = "Copper mine two", Position = new Vec3d(4, 4, 4) },
        new() { Title = "Copper mine one", Position = new Vec3d(5, 5, 5) },
        new() { Title = "100 trees", Position = new Vec3d(6, 6, 6) }
    ];

    private (EnumParseResult Result, TargetArgParser Parser, CmdArgs Remaining) Parse(string input)
    {
        var world = new Mock<IWorldAccessor>();
        world.Setup(w => w.AllOnlinePlayers).Returns([]);
        world.Setup(w => w.DefaultSpawnPosition).Returns(new EntityPos(1000, 0, 2000));
        var api = new Mock<ICoreAPI>();
        api.Setup(a => a.World).Returns(world.Object);

        var parser = new TargetArgParser("target", api.Object, () => _waypoints);
        var args = new TextCommandCallingArgs
        {
            RawArgs = new CmdArgs(input),
            Caller = new Caller { Pos = CallerPos.Clone() }
        };
        parser.PreProcess(args);
        return (parser.TryProcess(args), parser, args.RawArgs);
    }

    [Theory]
    [InlineData("Home", 2)] // exact match beats the earlier "Homestead"
    [InlineData("hOmE", 2)]
    [InlineData("homes", 1)]
    [InlineData("spawn", 3)] // not the "s" selector
    [InlineData("Copper mine", 4)] // first of several prefix matches
    [InlineData("copper mine one", 5)] // three words, but not coordinates
    [InlineData("100 trees", 6)]
    public void FindsWaypointByName(string input, int expected)
    {
        var (result, parser, rest) = Parse(input);
        Assert.Equal(EnumParseResult.Good, result);
        Assert.Equal(new Vec3d(expected, expected, expected), parser.GetValue());
        Assert.Equal(0, rest.Length);
    }

    [Theory]
    [InlineData("100 150 -180", 1100, 150, 1820)]
    [InlineData("=512100 =150 =511880", 512100, 150, 511880)]
    [InlineData("~-5 ~ ~4.5", 5, 20, 34.5)]
    public void StillAcceptsCoordinates(string input, double x, double y, double z)
    {
        var (result, parser, rest) = Parse(input);
        Assert.Equal(EnumParseResult.Good, result);
        Assert.Equal(new Vec3d(x, y, z), parser.GetValue());
        Assert.Equal(0, rest.Length);
    }

    [Theory]
    [InlineData("Nowhere")]
    [InlineData("100 200")]
    [InlineData("1 2 x")]
    public void RejectsUnknownNames(string input)
    {
        var (result, parser, _) = Parse(input);
        Assert.Equal(EnumParseResult.Bad, result);
        Assert.Contains(input, parser.LastErrorMessage);
    }

    [Fact]
    public void HintsAtMapWhenNoWaypointsKnown()
    {
        _waypoints.Clear();
        var (result, parser, _) = Parse("Home");
        Assert.Equal(EnumParseResult.Bad, result);
        Assert.Contains("open the map", parser.LastErrorMessage);
    }

    [Fact]
    public void DoesNotExposeTheWaypointsOwnPosition()
    {
        var (_, parser, _) = Parse("Home");
        ((Vec3d)parser.GetValue()).X = 500;
        Assert.Equal(2, _waypoints[2].Position.X);
    }
}
