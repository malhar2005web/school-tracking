using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SchoolTrack.Application.Common.Interfaces;
using SchoolTrack.Application.Features.Boarding;
using SchoolTrack.Domain.Constants;
using SchoolTrack.Domain.Entities;
using SchoolTrack.Domain.Interfaces;
using SchoolTrack.Shared.DTOs.Routes;

namespace SchoolTrack.Application.Features.Routes;

public sealed record GenerateMultiBusOptimizationCommand(
    Guid SchoolId,
    Guid AdminUserId,
    string Shift = "Morning",
    bool AllowCrossBusTransfer = true,
    bool EnforceStrictCapacity = true,
    string ObjectiveMode = "MinTimeBalanced",
    int MaxRouteDurationMinutes = 90,
    bool UseLiveParentPickupLocations = true);

public sealed class GenerateMultiBusOptimizationCommandHandler
{
    private readonly IApplicationDbContext _context;
    private readonly IRoadMatrixService _roadMatrix;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly FleetRoutingSolver _solver = new();

    public GenerateMultiBusOptimizationCommandHandler(
        IApplicationDbContext context,
        IRoadMatrixService roadMatrix,
        IDateTimeProvider dateTimeProvider)
    {
        _context = context;
        _roadMatrix = roadMatrix;
        _dateTimeProvider = dateTimeProvider;
    }

    public async Task<OptimizedFleetProposalDto> HandleAsync(
        GenerateMultiBusOptimizationCommand command,
        CancellationToken cancellationToken = default)
    {
        var utcNow = _dateTimeProvider.UtcNow;

        var school = await _context.Schools.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == command.SchoolId, cancellationToken)
            ?? throw new KeyNotFoundException("School tenant not found.");

        var schoolLat = school.Latitude ?? 18.5204m;
        var schoolLng = school.Longitude ?? 73.8567m;

        var buses = await _context.Buses
            .IgnoreQueryFilters()
            .Include(b => b.PrimaryRoute)
            .Where(b => b.SchoolId == command.SchoolId && b.IsActive)
            .OrderBy(b => b.BusNumber)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        if (buses.Count == 0)
            throw new InvalidOperationException("No active buses found for route optimization.");

        var students = await _context.Students
            .IgnoreQueryFilters()
            .Include(s => s.PrimaryParent)
            .Include(s => s.ParentLinks).ThenInclude(pl => pl.Parent)
            .Where(s => s.SchoolId == command.SchoolId && s.IsActive && s.Status == "Active")
            .OrderBy(s => s.AdmissionNumber)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var stopLookup = await _context.RouteStops
            .IgnoreQueryFilters()
            .Where(rs => rs.SchoolId == command.SchoolId)
            .AsNoTracking()
            .ToDictionaryAsync(rs => rs.Id, cancellationToken);

        var driverMap = await BoardingSupportHelpers.ResolveBusDriversMapAsync(_context, command.SchoolId, cancellationToken);

