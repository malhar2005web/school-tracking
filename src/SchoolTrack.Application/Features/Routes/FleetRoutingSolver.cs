using Google.OrTools.ConstraintSolver;
using Duration = Google.Protobuf.WellKnownTypes.Duration;

namespace SchoolTrack.Application.Features.Routes;

/// <summary>
/// Wraps Google OR-Tools CVRP/TSP routing solver for multi-bus fleet optimization
/// (capacity, travel time, workload balancing, optional cross-bus reassignment)
/// and single-bus live mid-route re-sequencing.
/// </summary>
public sealed class FleetRoutingSolver
{
    public sealed record StopNodeSpec(
        int NodeIndex,
        int StudentDemand,
        int? LockedVehicleIndex);

    public sealed record VehicleSpec(
        Guid BusId,
        long Capacity);

    public sealed record VehicleRouteAssignment(
        Guid BusId,
        IReadOnlyList<int> OrderedNodeIndices,
        long TotalDurationSeconds,
        long TotalDistanceMeters);

    public IReadOnlyList<VehicleRouteAssignment> SolveMultiBusCvrp(
        long[,] durationSecondsMatrix,
        long[,] distanceMetersMatrix,
        IReadOnlyList<StopNodeSpec> stopNodes,
        IReadOnlyList<VehicleSpec> vehicles,
        string objectiveMode,
        bool allowCrossBusTransfer,
        bool enforceStrictCapacity,
        int maxRouteDurationMinutes)
    {
        if (vehicles.Count == 0)
            return Array.Empty<VehicleRouteAssignment>();

        if (stopNodes.Count == 0)
        {
            return vehicles.Select(v => new VehicleRouteAssignment(v.BusId, Array.Empty<int>(), 0, 0)).ToList();
        }

        int nodeCount = durationSecondsMatrix.GetLength(0);
        int vehicleCount = vehicles.Count;

        // Node 0 is always the School Depot (start & end for every bus)
        var manager = new RoutingIndexManager(nodeCount, vehicleCount, 0);
        var routing = new RoutingModel(manager);

        long[,] costMatrix = string.Equals(objectiveMode, "MinDistance", StringComparison.OrdinalIgnoreCase)
            ? distanceMetersMatrix
            : durationSecondsMatrix;

        int costCallbackIdx = routing.RegisterTransitCallback((long fromIndex, long toIndex) =>
        {
            int fromNode = manager.IndexToNode(fromIndex);
            int toNode = manager.IndexToNode(toIndex);
            return costMatrix[fromNode, toNode];
        });
        routing.SetArcCostEvaluatorOfAllVehicles(costCallbackIdx);

        // Duration transit callback for MaxRouteDuration & Workload Balancing
        int timeCallbackIdx = routing.RegisterTransitCallback((long fromIndex, long toIndex) =>
        {
            int fromNode = manager.IndexToNode(fromIndex);
            int toNode = manager.IndexToNode(toIndex);
            return durationSecondsMatrix[fromNode, toNode];
        });

        long maxHorizonSeconds = Math.Max(3600L, maxRouteDurationMinutes * 60L);
        // Ensure horizon covers at least worst-case single roundtrip so infeasible tight bounds don't drop stops
        long worstSingleLeg = 0;
        for (int i = 1; i < nodeCount; i++)
        {
            worstSingleLeg = Math.Max(worstSingleLeg, durationSecondsMatrix[0, i] + durationSecondsMatrix[i, 0]);
        }
        maxHorizonSeconds = Math.Max(maxHorizonSeconds, worstSingleLeg + 1800L);

        routing.AddDimension(timeCallbackIdx, 0, maxHorizonSeconds, true, "Time");
        var timeDimension = routing.GetMutableDimension("Time");
        if (string.Equals(objectiveMode, "MinTimeBalanced", StringComparison.OrdinalIgnoreCase) && vehicleCount > 1)
        {
            // Keep total fleet travel time primary while breaking ties toward balanced bus durations
            timeDimension.SetGlobalSpanCostCoefficient(2);
        }

        // Strict bus seat capacity dimension
        var demands = new long[nodeCount];
        foreach (var sn in stopNodes)
        {
            if (sn.NodeIndex > 0 && sn.NodeIndex < nodeCount)
            {
                demands[sn.NodeIndex] = Math.Max(1, sn.StudentDemand);
            }
        }

        int demandCallbackIdx = routing.RegisterUnaryTransitCallback((long fromIndex) =>
        {
            int fromNode = manager.IndexToNode(fromIndex);
            return demands[fromNode];
        });

        long totalDemand = demands.Sum();
        long[] capacities = vehicles
            .Select(v => enforceStrictCapacity ? Math.Max(1L, v.Capacity) : Math.Max(totalDemand, v.Capacity))
            .ToArray();

        routing.AddDimensionWithVehicleCapacity(demandCallbackIdx, 0, capacities, true, "Capacity");

        // Respect locked bus assignments when cross-bus transfer is disabled
        if (!allowCrossBusTransfer)
        {
            foreach (var sn in stopNodes)
            {
                if (sn.LockedVehicleIndex.HasValue && sn.LockedVehicleIndex.Value >= 0 && sn.LockedVehicleIndex.Value < vehicleCount)
                {
                    long routingIndex = manager.NodeToIndex(sn.NodeIndex);
                    routing.VehicleVar(routingIndex).SetValues(new long[] { sn.LockedVehicleIndex.Value });
                }
            }
        }

        var searchParameters = operations_research_constraint_solver.DefaultRoutingSearchParameters();
        searchParameters.FirstSolutionStrategy = FirstSolutionStrategy.Types.Value.PathCheapestArc;
        searchParameters.LocalSearchMetaheuristic = LocalSearchMetaheuristic.Types.Value.GuidedLocalSearch;
        searchParameters.TimeLimit = new Duration { Seconds = 2 };

        var solution = routing.SolveWithParameters(searchParameters);
        if (solution == null)
        {
            // Fallback with relaxed horizon if strict duration/capacity produced no solution
            return BuildFallbackMultiBus(durationSecondsMatrix, distanceMetersMatrix, stopNodes, vehicles, allowCrossBusTransfer);
        }

        var results = new List<VehicleRouteAssignment>(vehicleCount);
        for (int v = 0; v < vehicleCount; v++)
        {
            var ordered = new List<int>();
            long dur = 0;
            long dist = 0;

            long index = routing.Start(v);
            while (!routing.IsEnd(index))
            {
                long nextIndex = solution.Value(routing.NextVar(index));
                int fromNode = manager.IndexToNode(index);
                int toNode = manager.IndexToNode(nextIndex);

                dur += durationSecondsMatrix[fromNode, toNode];
                dist += distanceMetersMatrix[fromNode, toNode];

                if (toNode > 0)
                {
                    ordered.Add(toNode);
                }

                index = nextIndex;
            }

            results.Add(new VehicleRouteAssignment(vehicles[v].BusId, ordered, dur, dist));
        }

        return results;
    }

