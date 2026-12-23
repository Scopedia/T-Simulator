using NUnit.Framework;
using TSim.Simulation;

public class PlatformQueueTests
{
    [Test]
    public void FirstArrived_BoardsFirst()
    {
        var q = new PlatformQueue(2);
        q.Arrive(0, 7);
        q.Arrive(0, 2);
        q.Arrive(0, 9);
        Assert.IsTrue(q.TryBoard(0, out int a)); Assert.AreEqual(7, a);
        Assert.IsTrue(q.TryBoard(0, out int b)); Assert.AreEqual(2, b);
        Assert.AreEqual(1, q.Waiting(0));
    }

    [Test]
    public void Stations_AreSeparate()
    {
        var q = new PlatformQueue(2);
        q.Arrive(0, 5);
        Assert.IsFalse(q.TryBoard(1, out _));
        Assert.AreEqual(1, q.Waiting(0));
    }

    [Test]
    public void Peek_DoesNotRemove()
    {
        var q = new PlatformQueue(1);
        q.Arrive(0, 4);
        Assert.IsTrue(q.TryPeekNext(0, out int p)); Assert.AreEqual(4, p);
        Assert.AreEqual(1, q.Waiting(0));
    }
}