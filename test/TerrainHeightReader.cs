using Haven.Test.Util;

using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.Server;

using Real = Haven;

namespace Haven.Test;

[TestClass]
public class TerrainHeightReader {
  private readonly ServerMain _server;
  public TerrainHeightReader() { _server = Framework.Server; }

  [TestMethod]
  public void RequestUnloadedChunk() {
    ICoreServerAPI sapi = (ICoreServerAPI)_server.Api;
    IServerMapChunk chunk = sapi.WorldManager.GetMapChunk(
        Framework.UnloadedMapChunkX, Framework.UnloadedMapChunkZ);
    Assert.IsNull(chunk);

    FakeChunkLoader loader = new();
    Real.TerrainHeightReader reader = new(loader, true);
    Assert.IsNull(((ITerrainHeightReader)reader)
                      .GetHeights(_server.World.BlockAccessor,
                                  Framework.UnloadedMapChunkX,
                                  Framework.UnloadedMapChunkZ));
    Assert.AreSequenceEqual(
        [new(Framework.UnloadedMapChunkX, 0, Framework.UnloadedMapChunkZ)],
        loader.Requested.ToList(),
        Microsoft.VisualStudio.TestTools.UnitTesting.SequenceOrder.InAnyOrder);
  }

  [TestMethod]
  public void RequestLoadedChunk() {
    ICoreServerAPI sapi = (ICoreServerAPI)_server.Api;

    // Ensure the chunk is loaded.
    sapi.WorldManager.LoadChunkColumnPriority(0, 0);
    _server.LoadChunksInline();
    IServerMapChunk chunk = sapi.WorldManager.GetMapChunk(0, 0);
    Assert.IsNotNull(chunk);

    FakeChunkLoader loader = new();
    Real.TerrainHeightReader reader = new(loader, true);
    Assert.IsNotNull(((ITerrainHeightReader)reader)
                         .GetHeights(_server.World.BlockAccessor, 0, 0));
    Assert.AreSequenceEqual(
        Array.Empty<Vec2i>(), loader.Requested.ToList(),
        Microsoft.VisualStudio.TestTools.UnitTesting.SequenceOrder.InAnyOrder);
  }
}
