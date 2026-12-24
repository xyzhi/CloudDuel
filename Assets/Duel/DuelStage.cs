using Mistbound;
using UnityEngine;

namespace CloudDuel
{
    // Camera anchors, actors, the cloud banks and the sword sockets are stored in the scene.
    public sealed class DuelStage : MonoBehaviour
    {
        public Camera lens;
        public AirLens grading;
        public ActorMotion rider, master;
        public CombatRig swordRig, sealRig;
        public AirSidearm sidearm;
        public AirExpression swordFace, sealFace;
        public Transform swordView, sealView;
        public Transform[] clouds, cranes;
        public Transform swordTail;
        public AudioSource wind, gestures, impact;
        public AudioClip gather, volley, seal, thunder, draw, strike, parry, jade, rush, recall;
        [Range(35, 60)] public float viewAngle = 44;
        [Range(.28f, .85f)] public float bladeSize = .53f;

        private DuelFlow game;
        private AirEffects fx;
        private AirWake wake;
        private PrologueVolley volleyPath, missedPath;
        private Vector3[] cloudStarts, craneStarts;
        private Vector3 riderStart, masterStart;
        private readonly float[] born = new float[16];
        private readonly Vector3[] orbit = new Vector3[16];
        private readonly Vector3[] pivot = new Vector3[16];
        private readonly Vector3[] radial = new Vector3[16];
        private readonly float[] orbitScale = new float[16];
        private readonly Vector3[] tips = new Vector3[16];
        private bool seated;
        private bool clash;
        private float flash;
        private float currentTime, frameTime;
        private Quaternion formationTurn = Quaternion.identity;
        private Vector3 sealCenter;
        private Vector3 Caster => riderStart + Vector3.up * 1.23f;
        private Vector3 Defender => masterStart + Vector3.up * 1.27f;
        private static readonly Color Fire = new Color(1, .13f, .07f);
        private static readonly Color Ice = new Color(.09f, .7f, 1);

        public void Prepare(DuelFlow duel)
        {
            game = duel;
            fx = new AirEffects(lens);
            wake = new AirWake(lens, .36f);
            sidearm.Equip(fx);
            cloudStarts = System.Array.ConvertAll(clouds, cloud => cloud.position);
            craneStarts = System.Array.ConvertAll(cranes, crane => crane.position);
            riderStart = rider.transform.position;
            masterStart = master.transform.position;
            volleyPath = new PrologueVolley(Defender, true);
            missedPath = new PrologueVolley(Defender, false);
            wind.Play();
            foreach (var surface in GetComponentsInChildren<MeshRenderer>())
            {
                Transform root = surface.transform.parent;
                if (!root || (!root.name.StartsWith("Horizon") && !root.name.StartsWith("StoneSpire")))
                    continue;
                var props = new MaterialPropertyBlock();
                props.SetColor("_Tint", new Color(.56f, .70f, .8f));
                props.SetFloat("_CloudLevel", root.name.StartsWith("Horizon") ? 14 : 7);
                surface.SetPropertyBlock(props);
            }
            Layout();
        }

        private void Layout()
        {
            float halfHeight = Mathf.Tan(viewAngle * Mathf.Deg2Rad * .5f);
            Vector3 OnPlane(Transform view, Vector2 point, float depth)
            {
                var local = new Vector3(point.x, point.y, 0) * (2 * halfHeight / 1080);
                return view.TransformPoint((Vector3.forward + local) * depth);
            }
            sealCenter = Defender + Vector3.back * AirCombat.SealDistance;
            for (int i = 0; i < orbit.Length; ++i)
            {
                Vector2 point = game.guide.swords[i].Position;
                radial[i] = new Vector3(point.x, point.y - 36, 0).normalized;
                // Tip the lower arc toward the lens so the rider cannot hide sword eight.
                float depth = Mathf.Lerp(7.1f, 4.53f, Ease(-radial[i].y, .52f, 1));
                orbit[i] = OnPlane(swordView, point, depth);
                pivot[i] = OnPlane(swordView, new Vector2(0, 36), depth);
                orbitScale[i] = depth / 7.1f;
            }
        }

