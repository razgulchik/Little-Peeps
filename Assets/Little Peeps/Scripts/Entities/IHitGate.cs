namespace LittlePeeps
{
    // What a gate does with a hit (IHitGate.TryConsume).
    public enum GateAnswer
    {
        Through,   // let it on to the effects — whether it pays is theirs to settle
        Refused,   // a plain bounce: no effect this time
        Kept,      // the gate did a job of its own with it, and the effects never see it: the hit WORKED though
                   // nothing paid — the bloomery burning a log to stoke its fire
    }

    // Optional gate between a collision and its effects. CollisionTarget asks every gate found on the
    // target (root + children) before dispatching a hit to its ICollisionEffects. One that refuses drops the
    // hit — the unit still bounces, a refused hit only means "no effect this time". One that keeps it ends
    // the hit there as work done (Useful), and nothing after it is asked.
    //
    // TryConsume decides and spends in one step on purpose: a gate that rations hits (VisitZone) must
    // not hand out a budget it can't then debit. Gates are asked in order and a gate that consumed
    // before a later one refused has spent a hit for nothing — keep one rationing gate per target.
    //
    // `hit` is the hit as it arrived — how (Contact), where (Point) and on which face (Side) — for a gate
    // whose answer depends on WHERE it was struck (the sawmill takes only the end it waits for). Its
    // Unit, Verdict and Final are not settled yet: the verdict is what the gates and effects decide.
    public interface IHitGate
    {
        GateAnswer TryConsume(Unit unit, in HitReport hit);
    }
}
