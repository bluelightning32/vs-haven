using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;

using static Haven.ISchematicPlacerSupervisor;

using Real = Haven;

namespace Haven.Test;

[TestClass]
public class SchematicPlacer {
  public static Real.SchematicPlacer
  CreateGraniteBox(int sx, int sy, int sz, int offsetY, BlockPos offset,
                   ISchematicPlacerSupervisor supervisor) {
    Real.OffsetBlockSchematic schematic =
        OffsetBlockSchematic.CreateGraniteBox(sx, sy, sz, offsetY);
    schematic.AutoConfigureProbes(Framework.Api.World);
    return new Real.SchematicPlacer(schematic, offset, supervisor);
  }

  [TestMethod]
  public void PlacesOnLoadedChunks() {
    MockSchematicPlacerSupervisor supervisor = new();
    Real.SchematicPlacer placer =
        CreateGraniteBox(1, 1, 1, 0, new BlockPos(0, 1, 0), supervisor);
    IBulkBlockAccessor accessor =
        Framework.Server.Server.GetBlockAccessorBulkUpdate(false, false);

    // Mark the chunk as loaded.
    Framework.Api.WorldManager.LoadChunkColumnPriority(0, 0);
    Framework.Server.LoadChunksInline();
    supervisor.FakeTerrain.FillChunk(0, 0, 0, 0, 0);

    Assert.IsTrue(placer.Generate(accessor));
    Assert.AreSequenceEqual(
        [new(0, 1, 0)], accessor.StagedBlocks.Keys,
        Microsoft.VisualStudio.TestTools.UnitTesting.SequenceOrder.InAnyOrder);
  }

  [TestMethod]
  public void OffsetYNeg2() {
    MockSchematicPlacerSupervisor supervisor = new();
    Real.SchematicPlacer placer =
        CreateGraniteBox(1, 3, 1, -2, new BlockPos(0, 4, 0), supervisor);
    IBulkBlockAccessor accessor =
        Framework.Server.Server.GetBlockAccessorBulkUpdate(false, false);

    // Mark the chunk as loaded.
    Framework.Api.WorldManager.LoadChunkColumnPriority(0, 0);
    Framework.Server.LoadChunksInline();
    supervisor.FakeTerrain.FillChunk(0, 0, 3, 0, 0);

    Assert.IsTrue(placer.Generate(accessor));
    int lowestModified = 100;
    int highestModified = -100;
    foreach (BlockPos pos in accessor.StagedBlocks.Keys) {
      lowestModified = int.Min(lowestModified, pos.Y);
      highestModified = int.Max(highestModified, pos.Y);
    }
    Assert.AreEqual(2, lowestModified);
    Assert.AreEqual(4, highestModified);
  }

  [TestMethod]
  public void OnlyPlacesBlocksOnce() {
    MockSchematicPlacerSupervisor supervisor = new();
    Real.SchematicPlacer placer =
        CreateGraniteBox(1, 1, 1, 0, new BlockPos(0, 1, 0), supervisor);
    IBulkBlockAccessor accessor =
        Framework.Server.Server.GetBlockAccessorBulkUpdate(false, false);

    // Mark the chunk as loaded.
    Framework.Api.WorldManager.LoadChunkColumnPriority(0, 0);
    Framework.Server.LoadChunksInline();
    supervisor.FakeTerrain.FillChunk(0, 0, 0, 0, 0);

    Assert.IsTrue(placer.Generate(accessor));
    Assert.AreSequenceEqual(
        [new(0, 1, 0)], accessor.StagedBlocks.Keys,
        Microsoft.VisualStudio.TestTools.UnitTesting.SequenceOrder.InAnyOrder);

    // Call Generate again and verify it does not modify any more blocks,
    // because Generated already completed.
    accessor.StagedBlocks.Clear();
    Assert.IsTrue(placer.Generate(accessor));
    Assert.AreSequenceEqual(
        [], accessor.StagedBlocks.Keys,
        Microsoft.VisualStudio.TestTools.UnitTesting.SequenceOrder.InAnyOrder);

    // Verify that Commit does not modify any blocks either.
    Assert.IsTrue(placer.Commit(accessor));
    Assert.AreSequenceEqual(
        [], accessor.StagedBlocks.Keys,
        Microsoft.VisualStudio.TestTools.UnitTesting.SequenceOrder.InAnyOrder);
  }

