using System;
using System.Collections.Generic;

using Haven.BlockEntityBehaviors;

using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;
using Vintagestory.GameContent;

namespace Haven.BlockBehaviors;

/// <summary>
/// Dispenses out resources to each player that harvests the block, by right
/// clicking or breaking the block. The block type should use Delegate class in
/// order for the right click and block breaking times to match. However, the
/// break to harvest functionality will still work (with a duration depending on
/// the block resistance) without the Delegate block class.
/// </summary>
public class Dispenser : BlockBehaviorHarvestable,
                         IBlockBreaking,
                         IHavenAccess {
  // Dispenser's own copy of harvestTime, because
  // BlockBehaviorHarvestable.harvestTime is private.
  private float _harvestTime;
  private NatFloat _renewalHours;
  private HarvestStateShape[] _harvestStateShapes = null;

  public Dispenser(Block block) : base(block) {}

  public override void Initialize(JsonObject properties) {
    if (properties["harvestedBlockCode"].AsString() != null) {
      throw new ArgumentException("The Dispenser behavior should not have " +
                                  "harvestedBlockCode set. Found set on " +
                                  block.Code + ".");
    }
    base.Initialize(properties);
    _harvestTime = properties["harvestTime"].AsFloat(0);
    if (harvestedStacks == null) {
      throw new ArgumentNullException(
          $"harvestedStacks is null for block {block.Code}");
    }
    _renewalHours =
        properties["renewalHours"].AsObject(NatFloat.createGauss(12, 1));
    _harvestStateShapes =
        properties["harvestStateShapes"].AsArray<HarvestStateShape>(
            Array.Empty<HarvestStateShape>(), block.Code.Domain);
  }

  public override void OnLoaded(ICoreAPI api) {
    // BlockBehaviorHarvestable.OnLoaded would log a warning that
    // harvestedBlockCode could not be resolved (because it is null). So skip
    // calling it.
    //
    // BlockBehaviorHarvestable.OnLoaded would also call its base's
    // implementation of OnLoaded, which is CollectibleBehavior.OnLoaded. C#
    // doesn't have any clean way of skipping the parent's implementation and
    // calling the grandparent's method. Fortunately,
    // CollectibleBehavior.OnLoaded doesn't do anything. So it is safe to skip
    // calling it.
    //
    // Finally, BlockBehaviorHarvestable.OnLoaded resolves harvestedStacks,
    // which still needs to be done.
    harvestedStacks.Foreach(
        harvestedStack => harvestedStack?.Resolve(
            api.World, "harvestedStack of block ", block.Code));
    if (api is ICoreClientAPI capi) {
      foreach (HarvestStateShape shape in _harvestStateShapes) {
        shape.Resolve(capi, block);
      }
    }
  }

  private bool HasRequiredTool(IPlayer byPlayer) {
    if (harvestedStacks == null || harvestedStacks.Length == 0) {
      return true;
    }
    bool hasMatchingTool = false;
    harvestedStacks.Foreach(drop => {
      if (drop.Tool == null) {
        hasMatchingTool = true;
      } else if (byPlayer != null &&
                 drop.Tool == byPlayer.InventoryManager.ActiveTool) {
        hasMatchingTool = true;
      }
    });
    return hasMatchingTool;
  }

  public override bool OnBlockInteractStart(IWorldAccessor world,
                                            IPlayer byPlayer,
                                            BlockSelection blockSel,
                                            ref EnumHandling handling) {
    if (!HasRequiredTool(byPlayer)) {
      handling = EnumHandling.PreventSubsequent;
      return false;
    }
    if (IsUnripe(world, byPlayer, blockSel.Position)) {
      handling = EnumHandling.PreventSubsequent;
      return false;
    }
    return base.OnBlockInteractStart(world, byPlayer, blockSel, ref handling);
  }

  public bool IsUnripe(IWorldAccessor world, IPlayer byPlayer, BlockPos pos) {
    double now = world.Calendar.TotalHours;
    BlockEntityBehaviors.Dispenser be =
        block.GetBEBehavior<BlockEntityBehaviors.Dispenser>(pos);
    if (be == null) {
      world.Logger.Error(
          "Cannot find Dispenser block entity behavior on {0} at {1}",
          block.Code, pos);
    } else if (be.GetRenewalTime(byPlayer.PlayerUID).Ready > now) {
      return true;
    }
    return false;
  }

  public override bool
  OnBlockInteractStep(float secondsUsed, IWorldAccessor world, IPlayer byPlayer,
                      BlockSelection blockSel, ref EnumHandling handled) {
    // The base method plays a sound and spawns particles.
    base.OnBlockInteractStep(secondsUsed, world, byPlayer, blockSel,
                             ref handled);
    // However, the base method won't return false on the client. Returning stop
    // after the harvest time is necessary to end the block use animation.
    // Otherwise, it keeps running until the player releases the mouse button.
    return secondsUsed < _harvestTime;
  }

  public override void
  OnBlockInteractStop(float secondsUsed, IWorldAccessor world, IPlayer byPlayer,
                      BlockSelection blockSel, ref EnumHandling handled) {
    if (secondsUsed > _harvestTime - 0.05f &&
        world.Side == EnumAppSide.Server) {
      Dispense(world, byPlayer, blockSel.Position);
    }
    handled = EnumHandling.PreventDefault;
  }

  private void Dispense(IWorldAccessor world, IPlayer byPlayer, BlockPos pos) {
    double now = world.Calendar.TotalHours;
    BlockEntityBehaviors.Dispenser be =
        block.GetBEBehavior<BlockEntityBehaviors.Dispenser>(pos);
    if (be == null) {
      world.Logger.Error(
          "Cannot find Dispenser block entity behavior on {0} at {1}",
          block.Code, pos);
    } else if (be.GetRenewalTime(byPlayer.PlayerUID).Ready > now) {
      return;
    }

    harvestedStacks.Foreach(drop => {
      // This method handles randomizing the stack size and validating that the
      // player is holding the correct tool.
      ItemStack stack = drop.ToRandomItemstackForPlayer(byPlayer, world, 1.0f);
      if (stack == null)
        return;
      if (!byPlayer.InventoryManager.TryGiveItemstack(stack)) {
        world.SpawnItemEntity(stack, byPlayer.Entity.Pos.AsBlockPos);
      }
      world.Logger.Audit("{0} Took {1}x{2} from {3} at {4}.",
                         byPlayer.PlayerName, stack.StackSize,
                         stack.Collectible.Code, block.Code, pos);
    });

    world.PlaySoundAt(harvestingSound, pos, 0, byPlayer);
    double nextRenewal = _renewalHours.nextFloat();
    world.Logger.Audit("Next renewal of {0} at {1} in {2} game hours",
                       block.Code, pos, nextRenewal);
    be?.SetRenewalTime(
        byPlayer.PlayerUID,
        new RenewalTime() { Start = now, Ready = now + nextRenewal });
  }

  public void GetResistance(IBlockAccessor blockAccessor, BlockPos pos,
                            ref float resistance, ref EnumHandling handled) {
    resistance = _harvestTime;
    handled = EnumHandling.PreventSubsequent;
  }

  public void OnGettingBroken(IPlayer player, BlockSelection blockSel,
                              ItemSlot itemslot, ref float remainingResistance,
                              float dt, int counter, ref EnumHandling handled) {
    if (player.WorldData.CurrentGameMode == EnumGameMode.Creative) {
      // Fall though to the default block behavior to let the player actually
      // break the block instead of harvesting it.
      handled = EnumHandling.PassThrough;
      return;
    }
    if (HasRequiredTool(player) &&
        !IsUnripe(player.Entity.World, player, blockSel.Position)) {
      remainingResistance -= dt;
    }
    handled = EnumHandling.PreventSubsequent;
  }

  public override void OnBlockBroken(IWorldAccessor world, BlockPos pos,
                                     IPlayer player,
                                     float dropQuantityMultiplier,
                                     ref EnumHandling handled) {
    if (player.WorldData.CurrentGameMode == EnumGameMode.Creative) {
      // Fall though to the default block behavior to let the player actually
      // break the block instead of harvesting it.
      handled = EnumHandling.PassThrough;
      return;
    }
    handled = EnumHandling.PreventDefault;
    if (world.Side == EnumAppSide.Server) {
      Dispense(world, player, pos);
    }
  }

  /// <summary>
  /// This is called by the Dispenser block entity behavior to indicate that
  /// this block should render the havested shape for the block. Even though
  /// rendering is typically handled by block entity behaviors, the rendering is
  /// forwarded to the block behavior in this case, because it is more efficient
  /// to cache the shape in the block behavior than the block entity behavior.
  /// </summary>
  /// <param name="mesher"></param>
  /// <param name="tessThreadTesselator"></param>
  /// <param name="pos"></param>
  /// <exception cref="NotImplementedException"></exception>
  public bool RenderHarvestedBlock(ITerrainMeshPool mesher,
                                   ITesselatorAPI tessThreadTesselator,
                                   BlockPos pos, float ripeness) {
    foreach (var shape in _harvestStateShapes) {
      if (!shape.Matches(ripeness)) {
        continue;
      }
      return shape.Render(mesher, tessThreadTesselator, block, pos);
    }
    return false;
  }

  /// <summary>
  /// Given a block ripeness, get the ripeness of the next state.
  /// </summary>
  /// <param name="ripeness">ripeness in the range of 0.0 to 1.0.</param>
  /// <returns>ripeness of the next state, or float.PositiveInfinity of there
  /// are no more ripeness states</returns>
  public float GetNextRipeness(float ripeness) {
    float next = float.PositiveInfinity;
    foreach (HarvestStateShape shape in _harvestStateShapes) {
      if (shape.MinRipe > ripeness) {
        next = Math.Min(next, shape.MinRipe);
      }
      if (shape.Matches(ripeness)) {
        next = Math.Min(next, shape.EndRipe);
        return next;
      }
    }
    return next;
  }

  public string TestCommonAreaBlockBreak(Haven haven, IPlayer player,
                                         BlockSelection blockSel,
                                         ref EnumHandling handled) {
    if (player.WorldData.CurrentGameMode == EnumGameMode.Survival) {
      handled = EnumHandling.PassThrough;
      return null;
    }
    // Let the block break event continue, because this dispenser will treat it
    // as a dispense event instead of breaking the block.
    handled = EnumHandling.PreventSubsequent;
    return null;
  }
}
