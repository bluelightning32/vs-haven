using PrefixClassName.MsTest;

using Vintagestory.API.Datastructures;
using Vintagestory.API.Util;

using Real = Haven;

namespace Haven.Test;

[PrefixTestClass]
public class ServerConfig {
  [TestMethod]
  public void Serialize() {
    Real.ServerConfig config = new() { BlocksPerPlot = 101 };
    Real.MatchResolver resolver =
        new(Framework.Api.World, Framework.Api.Logger);
    BlockConfig blockConfig = new();
    config.Resolve(Framework.Api.Logger, Framework.Api.World, resolver,
                   blockConfig);

    config.ResourceZone.TerrainCategories[5] = TerrainCategory.SolidHold;
    Real.ServerConfig deserialized =
        SerializerUtil.Deserialize<Real.ServerConfig>(
            SerializerUtil.Serialize(config));
    Assert.AreEqual(config.BlocksPerPlot, deserialized.BlocksPerPlot);
    Assert.AreEqual(config.ResourceZone.TerrainCategories[5],
                    deserialized.ResourceZone.TerrainCategories[5]);
  }
}
