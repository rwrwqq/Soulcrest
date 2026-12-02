// Frames from dr89mh/aion2-cube-radar (GPL-3.0) fixtures/cubes/*.json: real Hidden Cube lifecycles captured on
// Global build 25800038 (2026-10-13). "op" is the wire byte order (34 36), Soulcrest's opcode reads it little-endian.
using Soulcrest.Core.Network.HiddenCubes;
using Xunit;

namespace Soulcrest.Core.Tests;

public sealed class HiddenCubeRadarTests
{
    private static readonly (long T, string Op, string Hex)[] TwoCubes =
    [
        (1791884810211L, "3436", "e5ff030400a74f1200001d44c780a5f647006471460000000000000000010101aae4a534a101000000000000000000002c4d4502070000"),
        (1791884822412L, "3436", "868d020400a74f1200a0b447c7b26c034800de964600000000002490430101014ab6a734a101000000000000000000002c4d4502070000"),
        (1791884833267L, "3836", "e5ff03dc4701"),
        (1791884837514L, "3a36", "e5ff03dc470100000023c59a25"),
        (1791884838212L, "3536", "e5ff03040300"),
        (1791884863915L, "3836", "868d02dc4701"),
        (1791884868164L, "3a36", "868d02dc470100000023c59a25"),
        (1791884868866L, "3536", "868d02040300"),
    ];

    private static readonly (long T, string Op, string Hex)[] Teleport =
    [
        (1791887249327L, "2136", "0b000000f20300003a03870000000000587274c71c5ea74700bc4e4680e333430200000000000000000000000000"),
        (1791887252725L, "2336", "000000000000587274c71c5ea74700bc4e4605000000a805"),
        (1791887770691L, "3436", "c3af030400a94f120023998a47d3e5c147036f09460000000000000000010106c080d534a10100000000000000000000508a10ef070000"),
        (1791887788894L, "3836", "c3af03dc4701"),
        (1791887793092L, "3a36", "c3af03dc470100000023c59a25"),
        (1791887793795L, "3536", "c3af03040300"),
    ];

    private static (DateTimeOffset At, ushort Opcode, byte[] Body) Frame((long T, string Op, string Hex) f)
    {
        var op = Convert.FromHexString(f.Op);
        return (DateTimeOffset.FromUnixTimeMilliseconds(f.T), (ushort)(op[0] | op[1] << 8), Convert.FromHexString(f.Hex));
    }

    private static void Feed(HiddenCubeRadar radar, IEnumerable<(long T, string Op, string Hex)> frames, Func<long, bool>? until = null)
    {
        foreach (var raw in frames)
        {
            if (until is not null && !until(raw.T)) break;
            var (at, opcode, body) = Frame(raw);
            radar.OnMessage(opcode, body, at);
        }
    }

    [Fact]
    public void Wire_order_maps_to_soulcrest_opcodes()
    {
        Assert.Equal(HiddenCubeMessages.Spawn, Frame(TwoCubes.First(f => f.Op == "3436")).Opcode);
        Assert.Equal(HiddenCubeMessages.OpenDone, Frame(TwoCubes.First(f => f.Op == "3a36")).Opcode);
        Assert.Equal(HiddenCubeMessages.MapLoad, Frame(Teleport.First(f => f.Op == "2136")).Opcode);
    }

    [Fact]
    public void Two_verteron_cubes_appear_with_an_alarm_and_end_opened()
    {
        var radar = new HiddenCubeRadar();
        var appeared = new List<HiddenCubeView>();
        radar.CubeAppeared += appeared.Add;
        radar.SetSelfActor(9180);
        Feed(radar, TwoCubes);

        Assert.Equal(new uint[] { 65509, 34438 }, appeared.Select(c => c.ObjectId).OrderByDescending(id => id));
        var first = appeared.Single(c => c.ObjectId == 65509);
        Assert.Equal(1200039u, first.Template);
        Assert.Equal(-50205.0, first.X, 1);
        Assert.Equal(126283.0, first.Y, 1);
        Assert.Equal(HiddenCubeStatus.Visible, first.Status);

        var last = DateTimeOffset.FromUnixTimeMilliseconds(TwoCubes[^1].T);
        var snapshot = radar.Snapshot(last);
        Assert.Equal(2, snapshot.Cubes.Count);
        Assert.All(snapshot.Cubes, c => Assert.Equal(HiddenCubeStatus.Opened, c.Status));
        Assert.All(snapshot.Cubes, c => Assert.True(c.OpenedBySelf));
        // Opened cubes are kept for a minute, then forgotten.
        Assert.Empty(radar.Snapshot(last.AddMinutes(2)).Cubes);
    }

    [Fact]
    public void Opening_is_reported_between_start_and_done()
    {
        var radar = new HiddenCubeRadar();
        var openStart = TwoCubes.First(f => f.Op == "3836").T;
        Feed(radar, TwoCubes, t => t <= openStart);
        var cube = radar.Snapshot(DateTimeOffset.FromUnixTimeMilliseconds(openStart)).Cubes.Single(c => c.Status == HiddenCubeStatus.Opening);
        Assert.Equal(65509u, cube.ObjectId);
    }