        public void Touch(int index, Vector2 target, bool sword, bool red)
        {
            Vector3 position = ScreenPosition(target, 3.5f);
            Color tint = sword || !red ? Ice : Fire;
            fx.Scatter(position, -lens.transform.forward, tint, .16f, 27);
            fx.Impact(position, -lens.transform.forward, .29f, tint);
            if (sword) born[index] = game.Clock;
            gestures.pitch = .94f + (index % 4) * .045f;
            gestures.panStereo = Mathf.Clamp(target.x / 620, -.55f, .55f);
            gestures.PlayOneShot(jade, sword ? .32f : .23f);
        }

        public void SealReady()
        {
            impact.PlayOneShot(seal, .54f);
        }

        private Vector3 ScreenPosition(Vector2 point, float depth)
        {
            float unit = lens.pixelHeight / 1080f;
            return lens.ScreenToWorldPoint(new Vector3(lens.pixelWidth * .5f + point.x * unit,
                lens.pixelHeight * .5f + point.y * unit, depth));
        }

        public void SetPhase()
        {
            // Only change viewpoint when handing control to the other character.
            var anchor = game.MasterView ? sealView : swordView;
            lens.transform.SetPositionAndRotation(anchor.position, anchor.rotation);
            lens.fieldOfView = viewAngle;
            switch (game.State)
            {
                case Phase.Summon:
                    formationTurn = Quaternion.identity;
                    rider.ResetPose();
                    master.ResetPose();
                    impact.PlayOneShot(draw, .4f);
                    break;
                case Phase.Dispersed:
                    impact.PlayOneShot(strike, .5f);
                    for (int i = 0; i < game.Swords; ++i)
                        fx.Scatter(orbit[i], radial[i], Ice, .5f, 14);
                    break;
                case Phase.SwordsReady:
                    rider.TryPlay(ActorAction.Cast);
                    fx.Impact(Caster, Vector3.forward, 2.4f, AirEffects.Gold);
                    impact.PlayOneShot(gather, .68f);
                    break;
                case Phase.Launch:
                    rider.ResetPose();
                    rider.TryPlay(ActorAction.Cast);
                    impact.PlayOneShot(volley, .8f);
                    fx.Impact(Caster + Vector3.forward, Vector3.forward, 4, AirEffects.Gold);
                    flash = .39f;
                    break;
                case Phase.Incoming:
                    seated = false;
                    System.Array.Clear(tips, 0, tips.Length);
                    master.ResetPose();
                    master.TryPlay(ActorAction.Cast);
                    impact.PlayOneShot(rush, .44f);
                    break;
                case Phase.Hit:
                    master.TryPlay(ActorAction.Hit);
                    impact.PlayOneShot(strike, .77f);
                    fx.Impact(Defender, Vector3.back, 5, Fire);
                    flash = .82f;
                    break;
                case Phase.Counter:
                    impact.PlayOneShot(gather, .38f);
                    break;
                case Phase.Return:
                    clash = false;
                    master.TryPlay(ActorAction.Cast);
                    impact.PlayOneShot(recall, .84f);
                    impact.PlayOneShot(volley, .58f);
                    fx.Impact(sealCenter, Vector3.back, 6.8f, AirEffects.Azure);
                    flash = .58f;
                    break;
                case Phase.Victory:
                    impact.PlayOneShot(seal, .46f);
                    break;
            }
        }

