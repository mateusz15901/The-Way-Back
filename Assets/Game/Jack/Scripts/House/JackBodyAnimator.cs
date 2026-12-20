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
    /// Jack's model). They are blended with a small playable graph; one shared cycle phase drives all of them so a change of gait never
    /// restarts the stride, and the cycle speed follows the real speed of the player so the feet do not slide. When the player stops, the
    /// cycle eases to its nearest "legs together" pose. <see cref="Attach"/> returns null (and the caller keeps its code-driven legs)
    /// when the clips or the model's avatar are missing.
    /// </summary>
    public class JackBodyAnimator : MonoBehaviour
    {
        private enum Gait { Walk, Run, Sneak, InjuredWalk, InjuredRun }

        private static readonly string[] ClipNames = { "JackWalking", "JackRunning", "JackSneaking", "JackInjuredWalk", "JackInjuredRun" };

        /// <summary>Player speed (m/s) at which each clip plays at its authored speed; tune if feet slide.</summary>
        private static readonly float[] ReferenceSpeed = { 1.4f, 3.6f, 0.9f, 0.95f, 2.2f };

        /// <summary>Cycle position (0..1) where the legs pass each other: the pose he settles into when he stops. A guess for Mixamo walks; tune by eye.</summary>
        private const float RestPhase = 0.25f;
        private const float BlendPerSecond = 4f;

        private FirstPersonController _fpc;
        private Func<bool> _limping;
        private Transform _neck;
        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private AnimationClipPlayable[] _clips;
        private float[] _length, _weight;
        private float _phase;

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
            me._fpc = fpc; me._limping = limping; me._neck = neck;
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
            output.SetSourcePlayable(_mixer);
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

            int target = (int)Pick();
            float step = BlendPerSecond * Time.deltaTime;
            float sum = 0f;
            for (int i = 0; i < _weight.Length; i++)
            {
                _weight[i] = Mathf.MoveTowards(_weight[i], i == target ? 1f : 0f, step);
                sum += _weight[i];
            }
            if (sum < 0.001f) { _weight[target] = 1f; sum = 1f; }

            // Cycle rate: blend of the active clips' (speed / reference speed) / clip length.
            float rate = 0f;
            for (int i = 0; i < _weight.Length; i++) rate += (_weight[i] / sum) * (speed / ReferenceSpeed[i]) / _length[i];

            if (speed > 0.15f)
            {
                _phase = Mathf.Repeat(_phase + dir * rate * Time.deltaTime, 1f);
            }
            else
            {
                // Standing: ease to the nearest legs-together pose (RestPhase or half a cycle later) instead of freezing mid-stride.
                float a = Mathf.Repeat(RestPhase, 0.5f);
                float local = Mathf.Repeat(_phase - a, 0.5f);
                float delta = local < 0.25f ? -local : 0.5f - local;
                _phase = Mathf.Repeat(_phase + Mathf.Clamp(delta, -0.6f * Time.deltaTime, 0.6f * Time.deltaTime), 1f);
            }

            for (int i = 0; i < _clips.Length; i++)
            {
                _clips[i].SetTime(_phase * _length[i]);
                _mixer.SetInputWeight(i, _weight[i] / sum);
            }
        }

        private void LateUpdate()
        {
            if (_neck != null) _neck.localScale = Vector3.zero;   // the animator may reset it; the camera must never be inside the head
        }
    }
}
