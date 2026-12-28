using JuEngine.Core;
using JuLab.Assets;
using Xunit;

namespace JuLab.AssetTests;

public sealed class NativeSaveTests
{
    const string Pack = "Test pack";
    const string Level = "room";

    static LevelDocument Room(int width = 10, int height = 8)
    {
        var cells = Enumerable.Repeat(byte.MaxValue, width * height * 5).ToArray();
        for (int p = 0; p < width * height; p++)
            if (p % width == 0 || p % width == width - 1 || p / width == 0 || p / width >= 6)
                cells[p * 5 + 2] = 0;
        return new(width, height, cells, [new(0, 2, 5), new(10, 8, 2)]);
    }

    // Independent of the live actor writer. Each record starts with tag, ID,
    // offsets, type and cell coordinates, followed by its type-specific tail.
    static byte[] Player => [0,0, 1,0,0,0, 0,0,0,0, 0,3,5, 0,0,3,0,0];
    static byte[] Enemy => [0,0, 2,0,0,0, 0,0,0,0, 10,7,2, 0,0,0,0,0,0,0];
    static SaveEnvelope Save() => new(4, 2, Pack, 10, 8, 12345, 600, 270000,
        7, 3, 1, 0, 0, 0, 0, 0, new DateTime(2026, 1, 2), 2,
        Room().Cells.ToArray(), [..Player, ..Enemy], new byte[SaveEnvelope.PreviewSize]);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BlueBeetleProbesUnderTheFrontOccupant(bool roundPresent)
    {
        var game = Restore(Save());
        var beetle = Assert.Single(game.S.Shafts!);
        beetle.Kind = game.S.Item[27] = 11;
        beetle.Direction = 0;
        beetle.Travel = null;
        game.S.Item[26] = 10;
        if (roundPresent)
            game.S.Grenades!.Rounds.Add(new Grenade { Cell = 26, From = 26, Period = 40 });
        game.AdvanceControls(10, 0);
        Assert.Equal(roundPresent, beetle.Attacking);
        Assert.Equal(10, game.S.Item[26]);
    }

    [Fact]
    public void StationaryColaFallsAfterSupportIsRemovedAndBurstsOnArrival()
    {
        static Cavern Run()
        {
            byte[] can = [0,0,3,0,0,0,0,0,0,0,12,5,3,0,0,0,80,0,0,4];
            var game = Restore(Save() with { Count = 3, Objects = [..Player, ..Enemy, ..can] });
            game.AdvanceControls(10, 0);
            var body = Assert.Single(game.S.Hazards!);
            Assert.Equal(35, body.Cell);
            game.S.Ground[45] = 255;
            game.S.Ground[55] = 14;
            game.AdvanceControls(10, 0);
            Assert.Equal(45, body.Cell);
            Assert.Equal(1, body.Stage);
            Assert.Equal(320, body.Remaining);
            for (int i = 0; i < 32; i++) game.AdvanceControls(10, 0);
            Assert.Equal(12, game.S.Item[45]);
            game.AdvanceControls(10, 0);
            Assert.Equal(-1, game.S.Item[45]);
            Assert.Contains(game.S.Grenades!.Effects, e => e.Cell == 45 && e.Center);
            Assert.Contains(game.Events, e => e.Sound == "colaHit");
            return game;
        }
        var a = Run();
        var b = Run();
        Assert.Equal(a.S.Grenades!.RandomState, b.S.Grenades!.RandomState);
        Assert.Equal(a.S.Score, b.S.Score);
    }

    [Theory]
    [InlineData(0, 45)]
    [InlineData(10, 45)]
    [InlineData(20, 25)]
    public void WeightsReadGravityAfterTheBonusClock(int timeLeft, int destination)
    {
        byte[] weight = [0,0,3,0,0,0,0,0,0,0,17,5,3,0,0,0,100,0,0,4];
        var game = Restore(Save() with { Count = 3, Objects = [..Player, ..Enemy, ..weight] });
        game.S.Ground[45] = 255;
        game.S.Motion!.AntiGravityMs = timeLeft;
        game.AdvanceControls(10, 0);
        Assert.Equal(destination, Assert.Single(game.S.Hazards!).Cell);
        Assert.Equal(17, game.S.Item[destination]);
        Assert.Equal(-1, game.S.Item[35]);
    }

    [Theory]
    [InlineData(true, 25)]
    [InlineData(false, 45)]
    public void ReleaseAndFirstReservationUseTheSameGravity(bool upward, int destination)
    {
        var game = Restore(Save());
        var clock = game.S.Grenades!;
        game.S.Motion!.AntiGravityMs = upward ? 200 : 0;
        game.S.Ground[45] = 255;
        clock.Target = 35;
        clock.Period = 40;
        clock.Direction = 2;
        clock.FollowThrough = true;
        clock.Phase = clock.Clip.Length - 0.1f;
        game.AdvanceControls(10, 0);
        var round = Assert.Single(clock.Rounds);
        Assert.True(round.Falling);
        Assert.Equal(destination, round.Cell);
        Assert.Equal(35, round.From);
        Assert.Equal(320, round.Remaining);
        Assert.Equal(6, game.S.Ammo[0]);
    }

    [Theory]
    [InlineData(true, 35)]
    [InlineData(false, 36)]
    public void InvertedGravityChecksTheUpperDiagonal(bool enemyEnters, int cell)
    {
        byte[] rock = [0,0,3,0,0,0,0,0,0,0,6,5,3,0,0,0,80,0,0,4];
        var game = Restore(Save() with { Count = 3, Objects = [..Player, ..Enemy, ..rock] });
        // The beetle starts next to the upper-right diagonal (26).
        var beetle = Assert.Single(game.S.Shafts!);
        beetle.Travel = null;
        beetle.Direction = 0;
        beetle.Remaining = enemyEnters ? 0 : 60;
        game.S.Motion!.AntiGravityMs = 500;
        game.S.Ground[25] = 0;
        game.S.Ground[24] = 14;
        game.S.Ground[45] = 255;
        game.AdvanceControls(10, 0);
        Assert.Equal(enemyEnters ? 26 : 27, beetle.Cell);
        Assert.Equal(cell, Assert.Single(game.S.Hazards!).Cell);
        Assert.Equal(6, game.S.Item[cell]);
    }

    [Theory]
    [InlineData(true, 40)]
    [InlineData(false, -1)]
    public void LeavingEnemyRestoresOnlyAPresentGrenade(bool present, int expected)
    {
        var game = Restore(Save());
        var enemy = Assert.Single(game.S.Shafts!);
        enemy.Direction = 0;
        enemy.Travel = null;
        if (present)
            game.S.Grenades!.Rounds.Add(new Grenade { Cell = 27, From = 27, Remaining = 90, Period = 40 });
        game.AdvanceControls(10, 0);
        Assert.Equal(26, enemy.Cell);
        Assert.Equal(expected, game.S.Item[27]);
    }