    [Fact]
    public void Map_load_and_teleport_give_the_own_position_and_template_1200041_is_a_cube()
    {
        var radar = new HiddenCubeRadar();
        var appeared = new List<HiddenCubeView>();
        radar.CubeAppeared += appeared.Add;
        var spawn = Teleport.First(f => f.Op == "3436").T;
        Feed(radar, Teleport, t => t <= spawn);

        var snapshot = radar.Snapshot(DateTimeOffset.FromUnixTimeMilliseconds(spawn));
        Assert.Equal(1010, snapshot.MapId);
        Assert.NotNull(snapshot.Own);
        var cube = Assert.Single(appeared);
        Assert.Equal(55235u, cube.ObjectId);
        Assert.Equal(1200041u, cube.Template);
        Assert.Equal(70962.0, cube.X, 0);
        Assert.Equal(99276.0, cube.Y, 0);
    }

    [Fact]
    public void A_template_opened_with_the_key_is_learned()
    {
        var radar = new HiddenCubeRadar(new HiddenCubeRadarOptions { Templates = new Dictionary<uint, HiddenCubeTemplate>() });
        var learned = new List<HiddenCubeTemplate>();
        radar.TemplateLearned += learned.Add;
        Feed(radar, Teleport);
        Assert.Equal(1200041u, Assert.Single(learned).Template);
        Assert.Contains(radar.Templates, t => t.Template == 1200041 && t.Status == "key-item");
    }

    [Fact]
    public void A_spawn_on_a_known_spot_teaches_its_template()
    {
        var radar = new HiddenCubeRadar(new HiddenCubeRadarOptions { Templates = new Dictionary<uint, HiddenCubeTemplate>() });
        radar.SetSpots([new HiddenCubeSpot(70962.4, 99275.6)]);
        var appeared = new List<HiddenCubeView>();
        radar.CubeAppeared += appeared.Add;
        Feed(radar, Teleport, t => t <= Teleport.First(f => f.Op == "3436").T);
        Assert.True(Assert.Single(appeared).Learned);
    }

    [Fact]
    public void An_out_of_view_cube_that_is_not_sent_again_nearby_is_gone()
    {
        var radar = new HiddenCubeRadar();
        var spawnFrame = Frame(Teleport.First(f => f.Op == "3436"));
        radar.OnMessage(spawnFrame.Opcode, spawnFrame.Body, spawnFrame.At);
        // Left the view range (35 36 reason 01).
        radar.OnMessage(HiddenCubeMessages.Removed, [0xC3, 0xAF, 0x03, 0x01], spawnFrame.At.AddSeconds(5));
        Assert.Equal(HiddenCubeStatus.OutOfView, radar.Snapshot(spawnFrame.At.AddSeconds(5)).Cubes.Single().Status);
        // We fly back next to it; the server does not send it again within the grace period.
        radar.SetOwnPosition(70962, 99276 + 2_000, 8796, spawnFrame.At.AddSeconds(60));
        Assert.Equal(HiddenCubeStatus.OutOfView, radar.Snapshot(spawnFrame.At.AddSeconds(61)).Cubes.Single().Status);
        Assert.Equal(HiddenCubeStatus.Gone, radar.Snapshot(spawnFrame.At.AddSeconds(64)).Cubes.Single().Status);
    }

    // Cube Radar 0.11.0: hide cubes nobody can collect, drop cubes without news (tests/RadarEngineTests.cs).
    private static readonly byte[] LeftView65509 = [0xE5, 0xFF, 0x03, 0x01];
    private static readonly byte[] LeftView34438 = [0x86, 0x8D, 0x02, 0x01];

    private static (DateTimeOffset At, ushort Opcode, byte[] Body) Spawn(uint objectId) =>
        Frame(TwoCubes.Where(f => f.Op == "3436").ElementAt(objectId == 65509 ? 0 : 1));

    [Fact]
    public void A_hidden_cube_is_left_out_stays_hidden_when_sent_again_and_comes_back_on_unhide()
    {
        var radar = new HiddenCubeRadar();
        var appeared = 0;
        radar.CubeAppeared += _ => appeared++;
        var spawn = Spawn(65509);
        radar.OnMessage(spawn.Opcode, spawn.Body, spawn.At);

        Assert.True(radar.Hide(65509));
        Assert.False(radar.Hide(65509)); // already hidden
        Assert.False(radar.Hide(12345)); // unknown
        var snapshot = radar.Snapshot(spawn.At);
        Assert.Empty(snapshot.Cubes);
        Assert.Equal(1, snapshot.HiddenCubes);
        Assert.Null(radar.Nearest());

        radar.OnMessage(HiddenCubeMessages.Removed, LeftView65509, spawn.At.AddSeconds(1));
        radar.OnMessage(spawn.Opcode, spawn.Body, spawn.At.AddSeconds(9)); // back in view: no alarm, still hidden
        Assert.Equal(1, appeared);
        Assert.Empty(radar.Snapshot(spawn.At.AddSeconds(9)).Cubes);

        Assert.Equal(1, radar.UnhideAll());
        snapshot = radar.Snapshot(spawn.At.AddSeconds(10));
        Assert.Equal(HiddenCubeStatus.Visible, snapshot.Cubes.Single().Status);
        Assert.Equal(0, snapshot.HiddenCubes);
    }

