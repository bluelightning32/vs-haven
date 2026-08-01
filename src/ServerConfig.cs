using Newtonsoft.Json;

using ProtoBuf;

using Vintagestory.API.Common;

namespace Haven;

[ProtoContract]
public class ServerConfig {
  [ProtoMember(1)]
  [JsonProperty]
  public double HavenChancePerRegion = 0.05;

  [ProtoMember(2)]
  [JsonProperty]
  public int HavenAboveHeight = 50;
  [ProtoMember(3)]
  [JsonProperty]
  public int HavenBelowHeight = 50;

  [ProtoMember(4)]
  [JsonProperty]
  public int HavenRadius = 30;

  [ProtoMember(5)]
  [JsonProperty]
  public int BlocksPerPlot = 10;
  /// <summary>
  /// The number of blocks between plots. This setting exists to ensure there is
  /// enough space to walk to and from the haven even if players put fences in
  /// their plots.
  /// </summary>
  [ProtoMember(6)]
  [JsonProperty]
  public int PlotBorderWidth = 2;

  [ProtoMember(7)]
  [JsonProperty]
  public ResourceZoneConfig ResourceZone = new();

  /// <summary>
  /// The number of plots each player can claim in each haven
  /// </summary>
  [ProtoMember(8)]
  [JsonProperty]
  public int PlotsPerPlayer = 1;

  public void Resolve(ILogger logger, IWorldAccessor worldForResolve,
                      MatchResolver resolver, BlockConfig config) {
    ResourceZone.Resolve(logger, worldForResolve, resolver, config);
  }
}
