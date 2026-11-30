using System.Text.Json.Serialization;

namespace SchoolTrack.Shared.DTOs.Routes;

public class FleetTrackonDateFilterRequest
{
    [JsonPropertyName("startdate")]
    public string StartDate { get; set; } = "2026-01-01";

    [JsonPropertyName("enddate")]
    public string EndDate { get; set; } = "2030-12-31";
}

public class FleetTrackonResponse<T>
{
    [JsonPropertyName("trackerid")]
    public List<T> TrackerId { get; set; } = new();
}

public class FleetTrackonRouteItem
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("school_id")]
    public int SchoolId { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("code")]
    public string Code { get; set; } = string.Empty;

    [JsonPropertyName("direction_type")]
    public string DirectionType { get; set; } = "Up";

    [JsonPropertyName("is_active")]
    public bool IsActive { get; set; } = true;

    [JsonPropertyName("created_at")]
    public DateTime? CreatedAt { get; set; }

    [JsonPropertyName("updated_at")]
    public DateTime? UpdatedAt { get; set; }
}

public class FleetTrackonRouteStopItem
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("school_id")]
    public int SchoolId { get; set; }

    [JsonPropertyName("route_id")]
    public int RouteId { get; set; }

    [JsonPropertyName("stop_name")]
    public string StopName { get; set; } = string.Empty;

    [JsonPropertyName("sequence_order")]
    public int SequenceOrder { get; set; }

    [JsonPropertyName("latitude")]
    public string Latitude { get; set; } = "0.0";

    [JsonPropertyName("longitude")]
    public string Longitude { get; set; } = "0.0";

    [JsonPropertyName("scheduled_offset_minutes")]
    public int ScheduledOffsetMinutes { get; set; }

    [JsonPropertyName("geofence_radius_meters")]
    public int GeofenceRadiusMeters { get; set; } = 50;

    [JsonPropertyName("created_at")]
    public DateTime? CreatedAt { get; set; }

    [JsonPropertyName("updated_at")]
    public DateTime? UpdatedAt { get; set; }
}

public class FleetTrackonInsertRouteRequest
{
    [JsonPropertyName("school_id")]
    public int SchoolId { get; set; } = 4;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("code")]
    public string Code { get; set; } = string.Empty;

    [JsonPropertyName("direction_type")]
    public string DirectionType { get; set; } = "Up";

    [JsonPropertyName("is_active")]
    public bool IsActive { get; set; } = true;

    [JsonPropertyName("created_at")]
    public string CreatedAt { get; set; } = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fffZ");

    [JsonPropertyName("updated_at")]
    public string UpdatedAt { get; set; } = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fffZ");
}

public class FleetTrackonInsertRouteStopRequest
{
    [JsonPropertyName("school_id")]
    public int SchoolId { get; set; } = 4;

    [JsonPropertyName("route_id")]
    public int RouteId { get; set; }

    [JsonPropertyName("stop_name")]
    public string StopName { get; set; } = string.Empty;

    [JsonPropertyName("sequence_order")]
    public int SequenceOrder { get; set; } = 1;

    [JsonPropertyName("latitude")]
    public string Latitude { get; set; } = "0.0";

    [JsonPropertyName("longitude")]
    public string Longitude { get; set; } = "0.0";

    [JsonPropertyName("scheduled_offset_minutes")]
    public int ScheduledOffsetMinutes { get; set; } = 15;

    [JsonPropertyName("geofence_radius_meters")]
    public int GeofenceRadiusMeters { get; set; } = 50;

    [JsonPropertyName("created_at")]
    public string CreatedAt { get; set; } = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fffZ");

    [JsonPropertyName("updated_at")]
    public string UpdatedAt { get; set; } = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fffZ");
}

public class FleetTrackonStatusItem
{
    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;
}