    /// <summary>
    /// Solves single-bus live navigation path: Node 0 (Driver Current GPS) -> Nodes 2..N-1 (Remaining Stops) -> Node 1 (School).
    /// </summary>
    public (IReadOnlyList<int> OrderedStopNodeIndices, long TotalDurationSeconds, long TotalDistanceMeters) SolveSingleBusOpenTsp(
        long[,] durationSecondsMatrix,
        long[,] distanceMetersMatrix)
    {
        int nodeCount = durationSecondsMatrix.GetLength(0);
        if (nodeCount <= 2)
            return (Array.Empty<int>(), nodeCount == 2 ? durationSecondsMatrix[0, 1] : 0, nodeCount == 2 ? distanceMetersMatrix[0, 1] : 0);

        var manager = new RoutingIndexManager(nodeCount, 1, new[] { 0 }, new[] { 1 });
        var routing = new RoutingModel(manager);

        int timeCallbackIdx = routing.RegisterTransitCallback((long fromIndex, long toIndex) =>
        {
            int fromNode = manager.IndexToNode(fromIndex);
            int toNode = manager.IndexToNode(toIndex);
            return durationSecondsMatrix[fromNode, toNode];
        });
        routing.SetArcCostEvaluatorOfAllVehicles(timeCallbackIdx);

        var searchParameters = operations_research_constraint_solver.DefaultRoutingSearchParameters();
        searchParameters.FirstSolutionStrategy = FirstSolutionStrategy.Types.Value.PathCheapestArc;
        searchParameters.LocalSearchMetaheuristic = LocalSearchMetaheuristic.Types.Value.GuidedLocalSearch;
        searchParameters.TimeLimit = new Duration { Seconds = 1 };

        var solution = routing.SolveWithParameters(searchParameters);
        var ordered = new List<int>();
        long totalDur = 0;
        long totalDist = 0;

        if (solution != null)
        {
            long index = routing.Start(0);
            while (!routing.IsEnd(index))
            {
                long nextIndex = solution.Value(routing.NextVar(index));
                int fromNode = manager.IndexToNode(index);
                int toNode = manager.IndexToNode(nextIndex);
                totalDur += durationSecondsMatrix[fromNode, toNode];
                totalDist += distanceMetersMatrix[fromNode, toNode];
                if (toNode >= 2)
                {
                    ordered.Add(toNode);
                }
                index = nextIndex;
            }
            return (ordered, totalDur, totalDist);
        }

        // Greedy fallback if OR-Tools returns null
        var remaining = Enumerable.Range(2, nodeCount - 2).ToHashSet();
        int current = 0;
        while (remaining.Count > 0)
        {
            int best = remaining.OrderBy(n => durationSecondsMatrix[current, n]).First();
            totalDur += durationSecondsMatrix[current, best];
            totalDist += distanceMetersMatrix[current, best];
            ordered.Add(best);
            remaining.Remove(best);
            current = best;
        }
        totalDur += durationSecondsMatrix[current, 1];
        totalDist += distanceMetersMatrix[current, 1];
        return (ordered, totalDur, totalDist);
    }