        // Cluster students sharing a home/stop coordinate (~11m precision) so siblings ride & count together
        var clusters = new Dictionary<string, StopCluster>();
        var busStopClusterIndices = Enumerable.Range(0, buses.Count).Select(_ => new HashSet<int>()).ToArray();
        var clusterList = new List<StopCluster>();
        foreach (var student in students)
        {
            var parent = student.PrimaryParent ?? student.ParentLinks.FirstOrDefault()?.Parent;
            decimal lat;
            decimal lng;
            string stopName;
            string source;
            Guid? existingStopId = student.AssignedStopId;

            if (command.UseLiveParentPickupLocations && parent?.PickupLatitude.HasValue == true && parent?.PickupLongitude.HasValue == true)
            {
                lat = parent.PickupLatitude.Value;
                lng = parent.PickupLongitude.Value;
                stopName = !string.IsNullOrWhiteSpace(parent.PickupLocationLabel)
                    ? parent.PickupLocationLabel!
                    : (existingStopId.HasValue && stopLookup.TryGetValue(existingStopId.Value, out var sObj)
                        ? sObj.StopName
                        : $"{parent.FullName} Pickup");
                source = "ParentGPS";
            }
            else if (existingStopId.HasValue && stopLookup.TryGetValue(existingStopId.Value, out var stopObj))
            {
                lat = stopObj.Latitude;
                lng = stopObj.Longitude;
                stopName = stopObj.StopName;
                source = "RouteStop";
            }
            else
            {
                // Skip unlocated students cleanly instead of guessing bogus points
                continue;
            }

            var currentBusIdx = student.BusId.HasValue
                ? buses.FindIndex(b => b.Id == student.BusId.Value)
                : -1;
            var lockBusBucket = !command.AllowCrossBusTransfer && currentBusIdx >= 0
                ? currentBusIdx.ToString()
                : "SHARED";

            var clusterKey = $"{Math.Round(lat, 4)}:{Math.Round(lng, 4)}:{lockBusBucket}";
            if (!clusters.TryGetValue(clusterKey, out var cluster))
            {
                cluster = new StopCluster(existingStopId, stopName, lat, lng, source, currentBusIdx, new List<Student>(), clusterList.Count + 1);
                clusters[clusterKey] = cluster;
                clusterList.Add(cluster);
            }
            if (currentBusIdx >= 0 && currentBusIdx < buses.Count)
            {
                busStopClusterIndices[currentBusIdx].Add(cluster.MatrixNodeIdx);
            }
            cluster.Students.Add(student);
        }

        // Node 0 = School Depot, Nodes 1..K = StopClusters
        var matrixPoints = new List<GeoPointDto>(1 + clusterList.Count) { new(schoolLat, schoolLng) };
        matrixPoints.AddRange(clusterList.Select(c => new GeoPointDto(c.Lat, c.Lng)));

        var matrix = await _roadMatrix.ComputeMatrixAsync(matrixPoints, cancellationToken);

        // Compute Baseline distance & travel time from ACTUAL current per-bus student assignments
        var (baselineKm, baselineMins) = ComputeBaselineMetrics(buses, clusterList, busStopClusterIndices, stopLookup, matrix);

        var vehicleSpecs = buses.Select(b => new FleetRoutingSolver.VehicleSpec(b.Id, b.Capacity)).ToList();
        var stopNodeSpecs = clusterList.Select((c, idx) =>
            new FleetRoutingSolver.StopNodeSpec(
                NodeIndex: idx + 1,
                StudentDemand: c.Students.Count,
                LockedVehicleIndex: c.OriginalBusIdx >= 0 ? c.OriginalBusIdx : null)).ToList();

        var assignments = _solver.SolveMultiBusCvrp(
            matrix.DurationSecondsMatrix,
            matrix.DistanceMetersMatrix,
            stopNodeSpecs,
            vehicleSpecs,
            command.ObjectiveMode,
            command.AllowCrossBusTransfer,
            command.EnforceStrictCapacity,
            command.MaxRouteDurationMinutes);

        var totalFleetDurationSeconds = Math.Max(1.0, assignments.Sum(a => (double)a.TotalDurationSeconds));
        var busPlans = new List<OptimizedBusRoutePlanDto>(buses.Count);
        var studentTransfers = new List<StudentBusTransferDiffDto>();
        bool anyOsrmPath = matrix.UsedOsrm;

