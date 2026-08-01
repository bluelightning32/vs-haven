using System;

namespace Haven;

public class PlotSelection : IEquatable<PlotSelection> {
  public Haven Haven;
  public PlotRing Ring;
  public int Plot;

  public bool Equals(PlotSelection other) {
    if (other == null) {
      return false;
    }
    return Haven == other.Haven && Ring == other.Ring && Plot == other.Plot;
  }

  public override bool Equals(object obj) {
    return obj is PlotSelection other && Equals(other);
  }

  public override int GetHashCode() {
    return HashCode.Combine(Haven, Ring, Plot);
  }

  /// <summary>
  /// Indicates whether this refers to a valid plot. Otherwise there was no plot
  /// at the requested location.
  /// </summary>
  public bool Valid => Haven != null && Ring != null && Plot != -1;
}
