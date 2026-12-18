using UnityEngine;

namespace TheWayOut.Jack.Cottage
{
    /// <summary>
    /// A loose floorboard upstairs. Stepping on it makes a noise the watcher may hear (only while she is listening).
    /// Put it on a trigger box on the floor; the player must be tagged "Player".
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class CreakBoard : MonoBehaviour
    {
        [SerializeField] private StealthWatcher watcher;

        private void Reset() => GetComponent<Collider>().isTrigger = true;

        private void OnTriggerEnter(Collider other)
        {
            if (watcher != null && other.CompareTag("Player")) watcher.NoteNoise();
        }
    }
}
