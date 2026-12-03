using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text;

using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace Haven.BlockEntityBehaviors;

public struct RenewalTime : IEquatable<RenewalTime> {
  /// <summary>
  /// Game hour at which the dispenser is renewed.
  /// </summary>
  public double Ready = 0.0;
  /// <summary>
  /// Game hour at which the renewal started (time at which the dispenser was
  /// last harvested).
  /// </summary>
  public double Start = 0.0;

  public RenewalTime() {}

  public readonly bool Equals(RenewalTime other) {
    return Ready == other.Ready && Start == other.Start;
  }

  public static bool operator ==(RenewalTime a, RenewalTime b) {
    return a.Equals(b);
  }

  public static bool operator !=(RenewalTime a, RenewalTime b) {
    return !a.Equals(b);
  }

  public override readonly bool Equals([NotNullWhen(true)] object other) {
    if (other is RenewalTime t) {
      return Equals(t);
    }
    return false;
  }

  public override readonly int GetHashCode() {
    return Ready.GetHashCode() ^ (Start.GetHashCode() << 1);
  }
}

/// <summary>
/// Tracks the per player status (harvested or ripe) of a dispenser block.
/// </summary>
public class Dispenser : BlockEntityBehavior {
  /// <summary>
  /// <para>Dictionary of player uid string to renewal time in hours.</para>
  /// <para>
  /// This dictionary contains the players for which the dispener may be
  /// depleted. If the player is not in this dictionary, then the block is
  /// harvestable for them. If the player is in the dictionary, then the block
  /// is harvestable if the current game hour time is greater than the value in
  /// the dictionary.
  /// </para>
  /// <para>
  /// This is accessed from both the main thread and the render thread. So lock
  /// it before accessing it.
  /// </para>
  /// </summary>
  readonly Dictionary<string, RenewalTime> _renewalTimeByPlayer = [];
  readonly BlockBehaviors.Dispenser _blockBehavior = null;
  readonly Action<double> _redrawListener = null;

  public Dispenser(BlockEntity blockentity) : base(blockentity) {
    _blockBehavior = Block.GetBehavior<BlockBehaviors.Dispenser>();
    _redrawListener = Redraw;
  }

  public override void
  FromTreeAttributes(ITreeAttribute tree,
                     IWorldAccessor worldAccessForResolve) {
    base.FromTreeAttributes(tree, worldAccessForResolve);
    ICoreClientAPI capi = Api as ICoreClientAPI;
    lock (_renewalTimeByPlayer) {
      double myOldRenewal = 0.0;
      if (capi != null) {
        // GetRenewalHours reacquires the same lock. That's okay, because C#
        // locks are reentrant.
        myOldRenewal = GetNextRedrawTime(capi.World.Player.PlayerUID);
      }
      _renewalTimeByPlayer.Clear();
      double now = 0;
      if (Api != null) {
        now = Api.World.Calendar.TotalHours;
      }
      foreach (KeyValuePair<string, IAttribute> renewal in tree
                   .GetTreeAttribute("renewalTimeByPlayer")) {
        RenewalTime t = new();
        if (renewal.Value is DoubleAttribute d) {
          // Old versions of the mod only stored the ready time.
          t.Ready = d.value;
          if (now < t.Ready) {
            t.Start = now;
          } else {
            t.Start = t.Ready;
          }
        } else {
          TreeAttribute renewalTree = renewal.Value as TreeAttribute;
          t.Start = renewalTree.GetDouble("start");
          t.Ready = renewalTree.GetDouble("ready");
        }
        // Trim expired entries when loading from disk or from the server.
        if (t.Ready <= now) {
          continue;
        }
        _renewalTimeByPlayer[renewal.Key] = t;
      }
      if (capi != null) {
        // Check if the redraw schedule needs to be adjusted.
        double myNewRenewal = GetNextRedrawTime(capi.World.Player.PlayerUID);
        if (myOldRenewal != myNewRenewal) {
          CallbackScheduler scheduler =
              capi.ModLoader.GetModSystem<HavenSystem>().Scheduler;
          scheduler.Cancel(myOldRenewal, _redrawListener);
          scheduler.Schedule(myNewRenewal, _redrawListener);
        }
      }
    }
  }

