using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TheWayBack.Core;
using TheWayBack.Interaction;

namespace TheWayOut.Jack.Survival
{
    /// <summary>
    /// Space spreads Jack's camo blanket on the ground in front of him and lays out everything he carries on it (the rucksack's outside things included);
    /// Space again folds it up. Nothing locks: he can still walk and look, so he reads the blanket by looking at it. Looking at a pile shows its name, how many and its
    /// description; E uses it (eat, drink, bandage) and the pile shrinks. Each kind of item always lies on its own spot (<see cref="BlanketLayout"/>) and a spot
    /// shows at most <see cref="ItemDefinition.MaxStack"/> pieces. State is the <see cref="Backpack"/> counters, so nothing new is saved.
    /// <para>Walking more than a few metres away folds the blanket up on its own. It will not spread on uneven ground, over a missing floor or inside a wall.</para>
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class BlanketView : MonoBehaviour
    {
        /// <summary>Set by the Tab view's Space: spread the blanket as soon as the pack is put away.</summary>
        public static bool RequestLayOut;

        private const float NearEdge = 0.55f, FoldDistance = 6f, MaxUneven = 0.3f;

        private sealed class Pile { public Transform Group; public ItemDefinition Def; public int Count; public float Lift; }

        private GameObject _root;
        private Transform _items;
        private readonly Dictionary<Vector2Int, Pile> _piles = new Dictionary<Vector2Int, Pile>();
        private bool _out, _dirty;
        private float _requestedAt;
        private Vector2Int _target; private bool _hasTarget;
        private GameObject _canvasGo; private Text _name, _help;
        private float _messageUntil;
        private static readonly Collider[] Hits = new Collider[16];

        public bool IsOut => _out;

        private void OnEnable() { Backpack.Changed += MarkDirty; }
        private void OnDisable() { Backpack.Changed -= MarkDirty; FoldUp(); }
        private void OnDestroy() { if (_canvasGo != null) Destroy(_canvasGo); if (_root != null) Destroy(_root); }
        private void MarkDirty() => _dirty = true;

        private static bool CanAct()
            => SurvivalStats.Instance != null && !PauseState.IsPaused && !PauseState.OpeningBlocked && !ControlLocks.IsLocked && Time.timeScale > 0f;

        private void Update()
        {
            var cam = Camera.main;
            var kb = Keyboard.current; var pad = Gamepad.current;
            // stamp the request first; the old order compared against a zero stamp and threw every request away
            if (RequestLayOut && _requestedAt <= 0f) _requestedAt = Time.unscaledTime;
            if (RequestLayOut && Time.unscaledTime - _requestedAt > 3f) RequestLayOut = false;
            if (!RequestLayOut) _requestedAt = 0f;

            bool press = (kb != null && kb.spaceKey.wasPressedThisFrame) || (pad != null && pad.buttonWest.wasPressedThisFrame);
            if (cam == null || !CanAct()) return;

            if (RequestLayOut) { RequestLayOut = false; _requestedAt = 0f; if (!_out) LayOut(cam); }
            else if (press) { if (_out) FoldUp(); else LayOut(cam); }
            if (!_out) return;

            if (Vector3.Distance(cam.transform.position, _root.transform.position) > FoldDistance) { FoldUp(); return; }
            if (_dirty) { Rebuild(); _dirty = false; }
            FindTarget(cam);
            if (_hasTarget && ((kb != null && kb.eKey.wasPressedThisFrame) || (pad != null && pad.buttonSouth.wasPressedThisFrame))) UseTarget();
        }

        private void LateUpdate()
        {
            foreach (var p in _piles.Values)
            {
                bool sel = _hasTarget && _piles.TryGetValue(_target, out var t) && t == p;
                p.Lift = Mathf.MoveTowards(p.Lift, sel ? 0.02f : 0f, Time.unscaledDeltaTime * 0.15f);
                p.Group.localPosition = new Vector3(p.Group.localPosition.x, p.Lift, p.Group.localPosition.z);
            }
            UpdateLabels();
        }

        // ------------------------------------------------------------------ spreading and folding

        private void LayOut(Camera cam)
        {
            Vector3 fwd = cam.transform.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = cam.transform.up; fwd.y = 0f; fwd.Normalize();
            Vector3 centre = cam.transform.position + fwd * (NearEdge + BlanketLayout.Depth * 0.5f);
            var rot = Quaternion.LookRotation(fwd, Vector3.up);

            // read the ground under 9 points: the cloth rests on the highest, and will not spread on a slope or over a gap
            float lo = float.MaxValue, hi = float.MinValue;
            for (int ix = -1; ix <= 1; ix++)
                for (int iz = -1; iz <= 1; iz++)
                {
                    Vector3 p = centre + rot * new Vector3(ix * (BlanketLayout.Width * 0.5f - 0.1f), 0f, iz * (BlanketLayout.Depth * 0.5f - 0.1f));
                    if (!Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore)) { Say("There is no ground to lay it on."); return; }
                    lo = Mathf.Min(lo, hit.point.y); hi = Mathf.Max(hi, hit.point.y);
                }
            if (hi - lo > MaxUneven) { Say("The ground is too uneven here."); return; }
            Vector3 pos = new Vector3(centre.x, hi + 0.004f, centre.z);

            int n = Physics.OverlapBoxNonAlloc(pos + Vector3.up * 0.16f, new Vector3(BlanketLayout.Width * 0.5f, 0.1f, BlanketLayout.Depth * 0.5f), Hits, rot, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (Hits[i] != null && Hits[i].transform.root != cam.transform.root) { Say("There is no room to lay it out here."); return; }

            if (_root == null) { _root = new GameObject("Blanket"); BlanketMesh.Create(_root.transform); var it = new GameObject("Items"); it.transform.SetParent(_root.transform, false); _items = it.transform; }
            _root.transform.SetPositionAndRotation(pos, rot);
            _root.SetActive(true);
            _out = true; _dirty = true; _hasTarget = false;
            if (_canvasGo == null) BuildUi();
            _canvasGo.SetActive(true);
        }

        private void FoldUp()
        {
            _out = false; _hasTarget = false;
            if (_root != null) _root.SetActive(false);
            if (_canvasGo != null) _canvasGo.SetActive(false);
        }

        // ------------------------------------------------------------------ the piles

        private void Rebuild()
        {
            foreach (var p in _piles.Values) if (p.Group != null) Destroy(p.Group.gameObject);
            _piles.Clear();
            foreach (var kv in Backpack.Contents())
            {
                var def = kv.Key;
                if (!BlanketLayout.TryGetSpot(def.Id, out var spot)) continue;
                int count = Mathf.Clamp(kv.Value, 1, Mathf.Max(1, def.MaxStack));
                var group = new GameObject(def.Id).transform;
                group.SetParent(_items, false);
                var c = BlanketLayout.CellCentre(spot);
                group.localPosition = new Vector3(c.x, 0f, c.y); group.localRotation = Quaternion.identity;
                BuildPile(group, def, count);
                _piles[spot] = new Pile { Group = group, Def = def, Count = kv.Value };
            }
        }

        /// <summary>Lays <paramref name="count"/> pieces of one item in its spot: tidy rows, and layers when a spot would overflow. Long things (stick, knife, axe) lie down; the rest stand.</summary>
        private static void BuildPile(Transform group, ItemDefinition def, int count)
        {
            float cw = BlanketLayout.CellW * 0.94f, cd = BlanketLayout.CellD * 0.94f;
            var probe = MakePiece(def, out Vector3 size, out bool lying);
            float fx = lying ? size.y : size.x, fz = lying ? size.z * 1.1f : size.z, layerH = lying ? size.x * 0.85f : size.y;
            float s = Mathf.Min(1f, cw / Mathf.Max(0.01f, fx), cd / Mathf.Max(0.01f, fz));
            int cols = Mathf.Max(1, Mathf.FloorToInt(cw / (fx * s * 1.04f))), rows = Mathf.Max(1, Mathf.FloorToInt(cd / (fz * s * 1.04f)));
            int perLayer = cols * rows;
            var rng = new System.Random(def.Id.GetHashCode());
            float top = BlanketMesh.Thickness + 0.004f;
            for (int i = 0; i < count; i++)
            {
                var piece = i == 0 ? probe : MakePiece(def, out _, out _);
                int layer = i / perLayer, k = i % perLayer;
                int inLayer = Mathf.Min(perLayer, count - layer * perLayer);
                int usedCols = Mathf.Min(cols, inLayer), usedRows = Mathf.CeilToInt(inLayer / (float)usedCols);
                int col = k % usedCols, row = k / usedCols;
                float stepX = Mathf.Min(fx * s * 1.04f, cw / usedCols), stepZ = Mathf.Min(fz * s * 1.04f, cd / usedRows);
                float x = (col - (usedCols - 1) * 0.5f) * stepX + ((float)rng.NextDouble() - 0.5f) * 0.006f;
                float z = (row - (usedRows - 1) * 0.5f) * stepZ + ((float)rng.NextDouble() - 0.5f) * 0.006f;
                float yaw = ((float)rng.NextDouble() - 0.5f) * (lying ? 14f : 40f);
                float y = top + layer * layerH * s + (lying ? size.x * s * 0.5f : 0f);
                piece.SetParent(group, false);
                piece.localScale = Vector3.one * s;
                piece.localPosition = new Vector3(x, y, z);
                piece.localRotation = Quaternion.Euler(0f, yaw, 0f) * (lying ? Quaternion.AngleAxis(-90f, Vector3.forward) : Quaternion.identity);
            }
        }

        /// <summary>One model of the item, wrapped so its origin is the middle of its base (standing) or the middle of the model (lying). Size is reported in the model's own up-axis terms.</summary>
        private static Transform MakePiece(ItemDefinition def, out Vector3 size, out bool lying)
        {
            var holder = new GameObject(def.Id + " piece").transform;
            var model = BackpackRig.LoadModel(def).transform;
            model.SetParent(holder, false);
            model.localScale = Vector3.one * Mathf.Max(0.05f, def.ModelScale);
            var rends = model.GetComponentsInChildren<Renderer>(true);
            foreach (var r in rends) BackpackRig.Skin(r);

            Bounds b = Measure(holder, rends);
            lying = b.size.y >= 0.22f;
            if (lying && b.size.x > b.size.z) { model.localRotation = Quaternion.Euler(0f, 90f, 0f); b = Measure(holder, rends); }   // thin side up
            model.localPosition = lying ? -b.center : new Vector3(-b.center.x, -b.min.y, -b.center.z);
            size = b.size;
            return holder;
        }

        private static Bounds Measure(Transform holder, Renderer[] rends)
        {
            Bounds bb = default; bool any = false;
            foreach (var r in rends)
            {
                var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = holder.InverseTransformPoint(r.transform.TransformPoint(c));
                    if (!any) { bb = new Bounds(p, Vector3.zero); any = true; } else bb.Encapsulate(p);
                }
            }
            return any ? bb : new Bounds(Vector3.zero, Vector3.one * 0.05f);
        }

