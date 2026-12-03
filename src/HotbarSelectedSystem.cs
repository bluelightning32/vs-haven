using System.Collections.Generic;

using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace Haven;

interface IHotbarSelectedListener {
  void Selected(IPlayer player, ItemStack stack);
  void Deselected(IPlayer player, ItemStack stack);
}

/// <summary>
/// Notifies collectibles when they are selected and deselected in the active
/// hotbar.
/// </summary>
class HotbarSelectedSystem {
  private readonly ICoreAPI _api;
  private readonly ILogger _logger;
  private readonly Dictionary<IPlayer, ItemStack> _selected = [];

  public HotbarSelectedSystem(ICoreAPI api, ILogger logger) {
    _api = api;
    _logger = logger;
    if (api is ICoreClientAPI capi) {
      capi.Event.AfterActiveSlotChanged += AfterActiveSlotChangedClient;
      capi.Event.PlayerJoin += OnPlayerJoin;
    } else if (api is ICoreServerAPI sapi) {
      sapi.Event.AfterActiveSlotChanged += AfterActiveSlotChangedServer;
      sapi.Event.PlayerJoin += OnPlayerJoin;
    }
  }

  private void OnPlayerJoin(IPlayer player) {
    player.InventoryManager.GetHotbarInventory().SlotModified += slot =>
        OnSlotModified(player, slot);
  }

  private void OnSlotModified(IPlayer player, int slot) {
#if false
    _logger.Audit("Slot {0} modified for {1}.", slot, player.PlayerName);
#endif
    if (player.InventoryManager.ActiveHotbarSlotNumber == slot) {
      SlotChanged(player);
    }
  }

  private void AfterActiveSlotChangedServer(IServerPlayer player,
                                            ActiveSlotChangeEventArgs args) {
#if false
    _logger.Audit("Slot changed for {0} from {1} to {2}.", player.PlayerName,
args.FromSlot, args.ToSlot);
#endif
    SlotChanged(player);
  }

  private void AfterActiveSlotChangedClient(ActiveSlotChangeEventArgs args) {
#if false
    _logger.Audit("Slot changed from {0} to {1}.", args.FromSlot, args.ToSlot);
#endif
    if (_api is ICoreClientAPI capi) {
      SlotChanged(capi.World.Player);
    }
  }

  private void SlotChanged(IPlayer player) {
    ItemStack old = _selected.GetValueOrDefault(player, null);
    ItemStack current = player.InventoryManager.ActiveHotbarSlot.Itemstack;
    _selected[player] = current;
    NotifyChanged(player, old, current);
  }

  static private void NotifyChanged(IPlayer player, ItemStack old,
                                    ItemStack current) {
    if (old != null) {
      foreach (CollectibleBehavior behavior in old.Collectible
                   .CollectibleBehaviors) {
        if (behavior is IHotbarSelectedListener listener) {
          listener.Deselected(player, old);
        }
      }
    }
    if (current != null) {
      foreach (CollectibleBehavior behavior in current.Collectible
                   .CollectibleBehaviors) {
        if (behavior is IHotbarSelectedListener listener) {
          listener.Selected(player, current);
        }
      }
    }
  }
}