        foreach (var bus in buses)
        {
            var assign = assignments.First(a => a.BusId == bus.Id);
            var orderedStops = new List<OptimizedStopVisitDto>(assign.OrderedNodeIndices.Count);
            var pathPoints = new List<GeoPointDto> { new(schoolLat, schoolLng) };

            double cumulativeMins = 0;
            double cumulativeKm = 0;
            int prevNode = 0;
            int busStudentCount = 0;

            for (int i = 0; i < assign.OrderedNodeIndices.Count; i++)
            {
                int nodeIdx = assign.OrderedNodeIndices[i];
                var cluster = clusterList[nodeIdx - 1];

                cumulativeMins += matrix.DurationSecondsMatrix[prevNode, nodeIdx] / 60.0;
                cumulativeKm += matrix.DistanceMetersMatrix[prevNode, nodeIdx] / 1000.0;
                busStudentCount += cluster.Students.Count;

                orderedStops.Add(new OptimizedStopVisitDto(
                    StopId: cluster.ExistingStopId,
                    StopName: cluster.StopName,
                    SequenceOrder: i + 1,
                    Latitude: cluster.Lat,
                    Longitude: cluster.Lng,
                    EtaMinutesFromStart: Math.Round(cumulativeMins, 1),
                    CumulativeDistanceKm: Math.Round(cumulativeKm, 2),
                    StudentCount: cluster.Students.Count,
                    StudentNames: cluster.Students.Select(s => s.FullName).ToList(),
                    StopSource: cluster.Source,
                    IsCurrentStop: i == 0,
                    StudentIds: cluster.Students.Select(s => s.Id).ToList()));

                foreach (var st in cluster.Students)
                {
                    var fromBus = st.BusId.HasValue
                        ? buses.FirstOrDefault(b => b.Id == st.BusId.Value)?.BusNumber ?? "Unassigned"
                        : "Unassigned";
                    studentTransfers.Add(new StudentBusTransferDiffDto(
                        StudentId: st.Id,
                        AdmissionNumber: st.AdmissionNumber,
                        StudentName: st.FullName,
                        StopName: cluster.StopName,
                        FromBusNumber: fromBus,
                        ToBusNumber: bus.BusNumber,
                        IsChanged: !string.Equals(fromBus, bus.BusNumber, StringComparison.OrdinalIgnoreCase)));
                }

                pathPoints.Add(new GeoPointDto(cluster.Lat, cluster.Lng));
                prevNode = nodeIdx;
            }

            pathPoints.Add(new GeoPointDto(schoolLat, schoolLng));
            var roadPath = orderedStops.Count > 0
                ? await _roadMatrix.GetRouteGeometryAsync(pathPoints, cancellationToken)
                : new RoadPathResult(0, 0, pathPoints, UsedOsrm: false);
            if (roadPath.UsedOsrm) anyOsrmPath = true;

            var drv = driverMap.TryGetValue(bus.Id, out var c)
                ? c
                : new BoardingSupportHelpers.BusDriverContact(Guid.Empty, "Assigned Driver", string.Empty);

            var durationMins = roadPath.TotalDurationMinutes > 0
                ? roadPath.TotalDurationMinutes
                : Math.Round(assign.TotalDurationSeconds / 60.0, 1);
            var distanceKm = roadPath.TotalDistanceKm > 0
                ? roadPath.TotalDistanceKm
                : Math.Round(assign.TotalDistanceMeters / 1000.0, 2);

            busPlans.Add(new OptimizedBusRoutePlanDto(
                BusId: bus.Id,
                BusNumber: bus.BusNumber,
                RegistrationNumber: bus.RegistrationNumber,
                RouteId: bus.RouteId ?? Guid.Empty,
                RouteName: bus.PrimaryRoute?.Name ?? $"{bus.BusNumber} Route",
                DriverName: drv.DriverName,
                DriverPhone: drv.DriverPhone,
                Capacity: bus.Capacity,
                AssignedStudentCount: busStudentCount,
                TotalDistanceKm: distanceKm,
                TotalDurationMinutes: durationMins,
                WorkloadSharePercent: Math.Round(assign.TotalDurationSeconds * 100.0 / totalFleetDurationSeconds, 1),
                PolylinePoints: roadPath.PolylinePoints,
                Stops: orderedStops));
        }

        var optKm = Math.Round(busPlans.Sum(p => p.TotalDistanceKm), 2);
        var optMins = Math.Round(busPlans.Sum(p => p.TotalDurationMinutes), 1);