  [TestMethod]
  public void KeepsGoodStructurePosition() {
    MockSchematicPlacerSupervisor supervisor = new();
    bool locationSelected = false;
    Real.SchematicPlacer placer = null;
    BlockPos pos =
        new(3 * GlobalConstants.ChunkSize, 101, 3 * GlobalConstants.ChunkSize);
    LocationResult FinalizeLocation(
        IBlockAccessor _, Real.SchematicPlacer placer2, BlockPos pos2) {
      Assert.IsFalse(locationSelected);
      locationSelected = true;
      Assert.AreEqual(pos, pos2);
      Assert.AreEqual(placer, placer2);
      return LocationResult.Accepted;
    }
    supervisor.TryFinalizeLocationMock = FinalizeLocation;
    placer = CreateGraniteBox(1, 1, 1, 0, pos, supervisor);

    // Mark the chunk as loaded.
    Framework.Api.WorldManager.LoadChunkColumnPriority(3, 3);
    Framework.Server.LoadChunksInline();
    supervisor.FakeTerrain.FillChunk(3, 3, 100, 0, 0);
    IBulkBlockAccessor accessor =
        Framework.Server.Server.GetBlockAccessorBulkUpdate(false, false);

    Assert.IsTrue(placer.Generate(accessor));
    Assert.IsTrue(locationSelected);
  }

  [TestMethod]
  public void RetriesGoodStructurePosition() {
    MockSchematicPlacerSupervisor supervisor = new();
    int finalizeLocationCalls = 0;
    Real.SchematicPlacer placer = null;
    BlockPos pos =
        new(3 * GlobalConstants.ChunkSize, 101, 3 * GlobalConstants.ChunkSize);
    LocationResult FinalizeLocation(
        IBlockAccessor _, Real.SchematicPlacer placer2, BlockPos pos2) {
      Assert.IsLessThan(2, finalizeLocationCalls);
      ++finalizeLocationCalls;
      Assert.AreEqual(placer, placer2);
      Assert.AreEqual(pos, pos2);
      if (finalizeLocationCalls == 2) {
        return LocationResult.Accepted;
      }
      return LocationResult.TryAgain;
    }
    supervisor.TryFinalizeLocationMock = FinalizeLocation;
    placer = CreateGraniteBox(1, 1, 1, 0, pos, supervisor);

    // Mark the chunk as loaded.
    Framework.Api.WorldManager.LoadChunkColumnPriority(3, 3);
    Framework.Server.LoadChunksInline();
    supervisor.FakeTerrain.FillChunk(3, 3, 100, 0, 0);
    IBulkBlockAccessor accessor =
        Framework.Server.Server.GetBlockAccessorBulkUpdate(false, false);

    while (!placer.Generate(accessor)) {
    }
    // Call it one more time to verify that it reuses the last result.
    Assert.IsTrue(placer.Generate(accessor));
    Assert.AreEqual(2, finalizeLocationCalls);
  }

  [TestMethod]
  public void FindsGoodStructurePosition() {
    MockSchematicPlacerSupervisor supervisor = new();
    bool locationSelected = false;
    Real.SchematicPlacer placer = null;
    BlockPos pos =
        new(3 * GlobalConstants.ChunkSize, 100, 3 * GlobalConstants.ChunkSize);
    LocationResult FinalizeLocation(
        IBlockAccessor _, Real.SchematicPlacer placer2, BlockPos pos2) {
      Assert.IsFalse(locationSelected);
      locationSelected = true;
      Assert.AreNotEqual(pos, pos2);
      Assert.IsTrue(pos.X != pos2.X || pos.Z != pos2.Z);
      Assert.IsLessThan(GlobalConstants.ChunkSize * 2,
                        pos2.ManhattanDistance(pos));
      Assert.AreEqual(placer, placer2);
      return LocationResult.Accepted;
    }
    supervisor.TryFinalizeLocationMock = FinalizeLocation;
    placer = CreateGraniteBox(2, 1, 2, 0, pos, supervisor);

    // Mark the chunk as loaded.
    Framework.Api.WorldManager.LoadChunkColumnPriority(3, 3);
    Framework.Server.LoadChunksInline();
    for (int z = 1; z < 4; ++z) {
      for (int x = 1; x < 4; ++x) {
        supervisor.FakeTerrain.FillChunk(x, z, 100, 0, 0);
      }
    }
    // Make the initial location rough so that the placer has to find a new
    // location.
    supervisor.FakeTerrain.FillChunk(3, 3, 100, 4, 0);
    IBulkBlockAccessor accessor =
        Framework.Server.Server.GetBlockAccessorBulkUpdate(false, false);
    Assert.IsTrue(placer.Generate(accessor));
    Assert.IsTrue(locationSelected);
  }

