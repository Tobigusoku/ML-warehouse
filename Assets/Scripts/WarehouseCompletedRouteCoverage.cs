using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

// Evaluation-only counters. An episode contributes once per visited cell and
// phase, and only after the agent reaches the exit.
internal sealed class WarehouseCompletedRouteCoverage : IDisposable
{
    sealed class Episode
    {
        public readonly HashSet<int> Delivery = new HashSet<int>();
        public readonly HashSet<int> Return = new HashSet<int>();
    }

    sealed class Route
    {
        public readonly int[] Visits;
        public int Completed;

        public Route(int cells)
        {
            Visits = new int[cells];
        }

        public void Add(HashSet<int> visited)
        {
            Completed++;
            foreach (int cell in visited)
                Visits[cell]++;
        }
    }

    public static WarehouseCompletedRouteCoverage Current { get; private set; }

    readonly WarehousePheromone grid;
    readonly int width;
    readonly int depth;
    readonly Route[,] delivery;
    readonly Route[,] returning;
    readonly Dictionary<WarehouseRobotAgent, Episode> episodes = new Dictionary<WarehouseRobotAgent, Episode>();

    public WarehouseCompletedRouteCoverage(WarehousePheromone pheromone)
    {
        if (pheromone == null || Current != null)
            throw new InvalidOperationException("Route coverage needs one warehouse grid and one active evaluation trial.");
        grid = pheromone;
        (width, depth) = grid.GetRouteGridSize();
        if (width <= 0 || depth <= 0 || grid.ShelfCount == 0 || grid.EntranceCount == 0 || grid.ExitCount == 0)
            throw new InvalidOperationException("Route coverage requires initialized warehouse geometry.");
        delivery = Allocate(grid.EntranceCount, grid.ShelfCount, width * depth);
        returning = Allocate(grid.ShelfCount, grid.ExitCount, width * depth);
        Current = this;
    }

    static Route[,] Allocate(int fromCount, int toCount, int cells)
    {
        var routes = new Route[fromCount, toCount];
        for (int from = 0; from < fromCount; from++)
            for (int to = 0; to < toCount; to++)
                routes[from, to] = new Route(cells);
        return routes;
    }

    public void Forget(WarehouseRobotAgent agent) => episodes.Remove(agent);

    public void Visit(WarehouseRobotAgent agent, WarehousePheromone pheromone, bool delivering, Vector3 position)
    {
        if (pheromone != grid) return;
        int cell = grid.GetCellIndex(position);
        if (cell < 0) return;
        if (!episodes.TryGetValue(agent, out Episode episode))
        {
            episode = new Episode();
            episodes.Add(agent, episode);
        }
        (delivering ? episode.Delivery : episode.Return).Add(cell);
    }

    public void Complete(WarehouseRobotAgent agent, WarehousePheromone pheromone, int entrance, int shelf, int exit)
    {
        if (pheromone != grid) return;
        if (!episodes.TryGetValue(agent, out Episode episode) ||
            entrance < 0 || entrance >= delivery.GetLength(0) ||
            shelf < 0 || shelf >= delivery.GetLength(1) ||
            exit < 0 || exit >= returning.GetLength(1))
            throw new InvalidOperationException("A completed transport is missing its route or task assignment.");
        delivery[entrance, shelf].Add(episode.Delivery);
        returning[shelf, exit].Add(episode.Return);
        Forget(agent);
    }

    public void Save(string path, int completed)
    {
        var text = new StringBuilder("phase,from_id,to_id,completed_tasks,cell_x,cell_z,visits\n");
        if (AppendMaps(text, delivery, "delivery") != completed ||
            AppendMaps(text, returning, "return") != completed)
            throw new InvalidOperationException($"Route coverage does not account for all {completed} completed tasks.");
        File.WriteAllText(path, text.ToString());
    }

    int AppendMaps(StringBuilder text, Route[,] routes, string phase)
    {
        int total = 0;
        for (int from = 0; from < routes.GetLength(0); from++)
        for (int to = 0; to < routes.GetLength(1); to++)
        {
            Route route = routes[from, to];
            total += route.Completed;
            for (int x = 0; x < width; x++)
            for (int z = 0; z < depth; z++)
                text.Append(phase).Append(',').Append(from + 1).Append(',').Append(to + 1).Append(',')
                    .Append(route.Completed).Append(',').Append(x).Append(',').Append(z).Append(',')
                    .Append(route.Visits[x * depth + z]).Append('\n');
        }
        return total;
    }

    public void Dispose()
    {
        if (ReferenceEquals(Current, this))
            Current = null;
    }
}