        var proposalId = Guid.CreateVersion7();
        var dto = new OptimizedFleetProposalDto(
            ProposalId: proposalId,
            Status: "PendingApproval",
            Shift: command.Shift,
            ObjectiveMode: command.ObjectiveMode,
            AllowCrossBusTransfer: command.AllowCrossBusTransfer,
            EnforceStrictCapacity: command.EnforceStrictCapacity,
            RoutingEngine: anyOsrmPath ? "OSRM Road Matrix + Google OR-Tools CVRP" : "Google OR-Tools CVRP (Haversine Road Matrix)",
            SchoolName: school.Name,
            SchoolLatitude: schoolLat,
            SchoolLongitude: schoolLng,
            BaselineFleetDistanceKm: baselineKm,
            BaselineFleetDurationMinutes: baselineMins,
            OptimizedFleetDistanceKm: optKm,
            OptimizedFleetDurationMinutes: optMins,
            TimeSavedMinutes: Math.Round(baselineMins - optMins, 1),
            DistanceSavedKm: Math.Round(baselineKm - optKm, 2),
            CreatedAtUtc: utcNow,
            ApprovedAtUtc: null,
            BusPlans: busPlans,
            StudentTransfers: studentTransfers.OrderByDescending(t => t.IsChanged).ThenBy(t => t.StudentName).ToList());

        _context.RouteOptimizationProposals.Add(new RouteOptimizationProposal
        {
            Id = proposalId,
            SchoolId = command.SchoolId,
            Shift = command.Shift,
            ObjectiveMode = command.ObjectiveMode,
            AllowCrossBusTransfer = command.AllowCrossBusTransfer,
            EnforceStrictCapacity = command.EnforceStrictCapacity,
            Status = "PendingApproval",
            ProposalJson = JsonSerializer.Serialize(dto),
            TotalFleetDurationMinutes = optMins,
            TotalFleetDistanceKm = optKm,
            TransfersCount = studentTransfers.Count(t => t.IsChanged),
            CreatedByUserId = command.AdminUserId
        });

        await _context.SaveChangesAsync(cancellationToken);
        return dto;
    }

    private static (double TotalKm, double TotalMins) ComputeBaselineMetrics(
        List<Bus> buses,
        List<StopCluster> clusters,
        HashSet<int>[] busStopClusterIndices,
        Dictionary<Guid, RouteStop> stopLookup,
        RoadMatrixResult matrix)
    {
        double totalMeters = 0;
        double totalSeconds = 0;

        for (int b = 0; b < buses.Count; b++)
        {
            var busStopIndices = busStopClusterIndices[b]
                .Select(nodeIdx => (Cluster: clusters[nodeIdx - 1], NodeIdx: nodeIdx))
                .OrderBy(x => x.Cluster.ExistingStopId.HasValue && stopLookup.TryGetValue(x.Cluster.ExistingStopId.Value, out var rs)
                    ? rs.SequenceOrder
                    : int.MaxValue)
                .Select(x => x.NodeIdx)
                .ToList();

            if (busStopIndices.Count == 0) continue;

            int prev = 0;
            foreach (var node in busStopIndices)
            {
                totalMeters += matrix.DistanceMetersMatrix[prev, node];
                totalSeconds += matrix.DurationSecondsMatrix[prev, node];
                prev = node;
            }
            totalMeters += matrix.DistanceMetersMatrix[prev, 0];
            totalSeconds += matrix.DurationSecondsMatrix[prev, 0];
        }

        return (Math.Round(totalMeters / 1000.0, 2), Math.Round(totalSeconds / 60.0, 1));
    }

    private sealed record StopCluster(
        Guid? ExistingStopId,
        string StopName,
        decimal Lat,
        decimal Lng,
        string Source,
        int OriginalBusIdx,
        List<Student> Students,
        int MatrixNodeIdx);
}

public sealed record ApproveRouteOptimizationCommand(
    Guid SchoolId,
    Guid ProposalId,
    Guid AdminUserId);

public sealed class ApproveRouteOptimizationCommandHandler
{
    private readonly IApplicationDbContext _context;
    private readonly IDateTimeProvider _dateTimeProvider;

    public ApproveRouteOptimizationCommandHandler(IApplicationDbContext context, IDateTimeProvider dateTimeProvider)
    {
        _context = context;
        _dateTimeProvider = dateTimeProvider;
    }