  [TestMethod]
  public void TryFinalizeLocationFailure() {
    MockSchematicPlacerSupervisor supervisor = new();
    int finalizeLocationCalls = 0;
    Real.SchematicPlacer placer = null;
    BlockPos pos =
        new(3 * GlobalConstants.ChunkSize, 101, 3 * GlobalConstants.ChunkSize);
    LocationResult FinalizeLocation(
        IBlockAccessor _, Real.SchematicPlacer placer2, BlockPos pos2) {
      Assert.IsLessThan(2, finalizeLocationCalls);
      ++finalizeLocationCalls;
      Assert.AreEqual(placer, placer2);
      if (finalizeLocationCalls == 2) {
        Assert.AreNotEqual(pos, pos2);
        Assert.IsLessThan(GlobalConstants.ChunkSize * 2,
                          pos2.ManhattanDistance(pos));
        return LocationResult.Accepted;
      }
      return LocationResult.Rejected;
    }
    supervisor.TryFinalizeLocationMock = FinalizeLocation;
    placer = CreateGraniteBox(1, 1, 1, 0, pos, supervisor);

    // Mark the chunk as loaded.
    Framework.Api.WorldManager.LoadChunkColumnPriority(3, 3);
    Framework.Server.LoadChunksInline();
    supervisor.FakeTerrain.FillChunk(3, 3, 100, 0, 0);
    IBulkBlockAccessor accessor =
        Framework.Server.Server.GetBlockAccessorBulkUpdate(false, false);

    Assert.IsTrue(placer.Generate(accessor));
    Assert.AreEqual(2, finalizeLocationCalls);
  }

  [TestMethod]
  public void SerializationRemembersPlacedBlocks() {
    MockSchematicPlacerSupervisor supervisor = new();
    Real.SchematicPlacer placer =
        CreateGraniteBox(1, 1, 1, 0, new BlockPos(0, 1, 0), supervisor);
    IBulkBlockAccessor accessor =
        Framework.Server.Server.GetBlockAccessorBulkUpdate(false, false);

    // Mark the chunk as loaded.
    Framework.Api.WorldManager.LoadChunkColumnPriority(0, 0);
    Framework.Server.LoadChunksInline();
    supervisor.FakeTerrain.FillChunk(0, 0, 0, 0, 0);

    Assert.IsTrue(placer.Generate(accessor));
    Assert.AreSequenceEqual(
        [new(0, 1, 0)], accessor.StagedBlocks.Keys,
        Microsoft.VisualStudio.TestTools.UnitTesting.SequenceOrder.InAnyOrder);

    byte[] data = SerializerUtil.Serialize(placer);
    Real.SchematicPlacer copy =
        SerializerUtil.Deserialize<Real.SchematicPlacer>(data);
    copy.Restore(supervisor);

    // Call Generate on the copy and verify it does not modify any more blocks,
    // because Generated already completed on the original placer.
    accessor.StagedBlocks.Clear();
    Assert.IsTrue(copy.Generate(accessor));
    Assert.AreSequenceEqual(
        [], accessor.StagedBlocks.Keys,
        Microsoft.VisualStudio.TestTools.UnitTesting.SequenceOrder.InAnyOrder);
  }
}
