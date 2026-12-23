using Game.Collections;
using UnityEngine;

namespace Game.Runtime
{
    /// <summary>
    /// The caravan as you see it on the map: the party in its marching order (<see cref="GameState.Formation"/>),
    /// then one goblin-drawn wagon per cargo wagon left. The members sit on a <see cref="DoublyLinkedList{T}"/>:
    /// each one keeps its distance behind its <c>Prev</c> along the road the head has driven. That road is kept on a
    /// <see cref="RingBufferDeque{T}"/>, newest point first; when it is full the oldest point drops off the far end.
    /// A wagon lost to an ambush is split off the end of the list and stays behind on the road.
    /// </summary>
    public sealed class CaravanTrain : MonoBehaviour
    {
        public CaravanMover head;
        public EncounterData party;
        public GameObject wagon, puller;
        public RuntimeAnimatorController march;
        public float unitScale = 1.4f, wagonScale = 1.4f, gap = 1.2f;

        private const float TrailStep = 0.3f;

        private sealed class Member
        {
            public string name;
            public UnitData unit; // null for a wagon
            public Transform body;
            public float length;
            public bool isWagon;
            public Animator[] anims;
        }

        private readonly DoublyLinkedList<Member> line = new DoublyLinkedList<Member>();
        private readonly RingBufferDeque<Vector3> trail = new RingBufferDeque<Vector3>(512);
        private int wagons;
        private bool moving;

        /// <summary>The marching order, front first, for tests.</summary>
        public string Order
        {
            get
            {
                string s = "";
                for (ListNode<Member> n = line.First; n != null; n = n.Next)
                    s += (s.Length > 0 ? " > " : "") + n.Value.name;
                return s;
            }
        }

        public int Wagons => wagons;

        private void Start()
        {
            GameState state = GameState.Instance;
            UnitData[] units = party.PartyWith(state.Hired);
            int count = units.Length;
            bool ordered = state.Formation != null && state.Formation.Length == count;
            for (int k = 0; k < count; k++)
            {
                UnitData unit = units[ordered ? state.Formation[k] : k];
                Transform body = Instantiate(unit.prefab, transform).transform;
                body.localScale *= unitScale;
                Add(unit.displayName, body, 0.9f * unitScale, unit);
            }
            for (int w = 0; w < state.Cargo; w++)
                Add("Vagon", MakeWagon(), 0f, null);
            SetMoving(false, true);
            if (trail.Count == 0)
                Seed(-head.transform.forward);
        }

        /// <summary>Lays the road behind the head out straight along <paramref name="back"/>, e.g. after a scene load.</summary>
        public void Seed(Vector3 back)
        {
            back.y = 0f;
            back = back.sqrMagnitude > 1e-4f ? back.normalized : Vector3.back;
            trail.Clear();
            Vector3 at = head.transform.position;
            for (int i = 1; i < trail.Capacity; i++)
                trail.PushBack(at + back * (i * TrailStep));
        }

        private void LateUpdate()
        {
            Vector3 at = head.transform.position;
            if (trail.Count == 0 || (at - trail[0]).sqrMagnitude > 30f * 30f)
                Seed(-head.transform.forward); // teleported
            else if ((at - trail[0]).sqrMagnitude >= TrailStep * TrailStep)
                trail.PushFront(at);

            while (wagons > Mathf.Max(0, GameState.Instance.Cargo) && line.Last != null && line.Last.Value.isWagon)
                if (!Drop())
                    break;
            SetMoving(head.IsMoving && !head.Paused, false);

            // Walk the list: every member stands its own half length, a gap and its Prev's half length behind the Prev.
            float d = 0f;
            for (ListNode<Member> node = line.First; node != null; node = node.Next)
            {
                if (node.Prev != null)
                    d += node.Prev.Value.length * 0.5f + gap + node.Value.length * 0.5f;
                Vector3 p = Along(d), ahead = Along(d - 1f) - Along(d + 1f);
                node.Value.body.position = p;
                if (ahead.sqrMagnitude > 1e-4f)
                    node.Value.body.rotation = Quaternion.LookRotation(new Vector3(ahead.x, 0f, ahead.z));
            }
        }

