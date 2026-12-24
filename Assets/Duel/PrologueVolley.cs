using Mistbound;
using UnityEngine;

namespace CloudDuel
{
    // Sample the original prologue at its own 120 Hz tick rate. The gesture
    // controller can retime, stop and replay it without changing the flight path.
    internal sealed class PrologueVolley
    {
        internal struct Pose
        {
            public Vector3 position, direction;
            public float turn;
            public bool active;
        }

        private readonly Pose[,] frames = new Pose[208,16];
        public int Catch { get; private set; } = -1;
        public int Seated { get; private set; } = -1;
        public int BeforeTurn { get; private set; } = -1;
        public int Returned { get; private set; } = -1;
        public int End { get; private set; }

        public PrologueVolley(Vector3 defender, bool counter)
        {
            var match = new AirCombat();
            var sequence = new AirDuelSequence(match);
            var rotation = Quaternion.Euler(0,-90,0);
            for (int tick = 3260; tick <= 3460; ++tick)
            {
                // No reversal order on a failed trace. Original homing continues to impact.
                if (!counter && tick > 3295) match.Step(1f / 120);
                else sequence.AdvanceTo(tick / 120f);
                int count = 0;
                foreach (var s in match.Shots)
                {
                    if (s.art != AirArt.Array) continue;
                    count++;
                    bool returning = s.owner == sequence.master;
                    if (s.Frozen && Catch < 0) Catch = End;
                    if (s.OnSeal && Seated < 0) Seated = End;
                    if (s.OnSeal && s.Turn == 0) BeforeTurn = End;
                    if (returning && Returned < 0) Returned = End;
                    frames[End,s.ordinal] = new Pose {
                        active = true,
                        position = defender + rotation * (s.position - sequence.master.Focus),
                        direction = rotation * s.direction,
                        turn = returning ? 1 : s.Frozen ? s.Turn : 0
                    };
                }
                if (count == 0)
                {
                    if (End > 0) break;
                    continue;
                }
                End++;
            }
            if (End == 0 || counter && !(Catch > 0 && Seated > Catch && BeforeTurn > Seated && Returned > BeforeTurn))
                throw new System.InvalidOperationException("Prologue array events missing");
            Debug.Log($"Cloud Duel volley: catch={Catch} seated={Seated} turn={BeforeTurn} return={Returned} end={End}");
        }

        public Pose Sample(int index, float frame)
        {
            frame = Mathf.Clamp(frame,0,End);
            int n = Mathf.FloorToInt(frame);
            Pose a = frames[n,index], b = frames[n+1,index];
            if (!a.active || !b.active) return a;
            float t = frame - n;
            a.position = Vector3.Lerp(a.position,b.position,t);
            a.direction = Vector3.Slerp(a.direction,b.direction,t);
            a.turn = Mathf.Lerp(a.turn,b.turn,t);
            return a;
        }
    }
}