    [Theory]
    [InlineData(56, true)]
    [InlineData(69, true)]
    [InlineData(75, true)]
    [InlineData(45, false)]
    public void DiggingRetiresOnlyAnAttachedOverlay(int material, bool attached)
    {
        var save = Save();
        save.Objects[15] = 2;
        const int position = 54 * 5 + 3;
        save.Grid[position - 1] = 2;
        save.Grid[position] = (byte)material;
        var game = Restore(save);
        Assert.Contains(game.S.Surfaces!, c => c.Position == position);
        game.AdvanceControls(10, 4);
        Assert.Equal(54, game.Player);
        Assert.Equal(255, game.S.Ground[54]);
        Assert.Equal(attached ? 255 : material, game.S.ImportedLayers![position]);
        Assert.Equal(!attached, game.S.Surfaces!.Any(c => c.Position == position));
    }

    [Theory]
    [InlineData(27)]
    [InlineData(38)]
    public void VerticalFallPreservesPassableMarkers(int marker)
    {
        byte[] stone = [0,0,3,0,0,0,0,0,0,0,6,5,3,0,0,0,80,0,0,4];
        var save = Save() with { Count = 3, Objects = [..Player, ..Enemy, ..stone] };
        var map = Room();
        var game = NativeSave.Import(SaveEnvelope.Decode(save.Encode()), map, Level, Pack)
            .Snapshot.Restore(map, Level);
        game.S.Item[45] = marker;
        game.AdvanceControls(10, 0);
        Assert.Equal(6, game.S.Item[45]);
        Assert.Equal(marker, Assert.Single(game.S.Hazards!).CoveredMarker);
        for (int tick = 0; tick < 33; tick++) game.AdvanceControls(10, 0);
        Assert.Equal(6, game.S.Item[55]);
        Assert.Equal(marker, game.S.Item[45]);
    }

    [Theory]
    [InlineData(6)]
    [InlineData(5)]
    public void FallingBodyMeetsGrenadeOnItsLastStep(int kind)
    {
        byte[] body = [0,0,3,0,0,0,0,0,0,0,(byte)kind,5,4,0,0,1,80,0,0,4];
        var save = Save() with { Count = 3, Objects = [..Player, ..Enemy, ..body] };
        save.Grid[55 * 5 + 2] = 2;
        var map = Room();
        var game = NativeSave.Import(SaveEnvelope.Decode(save.Encode()), map, Level, Pack)
            .Snapshot.Restore(map, Level);
        var actor = Assert.Single(game.S.Hazards!);
        actor.Remaining = 10;
        game.S.Rolling[45] = true;
        var clock = game.S.Grenades!;
        clock.Rounds.Add(new Grenade { Cell = 45, From = 45, Period = 40 });
        game.AdvanceControls(10, 0);
        if (kind == 6)
        {
            Assert.Equal(0, actor.Stage);
            Assert.Equal(45, Assert.Single(clock.Rounds).Cell);
            Assert.Equal(6, game.S.Item[45]);
        }
        else
        {
            Assert.Empty(clock.Rounds);
            Assert.Equal(2, clock.Effects.Count(e => e.Center && e.Cell == 45));
        }
    }

    [Theory]
    [InlineData(27)]
    [InlineData(38)]
    [InlineData(40)]
    public void RecoveredRoundPreservesMarkerAndReplaysDeterministically(int occupant)
    {
        static Cavern Run(int occupant)
        {
            var save = Save();
            save.Objects[15] = 2;
            var game = Restore(save);
            game.S.Item[54] = occupant;
            game.S.Grenades!.Rounds.Add(new Grenade { Cell = 54, From = 54, Period = 40 });
            game.AdvanceControls(10, 4);
            Assert.Equal(54, game.Player);
            Assert.Equal(8, game.S.Ammo[0]);
            Assert.Empty(game.S.Grenades.Rounds);
            Assert.Equal(occupant == 40 ? -1 : occupant, game.S.Item[54]);
            Assert.Contains(game.Events, e => e.Sound == "pickup");
            return game;
        }
        var a = Run(occupant);
        var b = Run(occupant);
        Assert.Equal(a.S.Grenades!.RandomState, b.S.Grenades!.RandomState);
        Assert.Equal(a.S.Score, b.S.Score);
    }

    [Theory]
    [InlineData(27)]
    [InlineData(38)]
    public void MarkerDoesNotHideGrenadeFromGreenEnemy(int marker)
    {
        var game = Restore(Save());
        var enemy = Assert.Single(game.S.Shafts!);
        enemy.Direction = 0;
        enemy.Travel = null;
        game.S.Item[26] = marker;
        game.S.Grenades!.Rounds.Add(new Grenade { Cell = 26, From = 26, Period = 40 });
        game.AdvanceControls(10, 0);
        Assert.True(enemy.Turning);
        Assert.Equal(27, enemy.Cell);
        Assert.Equal(marker, game.S.Item[26]);
        Assert.Equal(36, Assert.Single(game.S.Grenades.Rounds).Cell);
    }

    [Fact]
    public void GreenArrivalOnHeroStartsObstructionTurnImmediately()
    {
        var game = Restore(Save());
        var enemy = Assert.Single(game.S.Shafts!);
        enemy.Travel = null;
        enemy.Remaining = 10;
        game.S.Hero = enemy.Cell;
        game.AdvanceControls(10, 0);
        Assert.True(enemy.Turning);
        Assert.Equal(0, enemy.Remaining);
    }

    [Fact]
    public void ExpiringCentreFreesSupportBeforeTheCoveredGrenadeMoves()
    {
        var game = Restore(Save());
        var clock = game.S.Grenades!;
        game.S.Ground[45] = 14;
        game.S.Item[35] = 40;
        clock.Rounds.Add(new Grenade { Cell = 35, From = 35, Period = 40 });
        clock.Effects.Add(new Blast { Cell = 35, Period = 50, Phase = 3.9f, Center = true });
        game.AdvanceControls(10, 0);
        var round = Assert.Single(clock.Rounds);
        Assert.True(round.Falling);
        Assert.Equal(45, round.Cell);
        Assert.Equal(320, round.Remaining);
    }

    [Theory]
    [InlineData(32)]
    [InlineData(40)]
    public void GrenadeRollsOffRoundedOccupant(int support)
    {
        var game = Restore(Save());
        var clock = game.S.Grenades!;
        game.S.Ground[45] = 255;
        game.S.Ground[46] = 255;
        game.S.Ground[36] = 255;
        game.S.Ground[34] = 0;
        game.S.Item[35] = 40;
        game.S.Item[45] = support;
        game.S.Ground[55] = 14; // Flat support keeps the lower round in place.
        if (support == 40)
            clock.Rounds.Add(new Grenade { Cell = 45, From = 45, Period = 40 });
        var upper = new Grenade { Cell = 35, From = 35, Period = 40 };
        clock.Rounds.Add(upper);
        game.AdvanceControls(10, 0);
        Assert.Equal(36, upper.Cell);
        Assert.False(upper.Falling);
    }