    private static IReadOnlyList<VehicleRouteAssignment> BuildFallbackMultiBus(
        long[,] durationSecondsMatrix,
        long[,] distanceMetersMatrix,
        IReadOnlyList<StopNodeSpec> stopNodes,
        IReadOnlyList<VehicleSpec> vehicles,
        bool allowCrossBusTransfer)
    {
        var buckets = Enumerable.Range(0, vehicles.Count).Select(_ => new List<int>()).ToList();
        var loads = new long[vehicles.Count];

        foreach (var sn in stopNodes)
        {
            int targetV = 0;
            if (!allowCrossBusTransfer && sn.LockedVehicleIndex.HasValue && sn.LockedVehicleIndex.Value >= 0 && sn.LockedVehicleIndex.Value < vehicles.Count)
            {
                targetV = sn.LockedVehicleIndex.Value;
            }
            else
            {
                targetV = Enumerable.Range(0, vehicles.Count)
                    .OrderBy(v => loads[v] + sn.StudentDemand > vehicles[v].Capacity ? 1 : 0)
                    .ThenBy(v => loads[v])
                    .First();
            }

            buckets[targetV].Add(sn.NodeIndex);
            loads[targetV] += sn.StudentDemand;
        }

        var results = new List<VehicleRouteAssignment>(vehicles.Count);
        for (int v = 0; v < vehicles.Count; v++)
        {
            var ordered = new List<int>();
            var remaining = buckets[v].ToHashSet();
            int curr = 0;
            long dur = 0;
            long dist = 0;
            while (remaining.Count > 0)
            {
                int next = remaining.OrderBy(n => durationSecondsMatrix[curr, n]).First();
                dur += durationSecondsMatrix[curr, next];
                dist += distanceMetersMatrix[curr, next];
                ordered.Add(next);
                remaining.Remove(next);
                curr = next;
            }
            dur += durationSecondsMatrix[curr, 0];
            dist += distanceMetersMatrix[curr, 0];
            results.Add(new VehicleRouteAssignment(vehicles[v].BusId, ordered, dur, dist));
        }
        return results;
    }
}
