using UnityEngine;
using TheWayBack.Interaction;
using TheWayOut.Jack.Props;

namespace TheWayOut.Jack.Cottage
{
    /// <summary>
    /// Lets the spoon from the kitchen free the stuck bedroom drawer, and puts the screwdriver inside it. It finds
    /// the stuck drawer by itself, frees it as soon as the player carries the spoon, and shows the screwdriver once
    /// the drawer has been opened.
    /// </summary>
    public class StuckDrawerPry : MonoBehaviour
    {
        [SerializeField] private string toolItemId = "spoon";
        [SerializeField, Tooltip("The screwdriver pickup, inactive until the drawer is open.")] private GameObject reveal;

        private Drawer _drawer;
        private float _nextCheck;
        private bool _freed;

        private void Start()
        {
            foreach (var drawer in Object.FindObjectsByType<Drawer>(FindObjectsSortMode.None))
                if (drawer.IsStuck) { _drawer = drawer; break; }

            if (_drawer != null && reveal != null)
            {
                reveal.transform.SetParent(_drawer.transform, false);
                reveal.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            }
        }

        private void Update()
        {
            if (_drawer == null || Time.time < _nextCheck) return;
            _nextCheck = Time.time + 0.5f;

            if (!_freed && _drawer.IsStuck && Inventory.Has(toolItemId))
            {
                _drawer.SetStuck(false);
                _freed = true;
                CottageDirector.Hint("The spoon should fit that stuck drawer.");
            }
            else if (reveal != null && !reveal.activeSelf && _drawer.IsOpen && !Inventory.Has("screwdriver"))
            {
                reveal.SetActive(true);
            }
        }
    }
}