    public async Task<OptimizedFleetProposalDto> HandleAsync(
        ApproveRouteOptimizationCommand command,
        CancellationToken cancellationToken = default)
    {
        var utcNow = _dateTimeProvider.UtcNow;

        var proposalEntity = await _context.RouteOptimizationProposals
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.Id == command.ProposalId && p.SchoolId == command.SchoolId, cancellationToken)
            ?? throw new KeyNotFoundException("Optimization proposal not found.");

        var proposal = JsonSerializer.Deserialize<OptimizedFleetProposalDto>(proposalEntity.ProposalJson)
            ?? throw new InvalidOperationException("Stored optimization proposal payload is invalid.");

        var existingApproved = await _context.RouteOptimizationProposals
            .IgnoreQueryFilters()
            .Where(p => p.SchoolId == command.SchoolId && p.Status == "ApprovedAndLocked" && p.Id != proposalEntity.Id)
            .ToListAsync(cancellationToken);

        foreach (var old in existingApproved)
        {
            old.Status = "Superseded";
            old.UpdatedAt = utcNow;
        }

        var buses = await _context.Buses
            .IgnoreQueryFilters()
            .Where(b => b.SchoolId == command.SchoolId && b.IsActive)
            .ToDictionaryAsync(b => b.Id, cancellationToken);

        var students = await _context.Students
            .IgnoreQueryFilters()
            .Include(s => s.PrimaryParent)
            .Where(s => s.SchoolId == command.SchoolId && s.IsActive)
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        var existingRouteStops = await _context.RouteStops
            .IgnoreQueryFilters()
            .Where(rs => rs.SchoolId == command.SchoolId)
            .ToListAsync(cancellationToken);

        // Build lookup of transfers for mapping student -> assigned stop & bus
        var studentTargetBus = new Dictionary<Guid, Guid>();
        var studentTargetRoute = new Dictionary<Guid, Guid>();
        var studentTargetStop = new Dictionary<Guid, Guid>();

        foreach (var busPlan in proposal.BusPlans)
        {
            if (!buses.TryGetValue(busPlan.BusId, out var bus))
                continue;

            var routeId = bus.RouteId ?? busPlan.RouteId;
            if (routeId == Guid.Empty)
                continue;

            // Remove old stops on this route ONLY if not referenced, OR safely reuse/update existing route stops & deactivate extras
            var routeStopsForRoute = existingRouteStops
                .Where(rs => rs.RouteId == routeId)
                .OrderBy(rs => rs.SequenceOrder)
                .ToList();

            // Temporarily shift sequence order to avoid unique constraint collision on (route_id, sequence_order)
            int tempOffset = 1000;
            foreach (var rs in routeStopsForRoute)
            {
                rs.SequenceOrder += tempOffset;
            }
            await _context.SaveChangesAsync(cancellationToken);

            var stopIndexToEntity = new Dictionary<int, RouteStop>();
            for (int i = 0; i < busPlan.Stops.Count; i++)
            {
                var stopDto = busPlan.Stops[i];
                RouteStop? stopEntity = stopDto.StopId.HasValue
                    ? existingRouteStops.FirstOrDefault(rs => rs.Id == stopDto.StopId.Value && rs.RouteId == routeId)
                    : null;

                if (stopEntity == null && i < routeStopsForRoute.Count)
                {
                    stopEntity = routeStopsForRoute[i];
                }

                if (stopEntity == null)
                {
                    stopEntity = new RouteStop
                    {
                        Id = Guid.CreateVersion7(),
                        SchoolId = command.SchoolId,
                        RouteId = routeId,
                        GeofenceRadiusMeters = 80
                    };
                    _context.RouteStops.Add(stopEntity);
                }

                stopEntity.StopName = stopDto.StopName;
                stopEntity.SequenceOrder = stopDto.SequenceOrder;
                stopEntity.Latitude = stopDto.Latitude;
                stopEntity.Longitude = stopDto.Longitude;
                stopEntity.ScheduledOffsetMinutes = Math.Max(0, (int)Math.Round(stopDto.EtaMinutesFromStart));
                stopEntity.UpdatedAt = utcNow;

                stopIndexToEntity[stopDto.SequenceOrder] = stopEntity;

                var stopStudentIds = stopDto.StudentIds ?? Array.Empty<Guid>();
                if (stopStudentIds.Count > 0)
                {
                    foreach (var sid in stopStudentIds)
                    {
                        studentTargetBus[sid] = bus.Id;
                        studentTargetRoute[sid] = routeId;
                        studentTargetStop[sid] = stopEntity.Id;
                    }
                }
                else
                {
                    foreach (var studentName in stopDto.StudentNames)
                    {
                        foreach (var st in students.Values.Where(s => s.FullName == studentName))
                        {
                            studentTargetBus[st.Id] = bus.Id;
                            studentTargetRoute[st.Id] = routeId;
                            studentTargetStop[st.Id] = stopEntity.Id;
                        }
                    }
                }
            }

            // Ensure School Final Gate stop sits at sequence N+1 if not already present, or keep surplus trailing stops numbered cleanly
            int nextSeq = busPlan.Stops.Count + 1;
            foreach (var leftover in routeStopsForRoute.Where(rs => rs.SequenceOrder >= 1000))
            {
                leftover.SequenceOrder = nextSeq++;
                leftover.UpdatedAt = utcNow;
            }
        }

