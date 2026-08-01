using System.Collections.Generic;

using Newtonsoft.Json;

using ProtoBuf;

using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace Haven;

[ProtoContract]
public class ResourceZoneConfig {
  [ProtoMember(1)]
  [JsonProperty]
  public double MinRadius = 10.0;
  [ProtoMember(2)]
  [JsonProperty]
  public double MaxRoughnessPerimeter = 2;
  [ProtoMember(3)]
  [JsonProperty]
  public double MaxRoughnessArea = 0.5;
  [ProtoMember(4)]
  [JsonProperty]
  public double MinLandRatio = 0.9;
  [ProtoMember(5)]
  [JsonProperty]
  public ushort TerrainRaise = 1;

  private IWorldAccessor _worldForResolve = null;
  private ICollection<Structure> _structures = null;
  [ProtoMember(6)]
  public Dictionary<int, TerrainCategory> TerrainCategories { get;
                                                              private set; }
  [ProtoMember(7)]
  public Dictionary<int, TerrainCategory> PlotTerrainCategories { get;
                                                                  private set; }

  public ResourceZoneConfig() {}

  public void Resolve(ILogger logger, IWorldAccessor worldForResolve,
                      MatchResolver resolver, BlockConfig config) {
    _worldForResolve = worldForResolve;
    List<IAsset> structureAssets =
        _worldForResolve.AssetManager.GetManyInCategory("worldgen",
                                                        "haven/structures/");
    _structures = [];
    foreach (IAsset asset in structureAssets) {
      try {
        _structures.Add(asset.ToObject<Structure>());
      } catch (JsonReaderException val) {
        JsonReaderException e = val;
        logger.Error("Syntax error in json file '{0}': {1}", asset, e.Message);
      }
    }
    logger.Event($"Loaded {_structures.Count} haven structures.");
    TerrainCategories = config.ResolveResourceZoneCategories(resolver);
    PlotTerrainCategories = config.ResolvePlotZoneCategories(resolver);
  }

  public IEnumerable<OffsetBlockSchematic> SelectStructures(IRandom rand) {
    List<OffsetBlockSchematic> schematics = [];
    foreach (Structure structure in _structures) {
      schematics.AddRange(structure.Select(_worldForResolve, rand));
    }
    return schematics;
  }
}
