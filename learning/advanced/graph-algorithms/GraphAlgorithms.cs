using System;
using System.Collections.Generic;
using System.Linq;

public class Graph
{
    private Dictionary<int, List<(int vertex, int weight)>> adjacencyList = new Dictionary<int, List<(int, int)>>();
    private bool isDirected;

    public Graph(bool isDirected = false) => this.isDirected = isDirected;

    public void AddEdge(int from, int to, int weight = 1)
    {
        if (!adjacencyList.ContainsKey(from)) adjacencyList[from] = new List<(int, int)>();
        if (!adjacencyList.ContainsKey(to)) adjacencyList[to] = new List<(int, int)>();
        adjacencyList[from].Add((to, weight));
        if (!isDirected) adjacencyList[to].Add((from, weight));
    }

    // Dijkstra's Algorithm
    public Dictionary<int, int> Dijkstra(int start)
    {
        var distances = adjacencyList.Keys.ToDictionary(v => v, v => int.MaxValue);
        distances[start] = 0;
        var pq = new SortedSet<(int distance, int vertex)> { (0, start) };
        var visited = new HashSet<int>();

        while (pq.Count > 0)
        {
            var (currentDist, current) = pq.Min;
            pq.Remove(pq.Min);
            if (visited.Contains(current)) continue;
            visited.Add(current);

            foreach (var (neighbor, weight) in adjacencyList[current])
            {
                int newDist = currentDist + weight;
                if (newDist < distances[neighbor])
                {
                    distances[neighbor] = newDist;
                    pq.Add((newDist, neighbor));
                }
            }
        }
        return distances;
    }

    // BFS
    public List<int> BFS(int start)
    {
        var visited = new HashSet<int>();
        var result = new List<int>();
        var queue = new Queue<int>();
        queue.Enqueue(start);
        visited.Add(start);

        while (queue.Count > 0)
        {
            int current = queue.Dequeue();
            result.Add(current);
            foreach (var (neighbor, _) in adjacencyList[current])
            {
                if (!visited.Contains(neighbor))
                {
                    visited.Add(neighbor);
                    queue.Enqueue(neighbor);
                }
            }
        }
        return result;
    }

    // DFS
    public List<int> DFS(int start)
    {
        var visited = new HashSet<int>();
        var result = new List<int>();
        DFSHelper(start, visited, result);
        return result;
    }

    private void DFSHelper(int vertex, HashSet<int> visited, List<int> result)
    {
        visited.Add(vertex);
        result.Add(vertex);
        foreach (var (neighbor, _) in adjacencyList[vertex])
        {
            if (!visited.Contains(neighbor)) DFSHelper(neighbor, visited, result);
        }
    }

    // Topological Sort
    public List<int> TopologicalSort()
    {
        var inDegree = adjacencyList.Keys.ToDictionary(v => v, v => 0);
        foreach (var vertex in adjacencyList.Keys)
            foreach (var (neighbor, _) in adjacencyList[vertex])
                inDegree[neighbor]++;

        var queue = new Queue<int>(inDegree.Where(kvp => kvp.Value == 0).Select(kvp => kvp.Key));
        var result = new List<int>();

        while (queue.Count > 0)
        {
            int current = queue.Dequeue();
            result.Add(current);
            foreach (var (neighbor, _) in adjacencyList[current])
            {
                inDegree[neighbor]--;
                if (inDegree[neighbor] == 0) queue.Enqueue(neighbor);
            }
        }

        if (result.Count != adjacencyList.Count)
            throw new InvalidOperationException("Graph has a cycle");
        return result;
    }

    // Cycle Detection
    public bool HasCycle()
    {
        var visited = new HashSet<int>();
        var recStack = new HashSet<int>();
        foreach (var vertex in adjacencyList.Keys)
        {
            if (!visited.Contains(vertex) && HasCycleHelper(vertex, visited, recStack))
                return true;
        }
        return false;
    }

    private bool HasCycleHelper(int vertex, HashSet<int> visited, HashSet<int> recStack)
    {
        visited.Add(vertex);
        recStack.Add(vertex);
        foreach (var (neighbor, _) in adjacencyList[vertex])
        {
            if (!visited.Contains(neighbor))
            {
                if (HasCycleHelper(neighbor, visited, recStack)) return true;
            }
            else if (recStack.Contains(neighbor)) return true;
        }
        recStack.Remove(vertex);
        return false;
    }
}

class Program
{
    static void Main()
    {
        Console.WriteLine("=== Graph Algorithms ===\n");
        
        Graph g = new Graph(directed: true);
        g.AddEdge(0, 1, 4);
        g.AddEdge(0, 2, 1);
        g.AddEdge(2, 1, 2);
        g.AddEdge(1, 3, 1);
        
        Console.WriteLine("--- Dijkstra from 0 ---");
        var distances = g.Dijkstra(0);
        foreach (var kvp in distances.OrderBy(x => x.Key))
            Console.WriteLine($"To {kvp.Key}: {kvp.Value}");
        
        Console.WriteLine("\n--- BFS from 0 ---");
        Console.WriteLine(string.Join(" -> ", g.BFS(0)));
        
        Console.WriteLine("\n--- DFS from 0 ---");
        Console.WriteLine(string.Join(" -> ", g.DFS(0)));
    }
}

/*
COMPILE & RUN:
--------------
csc GraphAlgorithms.cs
./GraphAlgorithms.exe
*/
