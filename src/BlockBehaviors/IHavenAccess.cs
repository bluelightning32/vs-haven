using Vintagestory.API.Common;

namespace Haven.BlockBehaviors;

/// <summary>
/// Lets a block override the player permissions inside a haven.
/// </summary>
public interface IHavenAccess {
  /// <summary>
  /// Tests whether the block is allowed to be broken in common areas of a
  /// haven.
  /// </summary>
  /// <param name="haven"></param>
  /// <param name="player"></param>
  /// <param name="blockSel"></param>
  /// <param name="handled"></param>
  /// <returns>null if the block may be broken, or an error code if it may
  /// not</returns>
  string TestCommonAreaBlockBreak(Haven haven, IPlayer player,
                                  BlockSelection blockSel,
                                  ref EnumHandling handled);
}