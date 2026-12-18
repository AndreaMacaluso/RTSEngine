using System.Text.Json;
using RTSEngine.Core.Commands;
using RTSEngine.Core.Map.Runtime;
using Xunit;

namespace RTSEngine.Tests.Commands;

/// <summary>
/// The command wire contract - closed envelope {"type","payload"},
/// snake_case payload keys, string enums. Adding a command means adding a
/// tag to CommandSerializer's registry plus a round-trip case here.
/// </summary>
public class CommandSerializerTests
{
    public static IEnumerable<object[]> Commands =>
    [
        [
            (ICommand)new MoveCommand
            {
                UnitIds = [1, 2],
                PlayerId = 1,
                Target = new GridPosition(4, 5),
                Formation = FormationType.Line
            }
        ],
        [
            (ICommand)new AttackCommand
            {
                UnitIds = [3],
                PlayerId = 2,
                Mode = AttackMode.Entity,
                TargetEntityId = 42
            }
        ],
        [
            (ICommand)new GatherCommand
            {
                UnitIds = [7],
                PlayerId = 1,
                ResourceId = 55
            }
        ],
        [
            (ICommand)new BuildCommand
            {
                UnitIds = [7],
                PlayerId = 1,
                BuildingId = 12
            }
        ],
        [
            (ICommand)new StopCommand
            {
                UnitIds = [1, 2, 3],
                PlayerId = 2
            }
        ],
        [
            (ICommand)new ProductionCommand
            {
                PlayerId = 1,
                BuildingId = 4,
                Action = ProductionActionType.QueueUnit,
                ProductId = "villager"
            }
        ]
    ];

    [Theory]
    [Trait("Category", "Serialization")]
    [MemberData(nameof(Commands))]
    public void RoundTrip_EachCommand_PreservesFields(ICommand command)
    {
        var json = CommandSerializer.Serialize(command);
        var back = CommandSerializer.Deserialize(json);

        switch (command)
        {
            case MoveCommand original:
            {
                var copy = Assert.IsType<MoveCommand>(back);
                Assert.Equal(original.UnitIds, copy.UnitIds);
                Assert.Equal(original.PlayerId, copy.PlayerId);
                Assert.Equal(original.Target, copy.Target);
                Assert.Equal(original.Formation, copy.Formation);
                break;
            }
            case AttackCommand original:
            {
                var copy = Assert.IsType<AttackCommand>(back);
                Assert.Equal(original.UnitIds, copy.UnitIds);
                Assert.Equal(original.PlayerId, copy.PlayerId);
                Assert.Equal(original.Mode, copy.Mode);
                Assert.Equal(original.TargetEntityId, copy.TargetEntityId);
                Assert.Equal(original.TargetPosition, copy.TargetPosition);
                Assert.Equal(original.Formation, copy.Formation);
                break;
            }
            case GatherCommand original:
            {
                var copy = Assert.IsType<GatherCommand>(back);
                Assert.Equal(original.UnitIds, copy.UnitIds);
                Assert.Equal(original.PlayerId, copy.PlayerId);
                Assert.Equal(original.ResourceId, copy.ResourceId);
                break;
            }
            case BuildCommand original:
            {
                var copy = Assert.IsType<BuildCommand>(back);
                Assert.Equal(original.UnitIds, copy.UnitIds);
                Assert.Equal(original.PlayerId, copy.PlayerId);
                Assert.Equal(original.BuildingId, copy.BuildingId);
                break;
            }
            case StopCommand original:
            {
                var copy = Assert.IsType<StopCommand>(back);
                Assert.Equal(original.UnitIds, copy.UnitIds);
                Assert.Equal(original.PlayerId, copy.PlayerId);
                break;
            }
            case ProductionCommand original:
            {
                var copy = Assert.IsType<ProductionCommand>(back);
                Assert.Equal(original.PlayerId, copy.PlayerId);
                Assert.Equal(original.BuildingId, copy.BuildingId);
                Assert.Equal(original.Action, copy.Action);
                Assert.Equal(original.ProductId, copy.ProductId);
                Assert.Equal(original.Target, copy.Target);
                break;
            }
            default:
                Assert.Fail($"Unexpected command type {command.GetType().Name}.");
                break;
        }
    }

    [Fact]
    [Trait("Category", "Serialization")]
    public void Serialize_ProducesEnvelopeWithExpectedTag()
    {
        var json = CommandSerializer.Serialize(new MoveCommand
        {
            UnitIds = [9],
            PlayerId = 1,
            Target = new GridPosition(3, 3)
        });

        // Envelope shape + closed tag + snake_case payload keys + string enums.
        Assert.StartsWith("{\"type\":\"move\",\"payload\":", json);
        Assert.Contains("\"unit_ids\":[9]", json);
        Assert.Contains("\"player_id\":1", json);
        Assert.Contains("\"formation\":\"None\"", json);
    }

    [Fact]
    [Trait("Category", "Serialization")]
    public void Serialize_UnknownCommand_Throws()
    {
        // The registry is closed: only the 6 concrete commands have tags.
        Assert.Throws<JsonException>(() =>
            CommandSerializer.Serialize(new UnknownTestCommand()));
    }

    [Fact]
    [Trait("Category", "Serialization")]
    public void Deserialize_UnknownTag_Throws()
    {
        Assert.Throws<JsonException>(() =>
            CommandSerializer.Deserialize("{\"type\":\"nope\",\"payload\":{}}"));
    }

    [Theory]
    [Trait("Category", "Serialization")]
    [InlineData("{}")]
    [InlineData("{\"payload\":{}}")]
    [InlineData("{\"type\":\"move\"}")]
    [InlineData("{\"type\":null,\"payload\":{}}")]
    public void Deserialize_MissingFields_Throws(string json)
        => Assert.Throws<JsonException>(
            () => CommandSerializer.Deserialize(json));

    [Theory]
    [Trait("Category", "Serialization")]
    [MemberData(nameof(Commands))]
    public void RoundTrip_IsStable(ICommand command)
    {
        // Byte-stable: serialize(serialize(x)) == serialize(x) for the same
        // input - the wire form a server echoes back must not drift.
        var first = CommandSerializer.Serialize(command);
        var second = CommandSerializer.Serialize(
            CommandSerializer.Deserialize(first));

        Assert.Equal(first, second);
    }

    private sealed class UnknownTestCommand : ICommand;
}
