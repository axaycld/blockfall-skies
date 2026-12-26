using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>Blocky landing gear: doors swing open, the legs come down, and everything folds away again after takeoff.</summary>
    public class LandingGear : MonoBehaviour
    {
        private class Leg { public Transform Pivot; public Vector3 Home, Fold; public float Lift; public Transform[] Doors; }
        private readonly System.Collections.Generic.List<Leg> _legs = new(); private Transform _root; private bool _cargo, _parked, _player, _down, _set; private float _t; private Vector3 _last;

        /// <summary>Adds gear under a model. Root is what flies; parked aircraft keep their gear down for good.</summary>
        public static LandingGear Fit(Transform root, Transform model, bool cargo, Livery livery, bool player = false, bool parked = false)
        {
            var go = new GameObject("LandingGear"); go.transform.SetParent(root, false); go.transform.SetParent(model, true); var g = go.AddComponent<LandingGear>(); g._root = root; g._cargo = cargo; g._player = player; g._parked = parked;
            if (cargo) { g.AddLeg(livery, new(0f, -1.5f, 10f), 1.05f, .5f, .28f, new[] { 0f }, new Vector3(-88f, 0f, 0f), 0f); foreach (float s in new[] { -1f, 1f }) g.AddLeg(livery, new(s * 2.4f, -1.6f, .7f), .8f, .68f, 0f, new[] { -.8f, .8f }, Vector3.zero, .95f); }
            else { g.AddLeg(livery, new(0f, -.5f, 4.6f), 1.12f, .33f, 0f, new[] { 0f }, new Vector3(-88f, 0f, 0f), 0f); foreach (float s in new[] { -1f, 1f }) g.AddLeg(livery, new(s * 1.5f, -.5f, -1.6f), 1.12f, .33f, 0f, new[] { 0f }, new Vector3(0f, 0f, -s * 88f), 0f); }
            g._skin = null; g.Pose(parked ? 1f : 0f); return g;
        }

        /// <summary>Gives a scenery aircraft its gear, and if it is on the ground stands it on its wheels at the right height.</summary>
        public static void Dress(GameObject craft, string model, Livery livery)
        {
            bool cargo = model == "Freighter"; if (!cargo && model != "Squadron_Fighter" || craft.transform.childCount == 0) return; Transform t = craft.transform; float floor = World.Surface(t.position), agl = t.position.y - floor; bool parked = floor > 1f && agl < 4f;
            if (parked) t.position = new Vector3(t.position.x, floor + (cargo ? 3.1f : 1.95f), t.position.z); Fit(t, t.GetChild(0), cargo, livery, false, parked);
        }

        private void AddLeg(Livery livery, Vector3 at, float length, float wheel, float twin, float[] axles, Vector3 fold, float lift)
        {
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx"); Transform Box(Transform to, string mat, Vector3 p, Vector3 size) => Models.AddMesh(to, "Gear", cube, Models.Mat(mat, livery), p, size, true).transform;
            var pivot = new GameObject("Leg").transform; pivot.SetParent(transform, false); pivot.localPosition = at; float w = wheel * .75f, r = wheel; Box(pivot, "Metal", Vector3.down * length * .5f, new(.22f, length, .22f)); if (axles.Length > 1) Box(pivot, "Metal", Vector3.down * length, new(.2f, .2f, axles[^1] - axles[0]));
            foreach (float z in axles) foreach (float x in twin > 0f ? new[] { -twin, twin } : new[] { 0f })
            {
                // A wheel out of three blocks: tall, long and a square between them
                Vector3 c = new(x, -length, z); float thick = twin > 0f ? .26f : w; Box(pivot, "Rubber", c, new(thick, r * 2f, r * .9f)); Box(pivot, "Rubber", c, new(thick, r * .9f, r * 2f)); Box(pivot, "Rubber", c, new(thick * .98f, r * 1.5f, r * 1.5f)); Box(pivot, "Metal", c, new(thick * 1.12f, r * .6f, r * .6f));
            }
            float wide = _cargo ? .5f : .36f, longDoor = axles.Length > 1 ? 2.8f : length + .2f, back = fold.x != 0f ? length * .5f : 0f; var doors = new Transform[2];
            for (int i = 0; i < 2; i++) { float s = i * 2 - 1; var hinge = new GameObject("Door").transform; hinge.SetParent(transform, false); hinge.localPosition = at + new Vector3(s * wide, Belly(at + Vector3.forward * back) - at.y, back); Box(hinge, "Paint", new(-s * wide * .5f, 0f, 0f), new(wide, .08f, longDoor)); doors[i] = hinge; }
            _legs.Add(new Leg { Pivot = pivot, Home = at, Fold = fold, Lift = lift, Doors = doors });
        }

        private Vector3[] _skin;
        /// <summary>Height of the lowest skin under a point, so the doors sit on the outside of the hull.</summary>
        private float Belly(Vector3 p)
        {
            if (_skin == null) { var l = new System.Collections.Generic.List<Vector3>(); foreach (var m in transform.parent.GetComponentsInChildren<MeshFilter>()) if (!m.transform.IsChildOf(transform) && m.sharedMesh != null && m.sharedMesh.isReadable && m.name != "Flame") foreach (var v in m.sharedMesh.vertices) l.Add(transform.InverseTransformPoint(m.transform.TransformPoint(v))); _skin = l.ToArray(); }
            float low = p.y; foreach (var v in _skin) if (v.y < low && v.y > p.y - 1f && Mathf.Abs(v.x - p.x) < .45f && Mathf.Abs(v.z - p.z) < .6f) low = v.y; return low - .05f;
        }

        /// <summary>0 is folded away, 1 is locked down. Doors move first on the way out and last on the way in.</summary>
        private void Pose(float t)
        {
            _t = t; float door = Mathf.SmoothStep(0f, 1f, t / .35f), leg = Mathf.SmoothStep(0f, 1f, (t - .25f) / .75f);
            foreach (var l in _legs)
            {
                l.Pivot.gameObject.SetActive(leg > .01f); l.Pivot.localRotation = Quaternion.Euler(l.Fold * (1f - leg)); l.Pivot.localPosition = l.Home + Vector3.up * (l.Lift * (1f - leg)); l.Pivot.localScale = Vector3.one * Mathf.Lerp(.7f, 1f, leg * 4f);
                for (int i = 0; i < 2; i++) { l.Doors[i].gameObject.SetActive(t > .001f); l.Doors[i].localRotation = Quaternion.Euler(0f, 0f, (i == 0 ? -1f : 1f) * -96f * door); }
            }
        }

        /// <summary>Down on the runway and on a slow approach to it, up as soon as the aircraft climbs away.</summary>
        private bool Wanted(Vector3 p, float speed)
        {
            float agl = p.y - World.Surface(p); if (World.OnRunway(p) && agl < (_cargo ? 3.1f : 1.95f) + .5f) return true; Vector3 f = _root.forward; if (f.y > .04f || agl > 140f || speed > (_cargo ? 130f : 172f) && agl > 18f) return false;
            f.y = 0f; f.Normalize(); for (float k = 0f; k <= 900f; k += 150f) if (World.OnRunway(p + f * k)) return true; return false;
        }

        private void Update()
        {
            if (_parked || _root == null) return; float dt = Time.deltaTime; if (dt <= 0f) return; Vector3 p = _root.position; float moved = (p - _last).magnitude; bool jumped = !_set || moved > 60f; _last = p; bool want = Wanted(p, jumped ? 0f : moved / dt);
            if (jumped) { _set = true; _down = want; Pose(want ? 1f : 0f); return; }
            if (want != _down) { _down = want; if (_player) Sfx.Ui(Sfx.Clip.Whoosh, .3f, .6f); }
            float to = _down ? 1f : 0f; if (_t == to) return; Pose(Mathf.MoveTowards(_t, to, dt / (_cargo ? 2.4f : 1.6f))); if (_t == to && _player) Sfx.Ui(Sfx.Clip.Hit, .22f, .55f);
        }
    }
}
