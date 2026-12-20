using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using TheWayBack.Player;

namespace TheWayOut.Jack.House
{
    /// <summary>
    /// Plays Jack's Mixamo body animations on his first-person body (the legs and torso the player sees when looking down):
    /// walk, run (sprint), sneak (crouched), and the injured walk and injured run for the limp after the shot. The clips are
    /// Humanoid animations in <c>Resources/TheWayOut/Animations</c> (imported by <c>JackAnimationImportRules</c>, avatar copied from
    /// Jack's model). They are blended with a small playable graph; one shared cycle phase drives the moving gaits so a change of gait never
    /// restarts the stride, and the cycle speed follows the real speed of the player so the feet do not slide. Standing still plays a
    /// breathing idle; <see cref="SetSeated"/> plays the sitting idle (tied to the chair). While running, and while seated, the arms are
    /// swung down and back (hands behind him) so they stay out of the first-person view. <see cref="Attach"/> returns null (and the caller keeps its code-driven legs)
    /// when the clips or the model's avatar are missing.
    /// </summary>
    public class JackBodyAnimator : MonoBehaviour
    {
        private enum Gait { Walk, Run, Sneak, InjuredWalk, InjuredRun, Idle, Seated }
        private const int Moving = 5;     // the first five clips are the gaits that share one stride phase

        private static readonly string[] ClipNames = { "JackWalking", "JackRunning", "JackSneaking", "JackInjuredWalk", "JackInjuredRun", "JackBreathingIdle", "JackSittingIdle" };

        /// <summary>Player speed (m/s) at which each clip plays at its authored speed; tune if feet slide.</summary>
        private static readonly float[] ReferenceSpeed = { 1.4f, 3.6f, 1.8f, 0.95f, 2.2f };

        private const float BlendPerSecond = 4f;

        private FirstPersonController _fpc;
        private Func<bool> _limping;
        private Transform _neck;
        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private AnimationLayerMixerPlayable _layers;
        private AnimationClipPlayable _upperClip;   // breathing idle, played on the upper body only while limping so the torso stays steady
        private const float LimpStrength = 0.6f;    // share of the injured clip in the legs; the rest is the normal stride, so the limp is gentle
        /// <summary>The head bone, for lining the body up under the camera.</summary>
        public Transform Head { get; private set; }
        /// <summary>True when the standing breathing idle is (almost) the only thing playing.</summary>
        public bool IsIdle => _weight != null && _weight[(int)Gait.Idle] > 0.95f;
        private AnimationClipPlayable[] _clips;
        private float[] _length, _weight;
        private float _phase, _idlePhase, _seatPhase, _armBlend;
        private bool _wasMoving, _seated, _tied;
        private Animator _animator;

        /// <summary>
        /// Puts the animator on <paramref name="body"/> (Jack's model instance). <paramref name="limping"/> says whether to use the injured
        /// clips; <paramref name="neck"/> is kept at zero scale so the camera never sits inside the head.
        /// </summary>
        public static JackBodyAnimator Attach(GameObject body, FirstPersonController fpc, Func<bool> limping, Transform neck)
        {
            var animator = body.GetComponentInChildren<Animator>(true);
            if (animator == null || animator.avatar == null || !animator.avatar.isValid || !animator.avatar.isHuman)
            {
                Debug.LogWarning("[JackBodyAnimator] the body model has no Humanoid avatar; using the code-driven legs.");
                return null;
            }
            var clips = new AnimationClip[ClipNames.Length];
            for (int i = 0; i < clips.Length; i++)
            {
                clips[i] = Find("TheWayOut/Animations/" + ClipNames[i], ClipNames[i]);
                if (clips[i] == null)
                {
                    Debug.LogWarning("[JackBodyAnimator] clip " + ClipNames[i] + " is missing in Resources/TheWayOut/Animations; using the code-driven legs.");
                    return null;
                }
            }
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.enabled = true;

            var me = animator.gameObject.AddComponent<JackBodyAnimator>();
            me._fpc = fpc; me._limping = limping; me._neck = neck; me._animator = animator;
            me.Build(animator, clips);
            return me;
        }

        private static AnimationClip Find(string path, string clipName)
        {
            AnimationClip first = null;
            foreach (var c in Resources.LoadAll<AnimationClip>(path))
            {
                if (c.name == clipName) return c;
                if (first == null && !c.name.StartsWith("__preview__")) first = c;
            }
            return first;
        }

