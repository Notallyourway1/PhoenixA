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
}
