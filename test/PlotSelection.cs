using PrefixClassName.MsTest;

using Vintagestory.API.Config;
using Vintagestory.API.MathTools;

using Real = Haven;

namespace Haven.Test;

[PrefixTestClass]
public class PlotSelection {
  [TestMethod]
  public void Equality() {
    HavenRegionIntersection intersection =
        new() { Center = new BlockPos(100, 100, 100, Dimensions.NormalWorld),
                Radius = 30, ResourceZoneRadius = 10, SafeZoneRadius = 10 };
    Real.Haven haven = new(intersection, 2, 10);
    Real.PlotRing ring = new(10, 100, 0, 1);

    Real.PlotSelection selection1 = new();
    selection1.Haven = haven;
    selection1.Ring = ring;
    selection1.Plot = 0;

    Real.PlotSelection selection2 = new();
    selection2.Haven = haven;
    selection2.Ring = ring;
    selection2.Plot = 0;

    Assert.AreEqual(selection1, selection2);
    Assert.IsTrue(selection1.Equals(selection2));
    Assert.IsTrue(selection1.Equals((object)selection2));
    Assert.AreEqual(selection1.GetHashCode(), selection2.GetHashCode());
  }

  [TestMethod]
  public void CompareNull() {
    HavenRegionIntersection intersection =
        new() { Center = new BlockPos(100, 100, 100, Dimensions.NormalWorld),
                Radius = 30, ResourceZoneRadius = 10, SafeZoneRadius = 10 };
    Real.Haven haven = new(intersection, 2, 10);
    Real.PlotRing ring = new(10, 100, 0, 1);

    Real.PlotSelection selection1 = new();
    selection1.Haven = haven;
    selection1.Ring = ring;
    selection1.Plot = 0;

    Assert.IsFalse(selection1.Equals((Real.PlotSelection)null));
    Assert.IsFalse(selection1.Equals((object)null));
  }
}