  public override void ToTreeAttributes(ITreeAttribute tree) {
    base.ToTreeAttributes(tree);
    ITreeAttribute renewalTree =
        tree.GetOrAddTreeAttribute("renewalTimeByPlayer");
    double now = Api.World.Calendar.TotalHours;
    List<string> toRemove = [];
    lock (_renewalTimeByPlayer) {
      foreach (KeyValuePair<string, RenewalTime> renewal in
                   _renewalTimeByPlayer) {
        if (renewal.Value.Ready > now) {
          ITreeAttribute time = renewalTree.GetOrAddTreeAttribute(renewal.Key);
          time.SetDouble("start", renewal.Value.Start);
          time.SetDouble("ready", renewal.Value.Ready);
        } else {
          toRemove.Add(renewal.Key);
        }
      }
      // Trim expired entries from memory when saving to disk.
      foreach (string player in toRemove) {
        _renewalTimeByPlayer.Remove(player);
      }
    }
  }

  public override bool OnTesselation(ITerrainMeshPool mesher,
                                     ITesselatorAPI tessThreadTesselator) {
    if (Api is ICoreClientAPI capi && _blockBehavior != null) {
      float ripeness = GetRipeness(capi.World.Player.PlayerUID);
      if (_blockBehavior.RenderHarvestedBlock(mesher, tessThreadTesselator, Pos,
                                              ripeness)) {
        return true;
      }
    }
    return base.OnTesselation(mesher, tessThreadTesselator);
  }

  public override void OnBlockUnloaded() {
    base.OnBlockUnloaded();

    if (Api is ICoreClientAPI capi) {
      double renewal = GetNextRedrawTime(capi.World.Player.PlayerUID);
      CallbackScheduler scheduler =
          capi.ModLoader.GetModSystem<HavenSystem>().Scheduler;
      scheduler.Cancel(renewal, _redrawListener);
    }
  }

  public RenewalTime GetRenewalTime(string player) {
    lock (_renewalTimeByPlayer) {
      if (_renewalTimeByPlayer.TryGetValue(player, out RenewalTime renewal)) {
        return renewal;
      }
    }
    // By default return a renewal time of 0.
    return new RenewalTime();
  }

  public float GetRipeness(RenewalTime renewal) {
    if (renewal.Ready == 0.0) {
      return 1.0F;
    }
    double now = 0;
    if (Api != null) {
      now = Api.World.Calendar.TotalHours;
    }
    float ripeness =
        (float)((now - renewal.Start) / (renewal.Ready - renewal.Start));
    return Math.Clamp(ripeness, 0.0F, 1.0F);
  }

  public float GetRipeness(string player) {
    RenewalTime renewal = GetRenewalTime(player);
    return GetRipeness(renewal);
  }

  /// <summary>
  /// Find out when the block needs to be redrawn for a player
  /// </summary>
  /// <param name="player"></param>
  /// <returns>the total game hours at which the block should be
  /// redrawn</returns>
  public double GetNextRedrawTime(string player) {
    RenewalTime renewal = GetRenewalTime(player);
    double ripeness = _blockBehavior.GetNextRipeness(GetRipeness(renewal));
    if (ripeness == float.PositiveInfinity) {
      return float.PositiveInfinity;
    }
    return renewal.Start + ripeness * (renewal.Ready - renewal.Start);
  }

  public void SetRenewalTime(string player, RenewalTime value) {
    lock (_renewalTimeByPlayer) { _renewalTimeByPlayer[player] = value; }
    Blockentity.MarkDirty(true);
  }

  private void Redraw(double gameHours) {
    Api.World.BlockAccessor.MarkBlockDirty(Pos);
    if (Api is ICoreClientAPI capi) {
      double next = GetNextRedrawTime(capi.World.Player.PlayerUID);
      CallbackScheduler scheduler =
          capi.ModLoader.GetModSystem<HavenSystem>().Scheduler;
      if (next != float.PositiveInfinity) {
        // Protect against hot looping if there is a misconfiguration.
        next = Math.Min(next, gameHours + 0.01);
        scheduler.Schedule(next, _redrawListener);
      }
    }
  }

  public override void GetBlockInfo(IPlayer forPlayer, StringBuilder dsc) {
    base.GetBlockInfo(forPlayer, dsc);
    if (Api is not ICoreClientAPI capi) {
      return;
    }
    if (!capi.Settings.Bool["extendedDebugInfo"]) {
      return;
    }
    float ripeness = GetRipeness(forPlayer.PlayerUID);
    dsc.AppendLine($"ripeness: {ripeness}");
  }
}