    [Fact]
    public void A_cube_without_news_expires_and_shows_up_as_new_when_sent_again()
    {
        var radar = new HiddenCubeRadar(new HiddenCubeRadarOptions { Expire = TimeSpan.FromMinutes(10) });
        var appeared = 0;
        radar.CubeAppeared += _ => appeared++;
        var spawn = Spawn(65509);
        var t = spawn.At;
        radar.OnMessage(spawn.Opcode, spawn.Body, t);

        Assert.Single(radar.Snapshot(t.AddMinutes(9)).Cubes);
        radar.OnMessage(HiddenCubeMessages.Removed, LeftView65509, t.AddMinutes(9)); // leaving view is news: 10 minutes again
        Assert.Equal(HiddenCubeStatus.OutOfView, radar.Snapshot(t.AddMinutes(19)).Cubes.Single().Status);

        var changed = 0;
        radar.Changed += () => changed++;
        Assert.Empty(radar.Snapshot(t.AddMinutes(19).AddSeconds(1)).Cubes);
        Assert.Equal(1, changed);

        radar.OnMessage(spawn.Opcode, spawn.Body, t.AddMinutes(25)); // still there after all: a new sighting with alarm
        Assert.Equal(2, appeared);
        Assert.Equal(HiddenCubeStatus.Visible, radar.Snapshot(t.AddMinutes(25)).Cubes.Single().Status);
    }

    [Fact]
    public void Without_expiry_a_visible_cube_stays()
    {
        var radar = new HiddenCubeRadar(); // the engine's default: no expiry
        var spawn = Spawn(65509);
        radar.OnMessage(spawn.Opcode, spawn.Body, spawn.At);
        Assert.Single(radar.Snapshot(spawn.At.AddMinutes(120)).Cubes);
        radar.SetExpire(TimeSpan.FromMinutes(5));
        Assert.Empty(radar.Snapshot(spawn.At.AddMinutes(121)).Cubes);
    }

    [Fact]
    public void A_hidden_cube_dropped_by_expiry_stays_hidden_and_silent_when_sent_again()
    {
        var radar = new HiddenCubeRadar(new HiddenCubeRadarOptions { Expire = TimeSpan.FromMinutes(10) });
        var appeared = 0;
        radar.CubeAppeared += _ => appeared++;
        var spawn = Spawn(65509);
        radar.OnMessage(spawn.Opcode, spawn.Body, spawn.At);
        radar.Hide(65509);

        Assert.Equal(0, radar.Snapshot(spawn.At.AddMinutes(11)).HiddenCubes); // dropped
        radar.OnMessage(spawn.Opcode, spawn.Body, spawn.At.AddMinutes(12));
        var snapshot = radar.Snapshot(spawn.At.AddMinutes(12));
        Assert.Empty(snapshot.Cubes);
        Assert.Equal(1, snapshot.HiddenCubes);
        Assert.Equal(1, appeared);
    }

    [Fact]
    public void HideNearest_takes_the_nearest_visible_cube_then_the_next()
    {
        var radar = new HiddenCubeRadar();
        var first = Spawn(65509);
        var second = Spawn(34438);
        radar.OnMessage(first.Opcode, first.Body, second.At);
        radar.OnMessage(second.Opcode, second.Body, second.At);
        radar.SetOwnPosition(-50_205, 126_283 + 195, null, second.At); // right next to cube 65509

        Assert.Equal(65509u, radar.Nearest()?.ObjectId);
        Assert.Equal(65509u, radar.HideNearest());
        Assert.Equal(34438u, radar.Nearest()?.ObjectId);

        radar.OnMessage(HiddenCubeMessages.Removed, LeftView34438, second.At.AddSeconds(1)); // out of view: still the target
        Assert.Equal(34438u, radar.Nearest()?.ObjectId);
        Assert.Equal(34438u, radar.HideNearest());
        Assert.Null(radar.HideNearest());
        Assert.Equal(2, radar.Snapshot(second.At.AddSeconds(2)).HiddenCubes);
    }

    [Fact]
    public void Unrelated_records_and_garbage_are_ignored()
    {
        var radar = new HiddenCubeRadar();
        var changed = 0;
        radar.Changed += () => changed++;
        radar.OnMessage(0x900D, [1, 2, 3], DateTimeOffset.UtcNow);
        radar.OnMessage(HiddenCubeMessages.Spawn, [0xFF, 0xFF], DateTimeOffset.UtcNow);
        radar.OnMessage(HiddenCubeMessages.Removed, [], DateTimeOffset.UtcNow);
        Assert.Equal(0, changed);
        Assert.Empty(radar.Snapshot(DateTimeOffset.UtcNow).Cubes);
    }
}
