using System;
using System.Collections.Generic;

namespace PhoenixSky
{
    // One step of a road: fly into Enter, come out at Exit.
    public struct Hop
    {
        public string Enter, Exit;
    }

    // Which gates to take from one body to another. A ship can fly freely about a region: Kerbol's own system, the system
    // of a star of the nucleus, or a planet of the black hole with its moons. Between regions there are only the
    // wormholes. No game types here, so the tests read the pack's own map.
    public sealed class RouteMap
    {
        public const string Hole = "PhoenixA", Home = "Sun";

        readonly Dictionary<string, string> parents = new Dictionary<string, string>();
        readonly SortedDictionary<string, string> gates = new SortedDictionary<string, string>(StringComparer.Ordinal);

        public void AddBody(string name, string parent) { parents[name] = parent; }
        public void AddGate(string gate, string partner) { gates[gate] = partner; }

        // The body that stands for the region this one is in. null: no body of that name.
        public string Region(string body)
        {
            if (body == null || !parents.ContainsKey(body)) return null;
            for (int depth = 0; depth < 8; depth++)
            {
                if (body == Hole) return Hole;
                string parent;
                if (!parents.TryGetValue(body, out parent) || parent == null || parent == body || parent == Hole) return body;
                if (parent == Home) return Home;
                body = parent;
            }
            return body;
        }

        // Will the game keep "aim" as the target of a craft whose body is "at"? It drops the world the craft goes round,
        // and every world that one goes round in turn, the moment they are set.
        public bool CanTarget(string at, string aim)
        {
            for (int depth = 0; at != null && depth < 8; depth++)
            {
                if (at == aim) return false;
                string parent;
                if (!parents.TryGetValue(at, out parent) || parent == at) return true;
                at = parent;
            }
            return true;
        }

        // The shortest road, gate by gate: empty if you can simply fly there, null if no road leads there.
        public List<Hop> Route(string from, string to)
        {
            string start = Region(from), goal = Region(to);
            if (start == null || goal == null) return null;
            if (start == goal) return new List<Hop>();
            Dictionary<string, Hop> came = new Dictionary<string, Hop>();       // region -> the hop that first reached it
            Queue<string> open = new Queue<string>();
            open.Enqueue(start);
            while (open.Count > 0)
            {
                string here = open.Dequeue();
                foreach (KeyValuePair<string, string> gate in gates)
                {
                    if (Region(gate.Key) != here) continue;
                    string there = Region(gate.Value);
                    if (there == null || there == start || came.ContainsKey(there)) continue;
                    came[there] = new Hop { Enter = gate.Key, Exit = gate.Value };
                    if (there == goal)
                    {
                        List<Hop> road = new List<Hop>();
                        for (string at = goal; at != start; at = Region(came[at].Enter)) road.Add(came[at]);
                        road.Reverse();
                        return road;
                    }
                    open.Enqueue(there);
                }
            }
            return null;
        }
    }

    // No career contract may send a craft to a wormhole gate: a gate has no ground, and whatever passes within its band is
    // thrown through, so a contract to land, mine, survey or build at one could never be done. GateContracts leaves the gates
    // out in two ways. The game's own searches for worlds take a condition (Without) or make a list (TakeOut): no kind of
    // contract the game has comes to its worlds in another way. And should a list with a gate in it reach the game's pick by
    // weight all the same, from another mod's contract say, a world of weight 0 is never picked while another will do. The
    // game builds the weights afresh from the save as each scene opens, and changes a world's weight when a contract that
    // names it is taken up, turned down or runs out: the gates go back to 0 after each.
    public static class GateWeights
    {
        // the gates the PHOENIX_GATE nodes name that this game has, each once
        public static HashSet<string> Present(IEnumerable<string> named, Func<string, bool> inGame)
        {
            HashSet<string> found = new HashSet<string>(StringComparer.Ordinal);
            if (named == null) return found;
            foreach (string name in named)
                if (!string.IsNullOrEmpty(name) && !found.Contains(name) && inGame(name)) found.Add(name);
            return found;
        }

        // The game asks for worlds with a condition, or with none (null: every world): the same question, but for the gates.
        public static Func<T, bool> Without<T>(Func<T, bool> asked, Func<T, string> name, ICollection<string> gates)
        {
            if (gates == null || gates.Count == 0) return asked;
            return delegate(T world) { return !IsGate(name(world), gates) && (asked == null || asked(world)); };
        }

        // takes the gates out of a list of worlds: how many
        public static int TakeOut<T>(List<T> worlds, Func<T, string> name, ICollection<string> gates)
        {
            if (worlds == null || gates == null) return 0;
            return worlds.RemoveAll(delegate(T world) { return IsGate(name(world), gates); });
        }

        // Whether every one of these worlds has been reached, the gates not counted.
        public static bool AllReached<T>(IEnumerable<T> worlds, Func<T, string> name, ICollection<string> gates, Func<T, bool> reached)
        {
            if (worlds == null) return false;
            foreach (T world in worlds)
                if (!(gates != null && IsGate(name(world), gates)) && !reached(world)) return false;
            return true;
        }

        static bool IsGate(string name, ICollection<string> gates) { return name != null && gates.Contains(name); }

        // After the game has built its weights: every gate at 0. How many were set: none while there are no weights.
        public static int Zero(IDictionary<string, int> weights, ICollection<string> gates)
        {
            if (weights == null || gates == null) return 0;
            foreach (string gate in gates) weights[gate] = 0;
            return gates.Count;
        }

        // After the game has changed the weight of "changed": true if that is a gate, now back at 0.
        public static bool Keep(IDictionary<string, int> weights, string changed, ICollection<string> gates)
        {
            if (weights == null || changed == null || gates == null || !gates.Contains(changed)) return false;
            weights[changed] = 0;
            return true;
        }
    }
}
