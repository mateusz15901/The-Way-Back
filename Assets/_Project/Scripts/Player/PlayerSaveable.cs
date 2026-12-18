using System;
using UnityEngine;
using TheWayBack.Core.Save;

namespace TheWayBack.Player
{
    /// <summary>Saves the player's position and view direction. Needs a SaveableEntity on the same object.</summary>
    [RequireComponent(typeof(FirstPersonController))]
    public class PlayerSaveable : MonoBehaviour, ISaveable
    {
        [Serializable]
        private struct State
        {
            public Vector3 position;
            public float yaw;
            public float pitch;
        }

        public string CaptureState()
        {
            var controller = GetComponent<FirstPersonController>();
            return JsonUtility.ToJson(new State
            {
                position = transform.position,
                yaw = controller.Yaw,
                pitch = controller.Pitch
            });
        }

        public void RestoreState(string json)
        {
            var state = JsonUtility.FromJson<State>(json);
            GetComponent<FirstPersonController>().Teleport(state.position, state.yaw, state.pitch);
        }
    }
}