        private void Build(Animator animator, AnimationClip[] clips)
        {
            _graph = PlayableGraph.Create("Jack Body");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            var output = AnimationPlayableOutput.Create(_graph, "Jack Body", animator);
            _mixer = AnimationMixerPlayable.Create(_graph, clips.Length);
            _layers = AnimationLayerMixerPlayable.Create(_graph, 2);
            output.SetSourcePlayable(_layers);
            _graph.Connect(_mixer, 0, _layers, 0);
            _layers.SetInputWeight(0, 1f);
            _upperClip = AnimationClipPlayable.Create(_graph, clips[(int)Gait.Idle]);
            _upperClip.SetSpeed(0.0);
            _graph.Connect(_upperClip, 0, _layers, 1);
            _layers.SetInputWeight(1, 0f);
            var mask = new AvatarMask();
            foreach (AvatarMaskBodyPart part in System.Enum.GetValues(typeof(AvatarMaskBodyPart)))
            {
                if (part == AvatarMaskBodyPart.LastBodyPart) continue;
                bool upper = part == AvatarMaskBodyPart.Body || part == AvatarMaskBodyPart.Head || part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm
                          || part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers;
                mask.SetHumanoidBodyPartActive(part, upper);
            }
            _layers.SetLayerMaskFromAvatarMask(1, mask);
            Head = animator.GetBoneTransform(HumanBodyBones.Head);
            _clips = new AnimationClipPlayable[clips.Length];
            _length = new float[clips.Length]; _weight = new float[clips.Length];
            for (int i = 0; i < clips.Length; i++)
            {
                _clips[i] = AnimationClipPlayable.Create(_graph, clips[i]);
                _clips[i].SetApplyFootIK(false);
                _clips[i].SetSpeed(0.0);                       // we set the time ourselves, one shared phase for every clip
                _length[i] = Mathf.Max(0.1f, clips[i].length);
                _graph.Connect(_clips[i], 0, _mixer, i);
            }
            _weight[(int)Gait.Walk] = 1f;
            _mixer.SetInputWeight((int)Gait.Walk, 1f);
            _graph.Play();
        }

        private void OnEnable() { if (_graph.IsValid()) _graph.Play(); }

        private void OnDestroy() { if (_graph.IsValid()) _graph.Destroy(); }

        /// <summary>Plays the sitting idle (and puts the arms behind his back, tied) while true; the breathing idle / walking again when false.</summary>
        public void SetSeated(bool seated) { _seated = seated; _tied = seated; }

        private Gait Pick()
        {
            bool limp = _limping != null && _limping();
            if (_fpc.IsCrouching) return Gait.Sneak;
            if (_fpc.IsSprinting) return limp ? Gait.InjuredRun : Gait.Run;
            return limp ? Gait.InjuredWalk : Gait.Walk;
        }

