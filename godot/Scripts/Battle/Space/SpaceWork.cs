using System;
using System.Threading;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// What other threads do for a battle, so that a game that closes can wait for it. Nothing in here may have a first value that has to be worked out (static readonly ... = something): the threads that cut the stones ask GoesOn, and when they
/// were the first to touch SpaceScene, its first values asked the engine for the graphics chip's name, which waits for the window's thread, which was waiting for the stones: the game stood still for good.
/// </summary>
static class SpaceWork
{
    static volatile bool _closing; static int _working; public static bool Closing => _closing;
    /// <summary>Whatever another thread does for a battle with the engine's things runs in here.</summary>
    public static T Works<T>(Func<T> work) { Interlocked.Increment(ref _working); try { GoesOn(); return work(); } finally { Interlocked.Decrement(ref _working); } }
    /// <summary>Asked between two steps of such work: does the game still run? If not, it ends there.</summary>
    public static void GoesOn() { if (_closing) throw new OperationCanceledException("the game closes"); }
    /// <summary>The game closes: whatever is being worked out ends at its next step, and that is waited for: a thread that still makes a picture when the engine is gone takes the game down with it. The engine's queue is emptied meanwhile, for that thread may wait for just this.
    /// What has not ended after two seconds never touches the engine again: the process ends itself, as Main.Guard does it later.</summary>
    public static void Closes()
    {
        _closing = true; var clock = System.Diagnostics.Stopwatch.StartNew(); while (Volatile.Read(ref _working) > 0 && clock.ElapsedMilliseconds < 2000) { RenderingServer.ForceSync(); Thread.Sleep(10); }
        if (Volatile.Read(ref _working) == 0) return; GD.PrintErr("A place was still being worked out after 2 s, the process ends itself."); System.Diagnostics.Process.GetCurrentProcess().Kill();
    }
}
