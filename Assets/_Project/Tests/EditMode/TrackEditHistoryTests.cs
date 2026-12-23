using NUnit.Framework;
using TSim.Simulation;

public class TrackEditHistoryTests
{
    // Basit ağ: 0 ---e0--- 1 ---e1--- 2 ; e1 eski (kapalı)
    private static RailNetwork Net()
    {
        var net = new RailNetwork(3, 2);
        net.SetEdge(0, 0, 1, new Polyline2D(new float[] { 0, 0, 100, 0 }), 20f, true);
        net.SetEdge(1, 1, 2, new Polyline2D(new float[] { 100, 0, 200, 0 }), 20f, false);
        return net;
    }

    [Test]
    public void Execute_RepairsTrack()
    {
        var net = Net();
        var h = new TrackEditHistory();
        h.Execute(new RepairTrackCommand(net, 1, 300));
        Assert.IsTrue(net.Usable(1));
        Assert.AreEqual(1, h.UndoCount);
    }

    [Test]
    public void Undo_ClosesTrack_AndRedoOpensAgain()
    {
        var net = Net();
        var h = new TrackEditHistory();
        h.Execute(new RepairTrackCommand(net, 1, 300));
        Assert.IsTrue(h.Undo(out var undone));
        Assert.AreEqual(300, undone.Cost);
        Assert.IsFalse(net.Usable(1));
        Assert.IsTrue(h.Redo(out _));
        Assert.IsTrue(net.Usable(1));
    }

    [Test]
    public void NewEdit_ClearsRedo()
    {
        var net = Net();
        var h = new TrackEditHistory();
        h.Execute(new RepairTrackCommand(net, 1, 300));
        h.Undo(out _);
        Assert.AreEqual(1, h.RedoCount);
        h.Execute(new RepairTrackCommand(net, 1, 300));
        Assert.AreEqual(0, h.RedoCount);
    }

    [Test]
    public void Undo_OnEmpty_ReturnsFalse()
    {
        var h = new TrackEditHistory();
        Assert.IsFalse(h.Undo(out _));
        Assert.IsFalse(h.Redo(out _));
    }
}