        private static float Ease(float age, float start, float end)
            => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, age));

        public void Display(float now, float dt)
        {
            currentTime = now;
            frameTime = dt;
            float age = game.Age;
            var state = game.State;
            Pose(state, age, dt);
            switch (state)
            {
                case Phase.Summon:
                case Phase.SwordsReady:
                case Phase.Dispersed:
                    Conjure(state, age);
                    break;
                case Phase.Launch:
                    Launch(age);
                    break;
                case Phase.Incoming:
                    Approach(game.Flight);
                    if (game.Formed) ShowShield(-1);
                    break;
                case Phase.Hit:
                    DrawVolley(missedPath, Mathf.Lerp(volleyPath.Catch - 1, missedPath.End, age / .115f), false);
                    break;
                case Phase.Arrest:
                case Phase.Counter:
                    Arrest(state == Phase.Counter ? DuelFlow.ArrestSeconds : age);
                    break;
                case Phase.Return:
                    Reflect(age);
                    break;
                case Phase.Victory:
                    fx.Wave(Caster, age + 1.05f, 8, 4.3f, .46f);
                    break;
            }

            fx.Display(dt);
            float streaks = state == Phase.Launch ? Ease(age, .11f, .26f) * (1 - Ease(age, .54f, .96f)) * .55f :
                state == Phase.Incoming ? game.Flight * .27f :
                state == Phase.Return ? Ease(age, .25f, .55f) * (1 - Ease(age, .75f, 1.17f)) : 0;
            grading.Frame(8.5f, streaks, flash, dt);
            flash = Mathf.Max(0, flash - dt * 5.6f);
        }

        private void Pose(Phase phase, float age, float dt)
        {
            float t = currentTime;
            var up = Vector3.up;
            bool summoning = phase == Phase.Summon || phase == Phase.SwordsReady;
            float strain = phase == Phase.Hit ? Mathf.Sin(Mathf.Clamp01(age / .62f) * Mathf.PI) : 0;
            float recoil = phase == Phase.Return ? Ease(age, .88f, 1.02f) * (1 - Ease(age, 1.08f, 1.88f)) : 0;
            rider.transform.position = riderStart + up * (.055f * Mathf.Sin(t * 1.85f)) - Vector3.forward * (.51f * recoil);
            master.transform.position = masterStart + up * (.08f * Mathf.Sin(t * 1.6f + 1)) + Vector3.forward * (strain * .5f);
            float charge = game.Swords / 16f;
            swordRig.sealPhase = summoning ? .16f + charge * .68f : .5f;
            swordRig.guardWeight = summoning ? .9f : 0;
            swordRig.aimWeight = phase == Phase.Launch ? 1 : 0;
            swordRig.bank = .06f * Mathf.Sin(t * 1.9f);
            swordRig.bow = phase == Phase.Victory ? Ease(age, 0, .65f) * (1 - Ease(age, .86f, 1.5f)) : 0;
            bool holdingShield = phase == Phase.Incoming && game.Formed;
            sealRig.guardWeight = phase == Phase.Incoming && !holdingShield ? .96f : 0;
            sealRig.sealPhase = Mathf.Clamp01((game.Red + game.Blue) / 12f);
            sealRig.aimWeight = holdingShield || phase == Phase.Arrest || phase == Phase.Counter || phase == Phase.Return ? 1 : 0;
            sealRig.palmTurn = phase == Phase.Return ? Ease(age, .03f, .34f) : 0;
            sealRig.leftAim = phase == Phase.Return && game.LeftPushed ? rider.Head : null;
            sealRig.rightAim = sealRig.leftAim ? null : rider.Head;
            sealRig.bank = Mathf.Sin(t * 1.1f) * .045f - strain * .51f;
            swordFace.lightColor = AirEffects.Amber * (summoning ? charge * .25f : 0);
            sealFace.lightColor = AirEffects.Azure * sealRig.aimWeight * .28f;
            swordFace.blink = AirExpression.Blink(t % 4.6f, 2.3f);
            sealFace.blink = AirExpression.Blink(t % 5.7f, 3.1f);
            float drawPose = phase == Phase.Summon && game.Swords == 0 ? Ease(age, .1f, .93f) : 1;
            sidearm.Pose(Mathf.Clamp01(drawPose * 2), Mathf.Clamp01(drawPose * 2 - 1), summoning ? 0 : 1);

            fx.Glow(swordTail.position, .27f, AirEffects.Gold, .54f);
            wake.Sample(swordTail.position, swordTail.right, AirEffects.Amber, .45f, dt, swordTail);
            for (int i = 0; i < clouds.Length; ++i)
                clouds[i].position = cloudStarts[i] + Vector3.right * (2.8f * Mathf.Sin(t * .097f + i * 1.9f));
            for (int i = 0; i < cranes.Length; ++i)
            {
                float x = Mathf.Repeat(t * 1.32f + i * 1.5f + 33, 59) - 29;
                cranes[i].position = craneStarts[i] + new Vector3(x, .27f * Mathf.Sin(t * 2.13f + i), 0);
                cranes[i].rotation = Quaternion.Euler(3 * Mathf.Cos(t * 2.13f + i), 85, -6 + 3 * Mathf.Sin(t + i));
            }
        }

        private void Conjure(Phase phase, float age)
        {
            float fade = phase == Phase.Dispersed ? 1 - Ease(age, 0, .28f) : 1;
            if (phase == Phase.SwordsReady)
                formationTurn = Quaternion.AngleAxis(-11.25f * Ease(age, .04f, .42f), swordView.forward);
            int count = game.Swords;
            for (int i = 0; i < count; ++i)
            {
                float appear = Ease(currentTime - born[i], 0, .25f) * fade;
                if (appear <= 0) continue;
                Vector3 spoke = formationTurn * radial[i];
                var center = FormationPoint(i) + spoke * (.026f * Mathf.Sin(currentTime * 3 + i));
                Vector3 direction = (spoke + Vector3.forward * .62f).normalized;
                DrawSword(i, center, direction, bladeSize * appear * orbitScale[i], AirEffects.Gold, false);
                if (appear < 1)
                    fx.Beam(sidearm.tip.position, center, .045f, AirEffects.Gold, .56f * Mathf.Sin(appear * Mathf.PI));
            }
            if (count == 0) return;
            float gain = (.12f + .65f * count / 16f) * fade;
            var focus = pivot[0];
            fx.Ring(focus, Vector3.forward, 3.95f, AirEffects.Gold, gain);
            fx.Ring(focus, Vector3.forward, 2.54f, AirEffects.Amber, gain * .83f);
        }

        private Vector3 FormationPoint(int i) => pivot[i] + formationTurn * (orbit[i] - pivot[i]);

        private void Launch(float age)
        {
            // Turn the ring forward first, then follow the original prologue samples.
            const float align = .24f;
            float rise = Ease(age, 0, align);
            float frame = Mathf.InverseLerp(align, DuelFlow.LaunchSeconds, age) * HandoffFrame;
            for (int i = 0; i < orbit.Length; ++i)
            {
                int slot = (18 - i) % 16;
                var pose = volleyPath.Sample(slot, frame);
                Vector3 center = Vector3.Lerp(FormationPoint(i), pose.position, rise);
                Vector3 initial = (formationTurn * radial[i] + Vector3.forward * .62f).normalized;
                Vector3 direction = Vector3.Slerp(initial, pose.direction, rise);
                DrawSword(slot, center, direction, Mathf.Lerp(bladeSize * orbitScale[i], AirCombat.BladeScale, rise),
                    AirEffects.Amber, age > align);
            }
        }

        // Each blade travels at constant speed until the catch. Both views
        // meet halfway through the same path, including on the defender's retry.
        private float HandoffFrame => (volleyPath.Catch - 1) * .5f;

        private void Approach(float flight)
        {
            DrawVolley(volleyPath, Mathf.Lerp(HandoffFrame, volleyPath.Catch - 1, flight), false);
        }

        private void DrawVolley(PrologueVolley path, float frame, bool held)
        {
            for (int i = 0; i < 16; i++)
            {
                var pose = path.Sample(i, frame);
                if (!pose.active) continue;
                Color tint = held ? Color.Lerp(AirEffects.Gold, AirEffects.Azure, pose.turn) :
                    pose.turn > 0 ? AirEffects.Azure : AirEffects.Amber;
                DrawSword(i, pose.position, pose.direction, AirCombat.BladeScale, tint, !held);
            }
        }

        // Negative contact draws only the rotating seal, without the impact ripple.
        private void ShowShield(float contact)
        {
            fx.Reversal(sealCenter, Vector3.back, contact, 0, contact < 0 ? .76f : 1);
        }

        private void Arrest(float age)
        {
            float catchTime = AirCombat.CatchSeconds;
            float frame = Mathf.Lerp(volleyPath.Catch - 1, volleyPath.Seated, age / catchTime);
            DrawVolley(volleyPath, frame, age >= catchTime);
            ShowShield(Mathf.Min(1, (age - catchTime) * 6));
            if (age < catchTime || seated) return;
            seated = true;
            impact.PlayOneShot(parry, .75f);
            fx.Impact(sealCenter, Vector3.back, 3.6f, AirEffects.Azure);
            flash = .55f;
            for (int i = 0; i < 16; i++)
            {
                var pose = volleyPath.Sample(i, volleyPath.Seated);
                fx.Scatter(pose.position + pose.direction * AirCombat.TipLength, Vector3.back, AirEffects.Gold, .37f, 16);
            }
        }

        private void Reflect(float age)
        {
            bool turning = age < .31f;
            float frame = turning
                ? Mathf.Lerp(volleyPath.BeforeTurn, volleyPath.Returned, age / .31f)
                : Mathf.Lerp(volleyPath.Returned, volleyPath.End, Mathf.InverseLerp(.31f,.9f,age));
            DrawVolley(volleyPath, frame, turning);
            fx.Reversal(sealCenter, Vector3.back, 1, Ease(age,0,.31f), 1 - Ease(age,.31f,.48f));
            if (age < .68f) return;
            fx.Ward(Caster, lens.transform.rotation, 2.13f, AirEffects.Azure, 1 - Ease(age, 1.12f, 1.66f));
            if (age < .88f) return;
            if (!clash)
            {
                clash = true;
                impact.PlayOneShot(thunder, .72f);
                impact.PlayOneShot(parry, .66f);
                fx.Impact(Caster, Vector3.up, 14, AirEffects.Azure);
                fx.Impact(Caster, Vector3.forward, 8, AirEffects.Gold);
                flash = .85f;
            }
            fx.Wave(Caster, age - .88f, 8, 4.3f, .55f);
        }

        private void DrawSword(int index, Vector3 center, Vector3 direction, float scale, Color color, bool trail)
        {
            Vector3 axis = Vector3.Cross(direction, lens.transform.forward);
            Vector3 up = axis.sqrMagnitude > .001f ? axis.normalized : lens.transform.up;
            Quaternion rotation = Quaternion.LookRotation(direction, up) * Quaternion.Euler(0, 0, 22);
            fx.Blade(center, rotation, scale);
            Vector3 tip = center + direction * (scale * 1.18f);
            if (!trail) fx.Glow(tip, .42f, color, .85f);
            fx.Stroke(center - direction * scale * .54f, tip, .031f, color, .91f);
            if (trail)
            {
                Vector3 old = tips[index];
                if ((old - center).sqrMagnitude > 64 || old == Vector3.zero)
                    old = center - direction * .8f;
                Vector3 tail = Vector3.Lerp(old, center, 1 - Mathf.Exp(-frameTime * 3.8f));
                fx.Beam(tail, center + direction * .44f, .26f, color, .84f, true);
                tips[index] = tail;
            }
            else tips[index] = center;
        }

        private void OnDestroy()
        {
            fx?.Dispose();
            wake?.Dispose();

        }
    }
}