    [Theory]
    [InlineData(true, 6)]
    [InlineData(false, 7)]
    public void DeathReleasesOnlyCommittedThrow(bool committed, int remaining)
    {
        var game = Restore(Save());
        var clock = game.S.Grenades!;
        clock.Target = 54;
        clock.FollowThrough = committed;
        clock.Period = 75;
        game.S.Motion!.Energy = 10;
        game.AdvanceControls(10, 0);
        Assert.Equal(remaining, game.S.Ammo[0]);
        Assert.Equal(committed ? 1 : 0, clock.Rounds.Count);
        Assert.Equal(35, game.S.Motion.Stage);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 2)]
    public void GrowthDecisionSeesAnExpandingRing(bool blocked, int stage)
    {
        var game = Restore(Save());
        game.S.Item[35] = 8;
        var spore = new SporeClock { Cell = 35, Sequence = 4, Stage = 1, Phase = 5.95f, Period = 100 };
        game.S.Spores = [spore];
        foreach (var cell in new[] { 25, 34, 36, 45 })
        {
            game.S.Ground[cell] = 255;
            if (blocked) game.S.Grenades!.Effects.Add(new Blast { Cell = cell, Period = 50 });
        }
        game.AdvanceControls(10, 0);
        Assert.Equal(stage, spore.Stage);
        Assert.InRange(spore.Timer, 3000, 4999);
    }

    [Fact]
    public void TreasureCanRollOnArrivingRound()
    {
        byte[] record = [0,0,3,0,0,0,0,0,0,0,34,5,3,0,0,0,80,0,0,4];
        var game = Restore(Save() with { Count = 3, Objects = [..Player, ..Enemy, ..record] });
        game.S.Ground[45] = game.S.Ground[46] = 255;
        game.S.Ground[34] = 0;
        game.S.Item[45] = 40;
        game.S.Grenades!.Rounds.Add(new Grenade { Cell = 45, From = 35, Period = 42, Falling = true, Remaining = 10 });
        game.AdvanceControls(10, 0);
        Assert.Equal(36, Assert.Single(game.S.Hazards!).Cell);
        Assert.Contains(game.Events, e => e.Sound is "push" or "roll2" or "roll3");
    }

    [Fact]
    public void DirectStrikeIgnitesFallingGrenade()
    {
        var game = Restore(Save());
        var enemy = Assert.Single(game.S.Shafts!);
        enemy.Kind = game.S.Item[27] = 11;
        enemy.Travel = null;
        enemy.Direction = 0;
        enemy.Attacking = true;
        enemy.Period = 50;
        enemy.Phase = 7.9f;
        game.S.Item[26] = 40;
        var clock = game.S.Grenades!;
        clock.Rounds.Add(new Grenade { Cell = 26, From = 16, Period = 40, Falling = true, Remaining = 170 });
        game.AdvanceControls(10, 0);
        Assert.Empty(clock.Rounds);
        Assert.Contains(clock.Effects, e => e.Center && e.Cell == 26);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void LandingFoodCrushesEnemyWithoutTreasureCue(byte food)
    {
        byte[] record = [0,0,3,0,0,0,0,0,0,0,food,7,1,0,0,1,80,0,0,4];
        var game = Restore(Save() with { Count = 3, Objects = [..Player, ..record, ..Enemy] });
        var enemy = Assert.Single(game.S.Shafts!);
        enemy.Travel = null;
        enemy.Remaining = 60;
        var body = Assert.Single(game.S.Hazards!);
        body.Stage = 1;
        game.S.Rolling[17] = true;
        game.AdvanceControls(10, 0);
        Assert.Empty(game.S.Shafts!);
        Assert.False(game.S.Rolling[17]);
        Assert.Contains(game.S.Grenades!.Effects, e => e.Center && e.Cell == 27);
        Assert.DoesNotContain(game.Events, e => e.Sound.StartsWith("gemFall"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PressurePlaysLandingOnlyForFallingGems(bool falling)
    {
        byte[] record = [0,0,3,0,0,0,0,0,0,0,31,5,3,0,0,0,80,0,0,4];
        var game = Restore(Save() with { Count = 3, Objects = [..Player, ..Enemy, ..record] });
        var body = Assert.Single(game.S.Hazards!);
        body.Stage = falling ? 1 : 0;
        body.Remaining = falling ? 100 : 0;
        game.S.Rolling[35] = falling;
        game.S.Grenades!.Effects.Add(new Blast { Cell = 34, Center = true, Period = 50, Phase = 3.9f });
        game.AdvanceControls(10, 0);
        Assert.Equal(falling, game.Events.Exists(e => e.Sound.StartsWith("gemFall")));
        Assert.Contains(game.Events, e => e.Sound.StartsWith("gemBreak"));
    }

    [Fact]
    public void GrenadeRollsOffAStationaryBottle()
    {
        byte[] glass = [0,0,3,0,0,0,0,0,0,0,5,5,5,0,0,0,80,0,0,4];
        var save = Save() with { Count = 3, Objects = [..Player, ..Enemy, ..glass] };
        save.Grid[44 * 5 + 2] = 2;
        var map = Room();
        var game = NativeSave.Import(SaveEnvelope.Decode(save.Encode()), map, Level, Pack)
            .Snapshot.Restore(map, Level);
        game.S.Grenades!.Rounds.Add(new Grenade { From = 45, Cell = 45, Period = 40 });
        game.S.Item[45] = 40;
        game.AdvanceControls(10, 0);
        Assert.Equal(46, Assert.Single(game.S.Grenades.Rounds).Cell);
        Assert.Equal(5, game.S.Item[55]);
        Assert.Equal(-1, game.S.Item[45]);
    }

    [Fact]
    public void RemovedGrowthDoesNotKeepItsTimerForTheNextOccupant()
    {
        var game = Restore(Save());
        game.S.Item[56] = 8;
        game.S.Spores = [new SporeClock { Cell = 56, Sequence = 3, Stage = 1, Period = 105, Timer = 400 }];
        game.S.Grenades!.Effects.Add(new Blast { Cell = 57, Center = true, Period = 50, Phase = 3.9f });
        game.AdvanceControls(10, 0);
        Assert.NotEqual(8, game.S.Item[56]);
        Assert.Empty(game.S.Spores);
        game.S.Item[56] = 8;
        game.S.Spores.Add(new SporeClock { Cell = 56, Sequence = 4, Stage = 1, Period = 110, Timer = 750 });
        game.AdvanceControls(10, 0);
        Assert.Equal(740, Assert.Single(game.S.Spores).Timer);
    }

    [Fact]
    public void BlueStrikeIgnitesAMovingBottle()
    {
        byte[] bottle = [0,0,3,0,0,0,0,0,0,0,5,6,2,0,0,1,80,0,0,4];
        var game = Restore(Save() with { Count = 3, Objects = [..Player, ..Enemy, ..bottle] });
        var enemy = Assert.Single(game.S.Shafts!);
        enemy.Kind = game.S.Item[27] = 11;
        enemy.Travel = null;
        enemy.Direction = 0;
        enemy.Attacking = true;
        enemy.Period = 50;
        enemy.Phase = 7.9f;
        game.S.Rolling[26] = true;
        Assert.Single(game.S.Hazards!).Remaining = 190;
        game.AdvanceControls(10, 0);
        Assert.Equal(-1, game.S.Item[26]);
        Assert.Contains(game.S.Grenades!.Effects, e => e.Cell == 26 && e.Center);
    }

    [Fact]
    public void DirectWeightImpactCreatesCentreInTheGrenadesReservedCell()
    {
        byte[] weight = [0,0,3,0,0,0,0,0,0,0,17,5,4,0,0,1,130,0,0,4];
        var save = Save() with { Count = 3, Objects = [..Player, ..Enemy, ..weight] };
        var map = Room();
        var game = NativeSave.Import(SaveEnvelope.Decode(save.Encode()), map, Level, Pack)
            .Snapshot.Restore(map, Level);
        var clock = game.S.Grenades!;
        clock.Rounds.Add(new Grenade { From = 45, Cell = 55, Falling = true, Period = 44 });
        game.S.Item[55] = 40;
        game.AdvanceControls(10, 0);
        Assert.Empty(clock.Rounds);
        Assert.Contains(clock.Effects, e => e.Cell == 55 && e.Center);
        game.AdvanceControls(10, 0);
        Assert.Equal(17, game.S.Item[45]);
        Assert.Equal(-1, game.S.Item[55]);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void FallingPickupMovesItsClockAndBlocksThePushDestination(int kind)
    {
        byte[] pickup = [0,0,3,0,0,0,0,0,0,0,(byte)kind,4,4,0,0,0,80,0,0,4];
        byte[] rock = [0,0,4,0,0,0,0,0,0,0,6,5,5,0,0,0,80,0,0,4];
        var save = Save() with { Count = 4, Objects = [..Player, ..Enemy, ..pickup, ..rock] };
        save.Objects[11] = 6;
        save.Objects[15] = 0;
        save.Grid[54 * 5 + 2] = 2;
        var map = Room();
        var game = NativeSave.Import(SaveEnvelope.Decode(save.Encode()), map, Level, Pack)
            .Snapshot.Restore(map, Level);
        game.AdvanceControls(10, 0);
        Assert.Equal(kind, game.S.Item[44]);
        game.S.Ground[54] = 255;
        game.AdvanceControls(10, 0);
        Assert.Equal(-1, game.S.Item[44]);
        Assert.Equal(kind, game.S.Item[54]);
        Assert.Equal(54, Assert.Single(game.S.LoadEffects ?? game.S.ActiveEffects!, e => e.Kind == kind).Cell);
        for (int tick = 0; tick < 40; tick++) game.AdvanceControls(10, 1);
        Assert.Equal(56, game.Player);
        Assert.Equal(6, game.S.Item[55]);
        Assert.Equal(kind, game.S.Item[54]);
    }

    [Theory]
    [InlineData(0, 53)]
    [InlineData(1000, 54)]
    public void FrozenOccupantAllowsEntryAndCanMoveToTheVacatedCell(int freezeMs, int expected)
    {
        var save = Save() with { Freeze = freezeMs };
        save.Objects[15] = 2;
        save.Objects[Player.Length + 11] = 4;
        save.Objects[Player.Length + 12] = 5;
        save.Objects[^1] = 4;
        var game = Restore(save);
        game.AdvanceControls(10, 4);
        Assert.Equal(expected, game.Player);
        Assert.Equal(save.Score, game.S.Score);
        Assert.Equal(freezeMs > 0 ? 53 : 54, Array.IndexOf(game.S.Item, 10));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void WeaponReleaseAfterImportDebitsOnlyTheSelectedSlot(int slot)
    {
        var save = Save();
        save.Objects[15] = 2;
        var game = Restore(save);
        game.RequestStock(slot);
        var expected = new[] { 7, 3, 1 };
        game.AdvanceControls(10, 16);
        Assert.Equal(expected, game.S.Ammo);
        expected[slot]--;
        for (int tick = 0; tick < 120; tick++) game.AdvanceControls(10, 0);
        Assert.Equal(expected, game.S.Ammo);
        Assert.Equal(53, game.Player);
        Assert.False(game.S.Grenades!.Busy);
        Assert.False(game.S.Spray?.Busy ?? false);
        Assert.False(game.S.Bombs?.Busy ?? false);
    }

    [Theory]
    [InlineData(31)]
    [InlineData(32)]
    [InlineData(33)]
    [InlineData(34)]
    [InlineData(35)]
    [InlineData(36)]
    [InlineData(37)]
    [InlineData(39)]
    public void ImportedRestingTreasureHitsTheHeroOnlyOnLanding(int kind)
    {
        byte[] treasure = [0,0,3,0,0,0,0,0,0,0,(byte)kind,3,3,0,0,0,80,0,0,4];
        var save = Save() with { Count = 3, Objects = [..Player, ..Enemy, ..treasure] };
        var map = Room();
        var game = NativeSave.Import(SaveEnvelope.Decode(save.Encode()), map, Level, Pack)
            .Snapshot.Restore(map, Level);
        for (int tick = 0; tick < 33; tick++) game.AdvanceControls(10, 0);
        Assert.Equal(kind, game.S.Item[43]);
        int before = game.Energy;
        Assert.True(before > 260000);
        game.AdvanceControls(10, 0);
        Assert.Equal(before - 202500 - 10, game.Energy);
        game.AdvanceControls(10, 0);
        Assert.Equal(before - 202500 - 20, game.Energy);
    }

    [Theory]
    [InlineData(28)]
    [InlineData(29)]
    public void EntryCompletionOnlySpendsOneStep(int entry)
    {
        var save = Save();
        save.Objects[15] = (byte)entry;
        var game = Restore(save);
        var motion = game.S.Motion!;
        for (int tick = 0; tick < 420 && motion.Stage != 3; tick++)
            game.AdvanceControls(10, 0);
        Assert.Equal(3, motion.Stage);
        Assert.Equal(0f, motion.Phase);
        game.AdvanceControls(10, 0);
        Assert.Equal(PlayerTrack.Progress(0, 10, motion.Period), motion.Phase);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ImportDefersWeaponWhileBlastOccupiesTheTarget(int slot)
    {
        var save = Save();
        save.Objects[15] = 2;
        var game = Restore(save);
        game.RequestStock(slot);
        var clock = game.S.Grenades!;
        clock.Effects.Add(new Blast { Cell = 54, Center = true, Period = 90 });
        game.AdvanceControls(10, 16);
        Assert.False(clock.Busy);
        Assert.False(game.S.Spray?.Busy ?? false);
        Assert.Equal(new[] { 7, 3, 1 }, game.S.Ammo);
        clock.Effects.Clear();
        game.AdvanceControls(10, 16);
        Assert.Equal(slot == 0, clock.Busy);
        Assert.Equal(slot == 1, game.S.Spray?.Busy ?? false);
    }

    [Fact]
    public void ObstructedEnemyTurnsOnArrival()
    {
        var save = Save();
        save.Objects[^1] = 4;
        // The support keeps the resting grenade at the reserved cell.
        save.Grid[37 * 5 + 2] = 14;
        var game = Restore(save);
        var enemy = Assert.Single(game.S.Shafts!);
        enemy.From = enemy.Cell + 1;
        enemy.Remaining = 20;
        enemy.Direction = 0;
        game.S.Grenades!.Rounds.Add(new Grenade { From = enemy.Cell, Cell = enemy.Cell, Period = 40 });
        game.AdvanceControls(10, 0);
        Assert.Equal(0, enemy.Stage);
        game.AdvanceControls(10, 0);
        Assert.Equal(4, enemy.Stage);
        Assert.Equal(0, enemy.Remaining);
        Assert.Equal(27, enemy.Cell);
    }

    [Fact]
    public void GrenadeReleaseAcceptsTurnWithoutAdvancingTheNewStrip()
    {
        var save = Save();
        save.Objects[15] = 2;
        var game = Restore(save);
        game.AdvanceControls(10, 16);
        Assert.True(game.S.Grenades!.Busy);
        for (int tick = 0; tick < 100 && game.S.Grenades.Busy; tick++)
            game.AdvanceControls(10, 2);
        Assert.False(game.S.Grenades.Busy);
        Assert.Equal(6, game.S.Ammo[0]);
        Assert.InRange(game.S.Motion!.Stage, 64, 71);
        Assert.Equal(0f, game.S.Motion.Phase);
        Assert.Equal(53, game.Player);
    }

    [Fact]
    public void ImportedMineCanBePushedDownIntoEarth()
    {
        byte[] mine = [0,0,3,0,0,0,0,0,0,0,13,3,4,0,0,0,80,0,0,4];
        var save = Save() with { Count = 3, Objects = [..Player, ..Enemy, ..mine] };
        save.Objects[12] = 3;
        save.Grid[53 * 5 + 2] = 2;
        var map = Room();
        var game = NativeSave.Import(SaveEnvelope.Decode(save.Encode()), map, Level, Pack)
            .Snapshot.Restore(map, Level);
        game.AdvanceControls(10, 8);
        Assert.Equal(13, game.S.Item[53]);
        Assert.Equal(255, game.S.Ground[53]);
        Assert.Equal(1, Assert.Single(game.S.Hazards!, body => body.Kind == 13).Stage);
    }

    [Fact]
    public void StandaloneV5FileRestoresSavedPositionsAndInventory()
    {
        var dir = Directory.CreateTempSubdirectory("JuEngine-Native-");
        var file = Path.Combine(dir.FullName, "game04.sav");
        try
        {
            var bytes = Save().Encode();
            File.WriteAllBytes(file, bytes);
            var map = Room();
            var loaded = NativeSave.Import(NativeSave.Open(file), map, Level, Pack);
            var game = loaded.Snapshot.Restore(map, Level);
            Assert.Equal(4, loaded.Save.Slot);
            Assert.Equal(53, game.Player);
            Assert.Equal(10, game.S.Item[27]);
            Assert.Equal(-1, game.S.Item[28]);
            Assert.Equal(270000, game.Energy);
            Assert.Equal(12345, loaded.Snapshot.Previous + game.Score);
            Assert.Equal(new[] { 7, 3, 1 }, game.S.Ammo);
            Assert.Single(dir.GetFiles());
            Assert.Equal(bytes, File.ReadAllBytes(file));
        }
        finally
        {
            foreach (var entry in dir.GetFiles()) entry.Delete();
            dir.Delete();
        }
    }

    static Cavern Restore(SaveEnvelope save)
    {
        var map = Room();
        // Keep the enemy in a separate chamber during the entry animation.
        for (int x = 1; x < 9; x++) save.Grid[(4 * 10 + x) * 5 + 2] = 0;
        var decoded = SaveEnvelope.Decode(save.Encode());
        return NativeSave.Import(decoded, map, Level, Pack).Snapshot.Restore(map, Level);
    }

    [Theory]
    [InlineData(28, 1000)]
    [InlineData(29, 2000)]
    public void EntryResumesAtSavedStageAndIgnoresControlsUntilAnimationEnds(int stage, int wait)
    {
        var save = Save();
        save.Objects[15] = (byte)stage;
        var game = Restore(save);
        var motion = game.S.Motion!;
        Assert.Equal(stage, motion.Stage);
        Assert.Equal(wait, motion.EntryWait);
        int elapsed = 0;
        for (int current = stage; current <= 29; current++)
        {
            int delay = current == 28 ? 1000 : 2000;
            for (int left = delay; left > 0; left -= 10)
            {
                Assert.Equal(current, motion.Stage);
                Assert.Equal(left, motion.EntryWait);
                game.AdvanceControls(10, 4);
                elapsed += 10;
                Assert.Equal(save.Time + elapsed, motion.ActiveMs);
                Assert.Equal(save.Energy, game.Energy);
                Assert.Equal(53, game.Player);
            }
        }
        Assert.Equal(30, motion.Stage);
        Assert.Equal(0, motion.EntryWait);
        for (int i = 0; i < 100 && motion.Stage == 30; i++)
        {
            game.AdvanceControls(10, 4);
            Assert.Equal(53, game.Player);
            Assert.Equal(save.Energy, game.Energy);
        }
        Assert.InRange(motion.Stage, 64, 71);
        game.AdvanceControls(10, 4);
        Assert.Equal(save.Energy - 10, game.Energy);
        for (int i = 0; i < 14 && game.Player == 53; i++) game.AdvanceControls(10, 4);
        Assert.Equal(54, game.Player);
    }

    [Fact]
    public void ImportedGuardExpiresOnceWhileEntryIsStillWaiting()
    {
        var save = Save() with { Cola = 20 };
        save.Objects[15] = 29;
        var game = Restore(save);
        game.AdvanceControls(10, 0);
        Assert.Equal(10, game.S.Motion!.GuardMs);
        Assert.Equal(1, game.S.Shield);
        Assert.DoesNotContain(game.Events, e => e.Sound == "shieldOut");
        game.AdvanceControls(10, 0);
        Assert.Equal(0, game.S.Motion.GuardMs);
        Assert.Equal(0, game.S.Shield);
        Assert.Single(game.Events, e => e.Sound == "shieldOut");
        game.AdvanceControls(10, 0);
        Assert.DoesNotContain(game.Events, e => e.Sound == "shieldOut");
        Assert.Equal(1970, game.S.Motion.EntryWait);
        Assert.Equal(save.Energy, game.Energy);
    }

    [Theory]
    [InlineData(4, 0)]   // stationary actors
    [InlineData(0, -1)]  // original fixture reserves the cell to the left
    public void SavedEmitterOrderDrivesSparkSpeedsAndAdvancesEachBonusOnce(int flags, int shift)
    {
        byte[] a = [0,0, 3,0,0,0, 0,0,0,0, 12,5,5, 0,0,0,90,0,0,(byte)flags];
        byte[] b = [0,0, 4,0,0,0, 0,0,0,0, 14,6,5, 0,0,0,90,0,0,(byte)flags];
        byte[] pickup = [0,0, 5,0,0,0, 0,0,0,0, 1,7,5, 0,0,0,90,0,0,(byte)flags];
        static Cavern Start(byte[] records)
        {
            var game = Restore(Save() with { Count = 5, Objects = [..records, ..Player, ..Enemy] });
            game.AdvanceControls(10, 0);
            return game;
        }
        float Speed(Cavern game, int cell)
        {
            var fuse = Assert.Single(game.S.BonusFuses!, f => f.Cell == cell + shift);
            return Assert.Single(fuse.Sparks).Speed;
        }
        // Rotate the actors without changing their IDs or cells. The ordinary
        // pickup consumes one particle's draws even though it has no fuse.
        var first = Start([..a, ..b, ..pickup]);
        var second = Start([..b, ..pickup, ..a]);
        var third = Start([..pickup, ..a, ..b]);
        Assert.Equal(Speed(first, 55), Speed(second, 56));
        Assert.Equal(Speed(first, 56), Speed(third, 55));
        Assert.Equal(Speed(second, 55), Speed(third, 56));
        Assert.NotEqual(Speed(first, 55), Speed(first, 56));
        Assert.NotEqual(Speed(first, 56), Speed(second, 55));
        for (int tick = 2; tick <= 15; tick++)
        {
            first.AdvanceControls(10, 0);
            Assert.All(first.S.BonusFuses!, f => Assert.Equal(tick, f.Sparks.Count));
        }
        Assert.Null(first.S.LoadEffects);
        Assert.Equal(0, first.S.FillTicks);
        var spark = first.S.BonusFuses![0].Sparks[^1];
        Assert.Equal(0f, spark.Age);
        first.AdvanceControls(10, 0);
        Assert.InRange(spark.Age, spark.Speed * 9.99f, spark.Speed * 10.01f);
    }

    [Theory]
    [InlineData(11, 8, Pack)]
    [InlineData(10, 9, Pack)]
    [InlineData(10, 8, "Other pack")]
    public void RejectsMismatchedMap(int width, int height, string pack) =>
        Assert.Throws<InvalidDataException>(() => NativeSave.Import(Save(), Room(width, height), Level, pack));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    public void RejectsInvalidEnergy(int energy) =>
        Assert.Throws<InvalidDataException>(() => NativeSave.Import(Save() with { Energy = energy }, Room(), Level, Pack));

    [Theory]
    [InlineData("missing player")]
    [InlineData("missing enemy")]
    [InlineData("second player")]
    [InlineData("duplicate ID")]
    public void RejectsInvalidActorSet(string error)
    {
        var second = Player;
        second[2] = 3;
        second[11] = 4;
        var duplicate = Enemy;
        duplicate[2] = 1;
        var save = error switch
        {
            "missing player" => Save() with { Count = 1, Objects = Enemy },
            "missing enemy" => Save() with { Count = 1, Objects = Player },
            "second player" => Save() with { Count = 3, Objects = [..Player, ..Enemy, ..second] },
            "duplicate ID" => Save() with { Objects = [..Player, ..duplicate] },
            _ => throw new ArgumentException(nameof(error))
        };
        var decoded = SaveEnvelope.Decode(save.Encode());
        Assert.Throws<InvalidDataException>(() => NativeSave.Import(decoded, Room(), Level, Pack));
    }

    [Fact]
    public void ActorOrderDeterminesFirstPoseButSupportIsRechecked()
    {
        byte[] support = [0,0, 3,0,0,0, 0,0,0,0, 5,3,3, 0,0,0,80,0,0,68];
        var player = Player;
        player[12] = 2;
        player[16] = 60;
        var late = Restore(Save() with { Count = 3, Objects = [..player, ..support, ..Enemy] });
        var early = Restore(Save() with { Count = 3, Objects = [..support, ..player, ..Enemy] });
        Assert.True(late.S.Motion!.Air);
        Assert.False(early.S.Motion!.Air);
        late.AdvanceControls(10, 0);
        Assert.False(late.S.Motion.Air);
        Assert.Equal(0f, late.S.Motion.Phase);
    }

    [Fact]
    public void SporeDrawsOnlyAtTheClipBoundaryAndKeepsItsTimer()
    {
        byte[] spore = [0,0, 3,0,0,0, 0,0,0,0, 8,2,2, 30,252,1,110,0,0,68];
        var data = Save() with { Count = 3, Objects = [..spore, ..Player, ..Enemy] };
        var first = Restore(data);
        var second = Restore(data);
        var clock = Assert.Single(first.S.Spores!);
        first.AdvanceControls(10, 0);
        Assert.Equal(0, clock.Timer);
        Assert.True(clock.Phase < 6);
        first.AdvanceControls(10, 0);
        Assert.InRange(clock.Timer, 3000, 4999);
        Assert.InRange(clock.Direction, 0, 3);
        second.AdvanceControls(20, 0);
        Assert.Equal(first.S.Grenades!.RandomState, second.S.Grenades!.RandomState);
        Assert.Equal(clock.Timer, Assert.Single(second.S.Spores!).Timer);
        int timer = clock.Timer;
        first.AdvanceControls(10, 0);
        Assert.Equal(timer - 10, clock.Timer);
    }

    [Fact]
    public void LoadedBlastArmsBonusAndRetiresHitEnemyWithinSameStep()
    {
        byte[] bonus = [0,0, 3,0,0,0, 0,0,0,0, 25,4,2, 0,0,0,82,0,0,68];
        byte[] blast = [0,0, 4,0,0,0, 0,0,0,0, 7,5,2, 254,255,0,58,0,0,68];
        var victim = Enemy;
        victim[11] = 6;
        victim[15] = 4;
        victim[16] = 70;
        victim[19] = 68;
        var reserve = Enemy;
        reserve[2] = 5;
        reserve[11] = 8;
        reserve[19] = 68;
        var data = Save() with { Count = 5, Objects = [..Player, ..victim, ..reserve, ..bonus, ..blast] };
        var game = Restore(data);
        game.AdvanceControls(10, 0);
        Assert.True(Assert.Single(game.S.BonusFuses!).Lit);
        Assert.Equal(25, game.S.Item[24]);
        Assert.Equal(data.Score + 10, game.S.Score);
        Assert.True(Assert.Single(game.S.Shafts!).Cell >= 0);
        game.AdvanceControls(110, 0);
        Assert.NotEqual(25, game.S.Item[24]);
    }

    [Fact]
    public void GrowthFinishesIntoFreeNeighborAndTheNewActorMovesThatStep()
    {
        byte[] source = [0,0, 3,0,0,0, 0,0,0,0, 8,3,2, 255,255,2,110,1,1,4];
        var game = Restore(Save() with { Count = 3, Objects = [..source, ..Player, ..Enemy] });
        game.AdvanceControls(10, 0);
        var child = Assert.Single(game.S.Spores!, f => f.Cell == 22);
        Assert.Equal(8, game.S.Item[22]);
        Assert.Equal(304, child.OffsetX);
        Assert.Equal(0, child.OffsetY);
        Assert.Equal(0, child.Stage);
        Assert.True(child.Phase > 0);
        Assert.Equal(3, game.S.Spores![0].Stage);
        game.AdvanceControls(10, 0);
        Assert.Equal(288, child.OffsetX);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void RestoredPickupRenewsOnlyOneParticlePerStepInSavedOrder(int kind)
    {
        byte[] pickup = [0,0, 3,0,0,0, 0,0,0,0, (byte)kind,7,5, 0,0,0,90,0,0,0];
        var game = Restore(Save() with { Count = 3, Objects = [..Player, ..pickup, ..Enemy] });
        for (int step = 0; step < 15; step++) game.AdvanceControls(10, 0);
        var sparks = Assert.Single(game.S.ActiveEffects!).Sparks!;
        Assert.Equal(15, sparks.Count);
        var first = sparks[0];
        for (int step = 0; step < 64; step++) game.AdvanceControls(10, 0);
        Assert.Same(first, sparks[0]);
        Assert.InRange(first.Age, 6f, 16f);
        // x86: 0x0041FF80 — crossing the threshold retires every expired
        // particle, but one emitter can fill only one vacancy in each step.
        foreach (var spark in sparks) spark.Age = 15.99f;
        game.AdvanceControls(10, 0);
        Assert.Equal(0f, Assert.Single(sparks).Age);
        Assert.NotSame(first, sparks[0]);
        game.AdvanceControls(10, 0);
        Assert.Equal(2, sparks.Count);
        Assert.True(sparks[0].Age > 0);
        Assert.Equal(0f, sparks[1].Age);
        var second = sparks[0];
        for (int step = 0; step < 210; step++) game.AdvanceControls(10, 0);
        Assert.DoesNotContain(second, sparks);
        Assert.InRange(sparks.Count, 1, 15);
    }

    [Fact]
    public void ImportedEntryClosesAtTheSavedFractionAndRetiresAfterTheLastStrip()
    {
        // x86: 0x0040DB00 and 0x0040E1C0. The entry and the player share a cell.
        byte[] gate = [0,0, 3,0,0,0, 0,0,0,0, 18,3,5, 0xbc,0xd1,4,83,0,0,0x44];
        var game = Restore(Save() with { Count = 3, Objects = [..Player, ..Enemy, ..gate] });
        var entry = Assert.IsType<EntryGate>(game.S.Entrance);
        Assert.Equal(53, entry.Cell);
        Assert.Equal(2, entry.Sequence);
        Assert.Equal(1, entry.Image);
        for (int i = 0; i < 15; i++) game.AdvanceControls(10, 0);
        Assert.Equal(4, entry.Stage);
        game.AdvanceControls(10, 0);
        Assert.Equal(5, entry.Stage);
        Assert.Equal(6, entry.Image);
        Assert.InRange(entry.Period, 75, 99);
        for (int i = 0; i < 130; i++) game.AdvanceControls(10, 0);
        Assert.Null(game.S.Entrance);
    }

    [Fact]
    public void RestoredCountdownOpensItsOwnGateBeforeItsActorStep()
    {
        var player = Player;
        player[15] = 28;
        player[16] = 72;
        byte[] gate = [0,0, 3,0,0,0, 0,0,0,0, 18,3,5, 0x7a,0x1b,0,86,0,0,0x44];
        var game = Restore(Save() with { Count = 3, Objects = [..player, ..Enemy, ..gate] });
        var entry = Assert.IsType<EntryGate>(game.S.Entrance);
        for (int i = 0; i < 99; i++) game.AdvanceControls(10, 0);
        Assert.Equal(28, game.S.Motion!.Stage);
        Assert.Equal(0, entry.Stage);
        game.AdvanceControls(10, 0);
        Assert.Equal(29, game.S.Motion.Stage);
        Assert.Equal(2, entry.Stage);
        Assert.Equal(PlayerTrack.Progress(0, 10, entry.Period), entry.Phase);
        Assert.Equal(1600, game.S.Motion.ActiveMs);
    }

    [Theory]
    [InlineData(0, 54, 320, 300)]
    [InlineData(8, 54, 320, 310)]
    [InlineData(4, 55, 0, 0)]
    public void ImportedRockUsesSavedAxisAndSpeedWhenPoseIsIdle(int flags, int cell, int initial, int next)
    {
        byte[] rock = [0,0, 3,0,0,0, 0,0,0,0, 6,5,5, 0,0,0,80,0,0,(byte)flags];
        var game = Restore(Save() with { Count=3, Objects=[..Player,..Enemy,..rock] });
        var h = Assert.Single(game.S.Hazards!);
        Assert.Equal(55, h.Cell);
        game.AdvanceControls(10, 0);
        Assert.Equal(cell, h.Cell);
        Assert.Equal(initial, h.Remaining);
        game.AdvanceControls(10, 0);
        Assert.Equal(next, h.Remaining);
    }

    [Fact]
    public void ImportedGreenEnemyPreservesTinyRemainingMoveAtSignedLimit()
    {
        var enemy = Enemy;
        enemy[6] = 1;
        enemy[7] = 128; // -32767
        enemy[15] = 2;  // walks right after the saved move finishes
        enemy[16] = 54;
        enemy[19] = 8;  // pending motion to the left
        var game = Restore(Save() with { Objects=[..Player,..enemy] });
        var a = Assert.Single(game.S.Shafts!);
        game.AdvanceControls(10, 0);
        Assert.Equal(26, a.Cell);
        Assert.InRange(a.Travel!.X, 0.00001f, 0.0001f);
        game.AdvanceControls(10, 0);
        Assert.Equal(27, a.Cell);
    }

    [Theory]
    [InlineData(23, 10)]
    [InlineData(22, 15)]
    [InlineData(21, 10)]
    [InlineData(1, 5)]
    [InlineData(12, 0)]
    public void ImportedPickupUsesTheItemRewardAndDefersCola(int kind, int points)
    {
        var hero = Player;
        hero[15] = 2;
        hero[16] = 60;
        byte[] item = [0,0, 3,0,0,0, 0,0,0,0, (byte)kind,5,5, 0,0,0,75,0,0,0];
        var game = Restore(Save() with { Count=3, Objects=[..hero,..Enemy,..item] });
        int initialScore = game.Score;
        game.AdvanceControls(10, 0);
        game.AdvanceControls(10, 4);
        Assert.Equal(54, game.Player);
        Assert.Equal(initialScore + points, game.Score);
        Assert.Equal(0, game.S.Motion!.GuardMs);
        if (kind == 12) Assert.True(game.S.Motion.DrinkQueued);
    }


    [Theory]
    [InlineData(21)]
    [InlineData(22)]
    public void ImportedClockCountsFromTheFollowingStepAndStacks(int kind)
    {
        byte[] first = [0,0, 3,0,0,0, 0,0,0,0, (byte)kind,4,5, 0,0,0,90,0,0,4];
        byte[] second = [0,0, 4,0,0,0, 0,0,0,0, (byte)kind,5,5, 0,0,0,90,0,0,4];
        var game = Restore(Save() with { Count = 4, Objects = [..Player, ..first, ..second, ..Enemy] });
        var m = game.S.Motion!;
        int Clock() => kind == 21 ? m.AntiGravityMs : m.FreezeMs;
        for (int i = 0; i < 80 && Clock() == 0; i++) game.AdvanceControls(10, 4);
        Assert.Equal(30000, Clock());
        Assert.Equal(Save().Score + (kind == 21 ? 10 : 15), game.S.Score);
        if (kind == 21) Assert.InRange(m.AntiGravitySoundMs, 300, 399);
        else Assert.Equal(1000, m.FreezeSoundMs);
        game.AdvanceControls(10, 4);
        Assert.Equal(29990, Clock());
        int elapsed = 10;
        while (elapsed < 1000 && Clock() < 30000)
        {
            game.AdvanceControls(10, 4);
            elapsed += 10;
        }
        Assert.Equal(60000 - elapsed, Clock());
        if (kind == 22) Assert.Equal(1000 - elapsed, m.FreezeSoundMs);
        Assert.Equal(0, kind == 21 ? m.FreezeMs : m.AntiGravityMs);
    }

    [Fact]
    public void ImportedBonusExpiryAndTrailingIceUseTheEnemyDispatch()
    {
        var game = Restore(Save() with { Freeze = 70000, AntiG = 50 });
        var enemy = Assert.Single(game.S.Shafts!);
        for (int i = 1; i <= 32; i++)
        {
            game.AdvanceControls(10, 0);
            Assert.Equal(i, enemy.IceParticles);
            Assert.Equal(Math.Max(0, 50 - 10 * i), game.S.Motion!.AntiGravityMs);
        }
        game.S.Motion!.FreezeMs = 10;
        game.AdvanceControls(10, 0);
        Assert.Equal(0, game.S.Motion!.FreezeMs);
        Assert.Equal(31, enemy.IceParticles);
    }

    [Theory]
    [InlineData(27)]
    [InlineData(38)]
    public void ImportedPressureLeavesAnInertMarkerAndTheRandomStreamIntact(int kind)
    {
        static Cavern Expand(int item)
        {
            var game = Restore(Save());
            game.S.Item[56] = item;
            game.S.Grenades!.Effects.Add(new Blast { Cell = 57, Center = true, Period = 50, Phase = 3.9f });
            game.AdvanceControls(10, 0);
            Assert.Contains(game.S.Grenades.Effects, hit => hit.Cell == 56 && !hit.Center);
            return game;
        }
        var control = Expand(-1);
        var actual = Expand(kind);
        Assert.Equal(kind, actual.S.Item[56]);
        Assert.Equal(control.S.Grenades!.RandomState, actual.S.Grenades!.RandomState);
    }

    [Theory]
    [InlineData(31)]
    [InlineData(33)]
    [InlineData(37)]
    [InlineData(39)]
    public void ARunningLoopOverImportedTreasureKeepsItsGroundStrip(int item)
    {
        static HeroMotion Loop(int below)
        {
            var game = Restore(Save());
            game.S.Ground[63] = 255;
            game.S.Item[63] = below;
            game.S.Facing = 2;
            var m = game.S.Motion!;
            m.Stage = 6;
            m.Air = false;
            m.Remaining = 70;
            m.Axis = 2;
            m.Period = 58;
            m.Phase = 9.95f;
            game.AdvanceControls(10, 4);
            return m;
        }
        Assert.True(Loop(-1).Air);
        var actual = Loop(item);
        Assert.False(actual.Air);
        Assert.Equal(58, actual.Period);
        Assert.Equal(60, actual.Remaining);
    }

    [Theory]
    [InlineData(14)]
    [InlineData(23)]
    public void FallingStockExplodesOnLanding(int kind)
    {
        byte[] box = [0,0, 3,0,0,0, 0,0,0,0, (byte)kind,5,4, 0,0,0,80,0,0,4];
        var game = Restore(Save() with { Count=3, Objects=[..Player,..Enemy,..box] });
        game.AdvanceControls(10, 0);
        var h = Assert.Single(game.S.Hazards!);
        Assert.Equal(55, h.Cell);
        Assert.Equal(1, h.Stage);
        Assert.InRange(h.Period, 75, 99);
        Assert.False(Assert.Single(game.S.BonusFuses!).Lit);
        for(int i=0;i<33;i++)game.AdvanceControls(10, 0);
        Assert.Contains(game.S.Grenades!.Effects, x=>x.Cell==55&&x.Center);
        Assert.Equal(-1, game.S.Item[55]);
    }

    [Theory]
    [InlineData(32)]
    [InlineData(39)]
    public void ImportedBottleRollsOffAnIdleTreasure(int kind)
    {
        byte[] bottle = [0,0, 3,0,0,0, 0,0,0,0, 5,1,2, 0,0,0,80,0,0,4];
        byte[] gem = [0,0, 4,0,0,0, 0,0,0,0, (byte)kind,1,3, 0,0,0,90,0,0,4];
        var game = Restore(Save() with { Count=4, Objects=[..Player,..Enemy,..bottle,..gem] });
        game.AdvanceControls(10, 0);
        Assert.Equal(kind, game.S.Item[31]);
        Assert.Equal(5, game.S.Item[22]);
    }

    [Fact]
    public void ImportedMineCutsThroughDirtOnceArmed()
    {
        byte[] mine = [0,0, 3,0,0,0, 0,0,0,0, 13,4,5, 0,0,0,80,0,0,4];
        var save = Save() with { Count=3, Objects=[..Player,..Enemy,..mine] };
        save.Objects[15]=2; // Start facing the mine.
        save.Grid[55*5+2]=2;
        var game=Restore(save);
        game.AdvanceControls(10, 4);
        Assert.Equal(1, Assert.Single(game.S.Hazards!).Stage);
        Assert.Equal(13, game.S.Item[55]);
        Assert.Equal(255, game.S.Ground[55]);
        Assert.Equal(255, game.S.ImportedLayers![55*5+2]);
    }

    [Fact]
    public void GrowthIntoBottleLeavesAnExplosionInsteadOfAChild()
    {
        byte[] source = [0,0, 3,0,0,0, 0,0,0,0, 8,3,2, 255,255,2,110,1,1,4];
        byte[] flask = [0,0, 4,0,0,0, 0,0,0,0, 5,2,2, 0,0,0,80,0,0,4];
        var game = Restore(Save() with { Count=4, Objects=[..source,..flask,..Player,..Enemy] });
        game.AdvanceControls(10, 0);
        Assert.DoesNotContain(game.S.Spores!, x=>x.Cell==22);
        Assert.Contains(game.S.Grenades!.Effects, x=>x.Cell==22&&x.Center);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(11)]
    public void ImportedEnemyKeepsFractionUntilTheCellBoundary(int species)
    {
        byte[] enemy = [0,0, 2,0,0,0, 0,0,255,63, (byte)species,7,2, 0,0,0,80,0,0,4];
        if (species==11) { enemy=enemy[..17]; enemy[15]=80; enemy[16]=0; }
        var game=Restore(Save() with { Objects=[..Player,..enemy] });
        var actor=Assert.Single(game.S.Shafts!);
        float start=actor.ExactY(10);
        Assert.InRange(start, 159.99f, 159.9999f);
        Assert.Equal(160,actor.OffsetY(10));
        game.AdvanceControls(10, 0);
        Assert.Equal(start-10f,actor.ExactY(10));
        for (int step=1;step<16;step++)game.AdvanceControls(10,0);
        Assert.Equal(0f,actor.ExactY(10));
        Assert.Equal(0f,actor.LoadedDistance);
    }
}
