using System;
using System.Collections.Generic;
using System.Diagnostics;

using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace Haven.CollectibleBehaviors;

/// <summary>
/// Sets the animalSeekingRange stat to a negative value while the entity is in
/// a haven safe zone.
/// </summary>
public class PlotClaimTool : CollectibleBehavior, IHotbarSelectedListener {
  private ICoreAPI _api;
  private long _listenerId = -1;
  private static readonly int HighlightSlotId = 24;
  private PlotSelection _highlighted = null;

  public PlotClaimTool(CollectibleObject collObj) : base(collObj) {}

  public override void OnLoaded(ICoreAPI api) {
    base.OnLoaded(api);
    _api = api;
  }

  public void Deselected(IPlayer player, ItemStack stack) {
    if (_api.Side == EnumAppSide.Client) {
      if (_listenerId != -1) {
        _api.Event.UnregisterGameTickListener(_listenerId);
        _listenerId = -1;
        ClearHighlights();
      }
    }
  }

  public void Selected(IPlayer player, ItemStack stack) {
    if (_api.Side == EnumAppSide.Client) {
      Trace.Assert(_listenerId == -1);
      _listenerId = _api.Event.RegisterGameTickListener(OnTick, 0);
    }
  }

  private void OnTick(float obj) {
    if (_api is ICoreClientAPI capi) {
      UpdateHighlight(capi, capi.World.Player.CurrentBlockSelection?.Position);
    }
  }

  private void UpdateHighlight(ICoreClientAPI capi, BlockPos selection) {
    if (selection == null) {
      ClearHighlights();
      return;
    }
    HavenSystem system = HavenSystem.GetSystem(capi.ModLoader);
    PlotSelection plot = system.GetPlot(selection);
    if (!plot.Valid) {
      plot = null;
    } else if (plot.Ring.Plots[plot.Plot].OwnerUID ==
               capi.World.Player.PlayerUID) {
      // The player already owns the plot.
      plot = null;
    }
    if (_highlighted == plot) {
      return;
    }
    if (plot == null) {
      ClearHighlights();
      return;
    }
    _highlighted = plot;
    capi.World.HighlightBlocks(capi.World.Player, HighlightSlotId,
                               system.GetPlotSurfaceBlocks(_highlighted));
  }

  private void ClearHighlights() {
    if (_highlighted == null) {
      return;
    }
    if (_api is ICoreClientAPI capi) {
      _highlighted = null;
      capi.World.HighlightBlocks(capi.World.Player, HighlightSlotId, []);
    }
  }

  public override void OnHeldInteractStart(ItemSlot slot, EntityAgent byEntity,
                                           BlockSelection blockSel,
                                           EntitySelection entitySel,
                                           bool firstEvent,
                                           ref EnumHandHandling handHandling,
                                           ref EnumHandling handling) {
    if (byEntity is not EntityPlayer playerEntity) {
      return;
    }
    if (blockSel == null) {
      // The player right clicked the air. No plot exists here.
      return;
    }
    string langCode = (playerEntity as IServerPlayer)?.LanguageCode ?? "";
    HavenSystem system = HavenSystem.GetSystem(_api.ModLoader);
    PlotSelection plot = system.GetPlot(blockSel.Position);
    if (plot.Haven == null || plot.Ring == null || plot.Plot == -1) {
      // No plot exists at that location. Ignore the behavior at this location.
      return;
    }
    if (plot.Ring.Plots[plot.Plot].OwnerUID == playerEntity.PlayerUID) {
      // The player already owns the plot. Ignore the behavior at this location.
      return;
    }
    if (_api is ICoreServerAPI sapi) {
      string error =
          system.ClaimPlot(blockSel.Position, langCode, playerEntity.PlayerUID,
                           playerEntity.Player.PlayerName);
      if (error != null) {
        sapi.SendIngameError((IServerPlayer)playerEntity.Player, null, error,
                             null);
      }
    }
    // The item attempted to claim a plot. Block the rest of the item behaviors.
    // This needs to run on the client side too to update the default
    // handHandling value from NotHandled so that the server gets the
    // interaction.
    handHandling = EnumHandHandling.Handled;
    handling = EnumHandling.PreventSubsequent;
  }
}