        // ------------------------------------------------------------------ looking and using

        private void FindTarget(Camera cam)
        {
            _hasTarget = false;
            var ray = new Ray(cam.transform.position, cam.transform.forward);
            var plane = new Plane(_root.transform.up, _root.transform.position + _root.transform.up * (BlanketMesh.Thickness + 0.02f));
            if (!plane.Raycast(ray, out float d) || d > 3.5f) return;
            Vector3 local = _root.transform.InverseTransformPoint(ray.GetPoint(d));
            if (BlanketLayout.CellAt(new Vector2(local.x, local.z), out var spot) && _piles.ContainsKey(spot)) { _target = spot; _hasTarget = true; }
        }

        private void UseTarget()
        {
            var stats = SurvivalStats.Instance;
            if (stats == null || !_piles.TryGetValue(_target, out var pile)) return;
            var def = pile.Def;
            if (!def.IsUsable) { Say("Nothing to do with that here."); return; }
            if (!Backpack.Remove(def.Id)) return;
            stats.Apply(def);
            Say(def.UseMessage);
        }

        private void Say(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            EventBus<HintRequested>.Raise(new HintRequested(text, 3f));
            _messageUntil = Time.unscaledTime + 1.2f;
        }

        // ------------------------------------------------------------------ text

        private void BuildUi()
        {
            _canvasGo = new GameObject("Blanket Text", typeof(Canvas));
            var canvas = _canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 39;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _name = SurvivalUi.Label(_canvasGo.transform, font, string.Empty, 26, FontStyle.Bold, Color.white, 0, 0, 800, 140, TextAnchor.UpperCenter);
            _help = SurvivalUi.Label(_canvasGo.transform, font, string.Empty, 18, FontStyle.Normal, new Color(1f, 1f, 1f, 0.7f), 0, 0, 1000, 30, TextAnchor.UpperCenter);
        }

        private void UpdateLabels()
        {
            if (!_out || _name == null) return;
            float w = Screen.width, h = Screen.height;
            string text = string.Empty;
            if (Time.unscaledTime >= _messageUntil)
            {
                if (_hasTarget && _piles.TryGetValue(_target, out var p))
                {
                    var def = p.Def;
                    text = def.DisplayName + (p.Count > 1 ? "  x" + p.Count : string.Empty);
                    if (def.MaxStack > 1) text += "  (spot holds " + def.MaxStack + ")";
                    if (!string.IsNullOrEmpty(def.Description)) text += "\n" + def.Description;
                    if (def.IsUsable) text += "\nE  " + def.UseVerb.ToLowerInvariant();
                }
                else if (_piles.Count == 0) text = "You are carrying nothing.";
            }
            _name.text = text;
            SurvivalUi.Place((RectTransform)_name.transform, (w - 800f) * 0.5f, h * 0.7f, 800f, 140f);
            _help.text = "Space  pick up the blanket";
            SurvivalUi.Place((RectTransform)_help.transform, (w - 1000f) * 0.5f, h * 0.93f, 1000f, 30f);
        }
    }
}