        /// <summary>The point <paramref name="d"/> metres back along the driven road (ahead of the head for d &lt; 0).</summary>
        private Vector3 Along(float d)
        {
            Vector3 from = head.transform.position;
            if (d <= 0f)
                return from + head.transform.forward * -d;
            for (int i = 0; i < trail.Count; i++)
            {
                Vector3 to = trail[i];
                float seg = Vector3.Distance(from, to);
                if (seg >= d)
                    return Vector3.Lerp(from, to, d / Mathf.Max(seg, 1e-4f));
                d -= seg;
                from = to;
            }
            Vector3 dir = trail.Count > 1 ? (trail[trail.Count - 1] - trail[trail.Count - 2]).normalized : -head.transform.forward;
            return from + dir * d;
        }

        /// <summary>A soldier leaves the caravan: his node is taken out of the list and those behind him close up. O(n).</summary>
        public void Leave(UnitData unit)
        {
            for (ListNode<Member> n = line.Last; n != null; n = n.Prev)
            {
                if (n.Value.unit != unit)
                    continue;
                line.Remove(n);
                Destroy(n.Value.body.gameObject);
                return;
            }
        }

        private void Add(string name, Transform body, float length, UnitData unit)
        {
            bool isWagon = unit == null;
            var m = new Member { name = name, unit = unit, body = body, isWagon = isWagon, anims = body.GetComponentsInChildren<Animator>() };
            m.length = isWagon ? Length(body) : length;
            foreach (Animator a in m.anims)
            {
                a.runtimeAnimatorController = march;
                a.applyRootMotion = false;
            }
            line.AddLast(m);
            if (isWagon)
                wagons++;
        }

        /// <summary>A wagon with two goblins in harness in front of it, facing +Z. Built at the origin, so world = local.</summary>
        private Transform MakeWagon()
        {
            Transform root = new GameObject("Wagon").transform;
            Transform cart = Instantiate(wagon, root).transform;
            cart.localRotation = wagon.transform.localRotation;
            cart.localScale = wagon.transform.localScale * wagonScale;
            Bounds b = Bounds(cart);
            cart.localPosition = new Vector3(-b.center.x, 0f, -b.center.z - b.extents.z * 0.15f);
            for (int side = -1; side <= 1; side += 2)
            {
                Transform g = Instantiate(puller, root).transform;
                g.localScale *= unitScale;
                g.localPosition = new Vector3(side * 0.55f * unitScale, 0f, b.extents.z * 0.85f + 0.6f * unitScale);
            }
            root.SetParent(transform, true);
            return root;
        }

        private static float Length(Transform t) => Bounds(t).size.z;

        private static Bounds Bounds(Transform t)
        {
            Renderer[] rs = t.GetComponentsInChildren<Renderer>();
            Bounds b = new Bounds(t.position, Vector3.zero);
            for (int i = 0; i < rs.Length; i++)
                if (i == 0) b = rs[i].bounds; else b.Encapsulate(rs[i].bounds);
            return b;
        }

        /// <summary>Splits the last wagon off the list; it stops and is left on the road.</summary>
        private bool Drop()
        {
            if (line.Last.Prev == null)
                return false;
            DoublyLinkedList<Member> lost = line.SplitAfter(line.Last.Prev);
            wagons--;
            for (ListNode<Member> n = lost.First; n != null; n = n.Next)
                foreach (Animator a in n.Value.anims)
                    a.SetBool("Moving", false);
            return true;
        }

        private void SetMoving(bool on, bool force)
        {
            if (on == moving && !force)
                return;
            moving = on;
            for (ListNode<Member> n = line.First; n != null; n = n.Next)
                foreach (Animator a in n.Value.anims)
                    a.SetBool("Moving", on);
        }
    }
}
