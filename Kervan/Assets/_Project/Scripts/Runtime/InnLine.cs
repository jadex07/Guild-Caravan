using Game.Simulation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Runtime
{
    /// <summary>
    /// The inn's quest line as people at the inn door, in <see cref="InnQueue"/> order: merchants wait in arrival
    /// order (ring queue) and a royal envoy walks past them to the front (min-heap). Taking a quest sends the front one
    /// off to the caravan and the rest step up. Lives from the Boot scene on and dresses the Inn scene when it loads.
    /// </summary>
    public sealed class InnLine : MonoBehaviour
    {
        public GameObject merchant, envoy;
        public RuntimeAnimatorController march;
        public float spacing = 1.3f, speed = 2.2f;

        private const int MaxShown = 5;

        private sealed class Person
        {
            public Quest quest;
            public Transform body;
            public Animator anim;
            public bool leaving;
            public float left;
        }

        public static InnLine Instance { get; private set; }

        private Person[] people = new Person[0];
        private Quest[] seen;           // quests that already stood in the line once
        private Vector3 door, along, front;
        private bool atInn;

        /// <summary>Who stands in the line, front first, for tests.</summary>
        public string Order
        {
            get
            {
                string s = "";
                for (int i = 0; i < people.Length; i++)
                    if (!people[i].leaving)
                        s += (s.Length > 0 ? " > " : "") + people[i].quest.Title;
                return s;
            }
        }

        /// <summary>True once everyone stands in their place.</summary>
        public bool Settled { get; private set; }

        private void Awake()
        {
            if (Instance != null)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                SceneManager.sceneLoaded -= OnSceneLoaded;
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            people = new Person[0];
            atInn = scene.name == SceneNames.Inn && FindDoor();
            if (!atInn)
                return;
            // Those already seen are in place; newcomers since the last visit walk in from the back.
            bool first = seen == null;
            Sync(first);
        }

        /// <summary>The spot in front of the inn's door, and the way the line runs from it (along the front wall).</summary>
        private bool FindDoor()
        {
            GameObject inn = GameObject.Find("Inn_Main");
            if (inn == null)
                return false;
            Renderer[] rs = inn.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0)
                return false;
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs)
                b.Encapsulate(r.bounds);
            front = -inn.transform.forward; // the builder puts the door on the local -Z wall
            along = inn.transform.right;
            float depth = Mathf.Abs(front.x) * b.extents.x + Mathf.Abs(front.z) * b.extents.z;
            door = new Vector3(b.center.x, 0f, b.center.z) + front * (depth + 2.6f);
            return true;
        }

        private Vector3 Slot(int i)
        {
            Vector3 p = door + along * (i * spacing);
            Terrain t = Terrain.activeTerrain;
            if (t != null)
                p.y = t.SampleHeight(p) + t.transform.position.y;
            return p;
        }

        private void Update()
        {
            if (!atInn || GameState.Instance == null)
                return;
            Sync(false);
            Settled = true;
            for (int i = 0; i < people.Length; i++)
                Settled &= Step(people[i], i);
        }

        /// <summary>
        /// Matches the people to the quests in the line: a taken quest's person leaves, a new quest's person appears
        /// at the back; everyone gets the slot of their quest. <paramref name="place"/> puts newcomers straight in place.
        /// </summary>
        private void Sync(bool place)
        {
            InnQueue inn = GameState.Instance.Inn;
            int n = Mathf.Min(inn.Count, MaxShown);
            bool same = true;
            int standing = 0;
            for (int i = 0; i < people.Length; i++)
                if (!people[i].leaving)
                {
                    same &= standing < n && people[i].quest == inn[standing];
                    standing++;
                }
            if (same && standing == n)
                return;

            var next = new Person[0];
            for (int i = 0; i < people.Length; i++)
                if (people[i].leaving || !InLine(people[i].quest, inn, n))
                {
                    people[i].leaving = true;
                    next = Append(next, people[i]);
                }
            for (int k = 0; k < n; k++)
            {
                Quest q = inn[k];
                Person p = Find(q);
                if (p == null)
                {
                    bool known = place || Seen(q);
                    Vector3 at = known ? Slot(k) : Slot(n) + along * spacing;
                    GameObject prefab = q.Vip ? envoy : merchant;
                    Transform body = Instantiate(prefab, at, Quaternion.LookRotation(-along)).transform;
                    p = new Person { quest = q, body = body, anim = body.GetComponentInChildren<Animator>() };
                    if (p.anim != null)
                    {
                        p.anim.runtimeAnimatorController = march;
                        p.anim.applyRootMotion = false;
                    }
                    if (!Seen(q))
                        seen = Append(seen ?? new Quest[0], q);
                }
                next = Append(next, p); // k-th standing one: after the leaving ones and the k before it
            }
            people = next;
        }

        /// <summary>Walks a person towards their slot (or away from the inn when leaving). Returns true when in place.</summary>
        private bool Step(Person p, int index)
        {
            if (p.body == null)
                return true;
            Vector3 target;
            if (p.leaving)
            {
                p.left += Time.deltaTime;
                target = door + front * 12f;
                if (p.left > 6f)
                {
                    Destroy(p.body.gameObject);
                    p.body = null;
                    return true;
                }
            }
            else
            {
                target = Slot(Standing(index));
                // An envoy passing the line walks beside it, not through it.
                if (p.quest.Vip && Vector3.Distance(p.body.position, target) > spacing * 0.6f)
                    target += front * 1.1f;
            }
            Vector3 to = target - p.body.position;
            to.y = 0f;
            bool moving = to.magnitude > 0.05f;
            if (moving)
            {
                p.body.position = Vector3.MoveTowards(p.body.position, target, speed * Time.deltaTime);
                p.body.rotation = Quaternion.Slerp(p.body.rotation, Quaternion.LookRotation(to), 10f * Time.deltaTime);
            }
            else
            {
                Vector3 face = Standing(index) == 0 ? -front : -along; // the front one faces the door, the rest the back ahead
                p.body.rotation = Quaternion.Slerp(p.body.rotation, Quaternion.LookRotation(face), 6f * Time.deltaTime);
            }
            if (p.anim != null)
                p.anim.SetBool("Moving", moving);
            return !moving && !p.leaving;
        }

        /// <summary>Place in the line of the person at <paramref name="index"/>, skipping those who are leaving.</summary>
        private int Standing(int index)
        {
            int s = 0;
            for (int i = 0; i < index; i++)
                if (!people[i].leaving)
                    s++;
            return s;
        }

        private static bool InLine(Quest q, InnQueue inn, int n)
        {
            for (int i = 0; i < n; i++)
                if (inn[i] == q)
                    return true;
            return false;
        }

        private Person Find(Quest q)
        {
            for (int i = 0; i < people.Length; i++)
                if (!people[i].leaving && people[i].quest == q)
                    return people[i];
            return null;
        }

        private bool Seen(Quest q)
        {
            for (int i = 0; seen != null && i < seen.Length; i++)
                if (seen[i] == q)
                    return true;
            return false;
        }

        private static T[] Append<T>(T[] a, T item)
        {
            var r = new T[a.Length + 1];
            System.Array.Copy(a, r, a.Length);
            r[a.Length] = item;
            return r;
        }
    }
}