        private void Update()
        {
            if (_fpc == null || !_graph.IsValid()) return;
            Vector3 v = _fpc.HorizontalVelocity;
            float speed = _fpc.IsGrounded ? v.magnitude : 0f;
            float dir = Vector3.Dot(v, _fpc.transform.forward) < -0.05f ? -1f : 1f;   // backing up plays the stride backwards

            bool moving = speed > (_wasMoving ? 0.15f : 0.3f);
            _wasMoving = moving;
            Gait gait = _seated ? Gait.Seated : !moving ? Gait.Idle : Pick();
            var want = new float[_weight.Length];
            want[(int)gait] = 1f;
            bool limp = !_seated && moving && _limping != null && _limping() && !_fpc.IsCrouching;
            if (limp)
            {
                // Gentle limp: mostly the normal stride with the injured clip mixed in.
                int injured = gait == Gait.Run ? (int)Gait.InjuredRun : (int)Gait.InjuredWalk;
                want[(int)gait] = 1f - LimpStrength; want[injured] = LimpStrength;
            }
            float step = BlendPerSecond * Time.deltaTime;
            float sum = 0f;
            for (int i = 0; i < _weight.Length; i++)
            {
                _weight[i] = Mathf.MoveTowards(_weight[i], want[i], step);
                sum += _weight[i];
            }
            if (sum < 0.001f) { _weight[(int)gait] = 1f; sum = 1f; }
            // Upper body: while any injured clip is playing, the torso, head and arms come from the steady breathing idle instead.
            float limpAmount = Mathf.Clamp01((_weight[(int)Gait.InjuredWalk] + _weight[(int)Gait.InjuredRun]) / sum / LimpStrength);
            _layers.SetInputWeight(1, limpAmount);
            _upperClip.SetTime(_idlePhase * _length[(int)Gait.Idle]);

            // Stride rate: blend of the active gaits' (speed / reference speed) / clip length.
            float moveW = 0f, rate = 0f;
            for (int i = 0; i < Moving; i++) { moveW += _weight[i]; rate += _weight[i] * (speed / ReferenceSpeed[i]) / _length[i]; }
            rate = moveW > 0.001f ? rate / moveW : 0f;
            if (moving) _phase = Mathf.Repeat(_phase + dir * rate * Time.deltaTime, 1f);
            _idlePhase = Mathf.Repeat(_idlePhase + Time.deltaTime / _length[(int)Gait.Idle], 1f);
            _seatPhase = Mathf.Repeat(_seatPhase + Time.deltaTime / _length[(int)Gait.Seated], 1f);

            for (int i = 0; i < _clips.Length; i++)
            {
                float ph = i < Moving ? _phase : i == (int)Gait.Idle ? _idlePhase : _seatPhase;
                _clips[i].SetTime(ph * _length[i]);
                _mixer.SetInputWeight(i, _weight[i] / sum);
            }
        }

        private void LateUpdate()
        {
            if (_neck != null) _neck.localScale = Vector3.zero;   // the animator may reset it; the camera must never be inside the head
            KeepArmsOutOfView();
        }

        /// <summary>
        /// Swings the arms down and back so the first-person view is not full of arm: fully while tied to the chair (hands together behind the
        /// seat back), and in proportion to how much of the run gaits is playing.
        /// </summary>
        private void KeepArmsOutOfView()
        {
            if (_animator == null) return;
            float run = _weight[(int)Gait.Run] + _weight[(int)Gait.InjuredRun];
            float sum = 0f; foreach (var w in _weight) sum += w;
            bool handsOnScreen = TheWayOut.Jack.Survival.FirstPersonArms.InUse;   // watch, book, pickup: those arms are drawn instead of these
            float want = (_tied || handsOnScreen) ? 1f : Mathf.Clamp01(run / Mathf.Max(0.001f, sum)) * 0.9f;
            _armBlend = Mathf.MoveTowards(_armBlend, want, 3f * Time.deltaTime);
            if (_armBlend < 0.01f) return;
            Transform root = _animator.transform;
            Vector3 fwd = root.forward, up = root.up, right = root.right;
            float b = _armBlend;
            // side: +1 = left arm (inward is towards +right)
            for (int side = 1; side >= -1; side -= 2)
            {
                bool left = side > 0;
                var upper = _animator.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                var lower = _animator.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                var hand = _animator.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                if (upper == null || lower == null || hand == null) continue;
                Vector3 inward = right * side;
                Vector3 upperDir, lowerDir;
                if (_tied)
                {
                    upperDir = -up * 0.9f - fwd * 0.3f + inward * 0.2f;          // upper arm down and a little back
                    lowerDir = -fwd * 0.55f + inward * 0.8f - up * 0.2f;         // forearm back and in: the wrists meet behind the seat back
                }
                else
                {
                    upperDir = -up * 0.85f - fwd * 0.5f + inward * 0.1f;         // arms hang down and trail behind, out of the picture
                    lowerDir = -up * 0.6f - fwd * 0.7f;
                }
                Aim(upper, lower, upperDir, b);
                Aim(lower, hand, lowerDir, b);
            }
        }

        /// <summary>Turns <paramref name="bone"/> so the line to <paramref name="child"/> points along <paramref name="dir"/>, by <paramref name="weight"/>.</summary>
        private static void Aim(Transform bone, Transform child, Vector3 dir, float weight)
        {
            Vector3 d = child.position - bone.position;
            if (d.sqrMagnitude < 1e-8f || dir.sqrMagnitude < 1e-8f) return;
            Quaternion q = Quaternion.FromToRotation(d.normalized, dir.normalized);
            bone.rotation = Quaternion.Slerp(Quaternion.identity, q, weight) * bone.rotation;
        }
    }
}
