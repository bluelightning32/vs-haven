using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;

namespace Haven.EntityBehaviors;

/// <summary>
/// Sets the animalSeekingRange stat to a negative value while the entity is in
/// a haven safe zone.
/// </summary>
public class SafeZone(Entity entity) : EntityBehavior
(entity) {
  private readonly BlockPos _lastUpdate = new(0, 0, 0, Dimensions.NormalWorld);
  private readonly HavenSystem _system =
      HavenSystem.GetSystem(entity.Api.ModLoader);
  private bool _wasInSafeZone = false;

  public override string PropertyName() { return "safeZone"; }

  public override void OnGameTick(float deltaTime) {
    base.OnGameTick(deltaTime);
    int curX = (int)entity.Pos.X;
    int curY = (int)entity.Pos.Y;
    int curZ = (int)entity.Pos.Z;
    int curDim = entity.Pos.Dimension;
    if (_lastUpdate.X == curX && _lastUpdate.Y == curY &&
        _lastUpdate.Z == curZ && _lastUpdate.dimension == curDim) {
      // The entity is still at the same position. Do not update the stats.
      return;
    }
    _lastUpdate.Set(curX, curY, curZ);
    _lastUpdate.SetDimension(curDim);

    UpdateStats(_lastUpdate);
  }

  private void UpdateStats(BlockPos pos) {
    HavenRegionIntersection intersection = _system.GetHavenIntersection(pos);
    bool inSafeZone =
        intersection?.InSafeZone(pos, _system.ServerConfig.HavenBelowHeight,
                                 _system.ServerConfig.HavenAboveHeight) ??
        false;
    if (_wasInSafeZone == inSafeZone) {
      return;
    }
    _wasInSafeZone = inSafeZone;
    if (inSafeZone) {
      entity.Stats.Set("animalSeekingRange", "haven:safezone", -100);
      HavenSystem.Logger.Audit(
          "Setting animalSeekingRange to -100 for {0} at {1}", entity.GetName(),
          _lastUpdate);
    } else {
      entity.Stats.Remove("animalSeekingRange", "haven:safezone");
      HavenSystem.Logger.Audit("Restoring animalSeekingRange for {0} at {1}",
                               entity.GetName(), _lastUpdate);
    }
  }
}