        // Persist student assignments & send parent alerts on bus change
        foreach (var diff in proposal.StudentTransfers)
        {
            if (!students.TryGetValue(diff.StudentId, out var st))
                continue;

            if (studentTargetBus.TryGetValue(st.Id, out var newBusId))
                st.BusId = newBusId;
            if (studentTargetRoute.TryGetValue(st.Id, out var newRouteId))
                st.AssignedRouteId = newRouteId;
            if (studentTargetStop.TryGetValue(st.Id, out var newStopId))
                st.AssignedStopId = newStopId;
            st.UpdatedAt = utcNow;

            if (diff.IsChanged && st.PrimaryParent != null && st.BusId.HasValue)
            {
                _context.ParentNotifications.Add(new ParentNotification
                {
                    Id = Guid.CreateVersion7(),
                    SchoolId = command.SchoolId,
                    ParentId = st.PrimaryParent.Id,
                    ParentUserId = st.PrimaryParent.UserId,
                    StudentId = st.Id,
                    BusId = st.BusId.Value,
                    Title = "Bus Route Optimized & Updated",
                    Message = $"{st.FullName} has been assigned to {diff.ToBusNumber} (previously {diff.FromBusNumber}) at stop '{diff.StopName}' by school admin.",
                    EventType = "ROUTE_LOCKED",
                    BusNumber = diff.ToBusNumber,
                    DeliveryChannel = "SignalR+InApp",
                    PushProviderStatus = "NotConfigured",
                    IsRead = false,
                    OccurredAt = utcNow
                });
            }
        }

        var lockedDto = proposal with
        {
            Status = "ApprovedAndLocked",
            ApprovedAtUtc = utcNow
        };

        proposalEntity.Status = "ApprovedAndLocked";
        proposalEntity.ApprovedAtUtc = utcNow;
        proposalEntity.ApprovedByUserId = command.AdminUserId;
        proposalEntity.UpdatedAt = utcNow;
        proposalEntity.ProposalJson = JsonSerializer.Serialize(lockedDto);

        await _context.SaveChangesAsync(cancellationToken);
        return lockedDto;
    }
}

public sealed record GetLatestRouteOptimizationQuery(Guid SchoolId);

public sealed class GetLatestRouteOptimizationQueryHandler
{
    private readonly IApplicationDbContext _context;

    public GetLatestRouteOptimizationQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<OptimizedFleetProposalDto?> HandleAsync(
        GetLatestRouteOptimizationQuery query,
        CancellationToken cancellationToken = default)
    {
        var entity = await _context.RouteOptimizationProposals
            .IgnoreQueryFilters()
            .Where(p => p.SchoolId == query.SchoolId)
            .OrderByDescending(p => p.CreatedAt)
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);

        if (entity == null)
            return null;

        return JsonSerializer.Deserialize<OptimizedFleetProposalDto>(entity.ProposalJson);
    }
}
