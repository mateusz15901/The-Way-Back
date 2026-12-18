using UnityEngine;
using TheWayBack.Audio;
using TheWayBack.Core;

namespace TheWayBack.Player
{
    /// <summary>
    /// Plays footsteps by distance travelled. The surface is read from a <see cref="SurfaceIdentifier"/>
    /// on the floor collider below the player; otherwise the default set is used.
    /// </summary>
    public class FootstepPlayer : MonoBehaviour
    {
        [SerializeField] private FirstPersonController controller;
        [SerializeField] private FootstepSet defaultFootsteps;
        [SerializeField] private float walkStride = 0.75f;
        [SerializeField] private float sprintStride = 1.05f;
        [SerializeField, Range(0f, 1f)] private float crouchVolumeScale = 0.4f;

        private float _distance;

        private void Awake()
        {
            if (controller == null) controller = GetComponent<FirstPersonController>();
        }

        private void Update()
        {
            if (controller == null || !controller.IsGrounded) return;

            float speed = controller.HorizontalVelocity.magnitude;
            if (speed < 0.1f)
            {
                _distance = walkStride * 0.6f; // the first step after standing still comes quickly
                return;
            }

            _distance += speed * Time.deltaTime;
            float stride = controller.IsSprinting ? sprintStride : walkStride;
            if (_distance < stride) return;
            _distance = 0f;
            PlayStep();
        }

        private void PlayStep()
        {
            FootstepSet set = defaultFootsteps;
            if (Physics.Raycast(transform.position + Vector3.up * 0.2f, Vector3.down, out RaycastHit hit, 0.6f, ~0,
                    QueryTriggerInteraction.Ignore))
            {
                var surface = hit.collider.GetComponentInParent<SurfaceIdentifier>();
                if (surface != null && surface.footsteps != null) set = surface.footsteps;
            }
            if (set == null) return;

            var audio = Services.Get<AudioManager>();
            if (audio == null) return;

            float volume = set.volume * (controller.IsCrouching ? crouchVolumeScale : 1f) * (controller.IsSprinting ? 1.25f : 1f);
            audio.PlayAt(set.Next(), transform.position, volume, Random.Range(set.pitchRange.x, set.pitchRange.y), 1f, 15f);
        }
    }
}
