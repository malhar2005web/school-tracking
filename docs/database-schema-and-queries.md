# SchoolTrack — PostgreSQL Database Schema & Live SQL Queries

> **Database Engine:** PostgreSQL 16 (`schooltrack_db` on live server `173.249.59.181`)  
> **ORM & Migrations:** Entity Framework Core 10 (8 applied migrations in `"__EFMigrationsHistory"`)  
> **Total Tables:** **28 Application Tables** (+ `__EFMigrationsHistory` = **29 tables**)  
> **Full DDL Export:** See [`schooltrack-database-schema.sql`](./schooltrack-database-schema.sql) (full `pg_dump --schema-only` export)

This document shows **all PostgreSQL tables**, their **live row counts**, and the **exact relational SQL queries** backing every screen in the Parent, Driver, and Admin apps (no hardcoded mock data on the server).

---

## 1. Complete Table Directory & Live Row Counts

| Category | Table Name | Purpose | Live Rows |
|---|---|---|---:|
| **Tenant & Auth** | `schools` | School tenants, timezone (`Asia/Kolkata`), code & contact info | 1 |
| | `school_settings` | Duplicate scan window, GPS retention days, offline thresholds | 1 |
| | `users` | Authenticated accounts (`SchoolAdmin`, `Driver`, `Parent`, `PlatformAdmin`) | 8 |
| | `refresh_tokens` | Hashed JWT refresh tokens & revocation audit | 32 |
| | `audit_logs` | Immutable security & API action audit trail | 32 |
| **Families & Students** | `classes` | Grade & division catalog per academic year | 5 |
| | `parents` | Parent profiles, primary/alternate/emergency phones & address | 3 |
| | `students` | Enrolled students, assigned bus/route/stop, SHA-256 barcode hash & AES-256-GCM token | 5 |
| | `parent_students` | Many-to-many guardian link (`relationship`, `can_authorize_pickup`) | 5 |
| | `parent_notifications` | Persisted boarding, drop-off, arrival & stop-change alerts | 14 |
| **Fleet & Routes** | `drivers` | Driver profiles, license number, phone & availability | 2 |
| | `buses` | Bus vehicles (`bus_number`, `registration_number`, `capacity`, `driver_id`, `route_id`) | 2 |
| | `bus_assignments` | Active/historical driver-to-bus assignments (`is_current`) | 2 |
| | `routes` | Named bus routes (`MorningPickup` / `AfternoonDrop`) | 2 |
| | `route_stops` | Ordered route stops (`sequence_order`, `latitude`, `longitude`, geofence radius) | 6 |
| | `route_assignments` | Recurring bus + driver + route schedules by shift | 2 |
| **Trips & GPS** | `trips` | Daily shift trips (`trip_date`, `shift`, `status`: `Scheduled`/`Started`/`InTransit`/`Arrived`/`Completed`) | 4 |
| | `trip_stops` | Per-trip stop arrival/departure status & ETA | 6 |
| | `trip_status_history` | Immutable trip lifecycle transitions | 8 |
| | `gps_devices` | Vehicle GPS hardware registry (`device_code`, `imei`, `bus_id`) | 0 |
| | `latest_bus_locations` | Most recent GPS position, speed & heading per bus (1 row per active bus) | 0 |
| | `location_logs` | Historical GPS breadcrumb trail per trip & bus | 0 |
| **Boarding & Overrides** | `boarding_events` | Confirmed student boarding / drop-off scans with GPS & timestamp | 7 |
| | `scan_audit_logs` | Every scan attempt (`CONFIRMED`, `WRONG_BUS`, `DUPLICATE_BOARDING`, `UNKNOWN_TOKEN`) | 20 |
| | `student_stop_overrides` | Parent temporary stop/bus change overrides per date & shift | 0 |
| | `rfid_cards` | Optional physical RFID cards linked to students | 0 |
| | `rfid_devices` | Optional gate/bus RFID hardware readers | 0 |
| | `unknown_card_taps` | Unrecognized RFID card tap alerts | 0 |
| **Migrations** | `__EFMigrationsHistory` | EF Core schema version tracking | 8 |

---

## 2. Core SQL Queries Used by the Application

### Query 1 — Parent Info + Linked Children + Assigned Bus + Pickup Stop
*(Backs Parent Login, Child Switcher, and `GET /api/v1/parents/children/id-cards`)*

```sql
SELECT p.full_name AS parent_name,
       p.primary_phone AS parent_phone,
       ps.relationship,
       s.admission_number,
       s.first_name || ' ' || s.last_name AS student_name,
       c.grade || ' - ' || c.division AS class_section,
       b.bus_number,
       b.registration_number,
       rs.sequence_order AS stop_number,
       rs.stop_name,
       rs.latitude AS stop_lat,
       rs.longitude AS stop_lng
FROM parents p
JOIN parent_students ps ON ps.parent_id = p.id
JOIN students s ON s.id = ps.student_id
JOIN classes c ON c.id = s.class_id
LEFT JOIN buses b ON b.id = s.bus_id
LEFT JOIN route_stops rs ON rs.id = s.assigned_stop_id
WHERE s.is_active = TRUE
ORDER BY p.full_name, s.admission_number;
```

---

### Query 2 — Currently Active Route, Shift, Bus & Driver
*(Backs `GET /api/v1/trips/active` and `GET /api/v1/boarding/driver-roster`)*

```sql
SELECT t.id AS trip_id,
       b.bus_number,
       u_drv.full_name AS driver_name,
       d.phone AS driver_phone,
       r.code AS route_code,
       r.name AS route_name,
       t.trip_date,
       t.shift,
       t.status,
       COUNT(rs.id) AS total_stops
FROM trips t
JOIN buses b ON b.id = t.bus_id
JOIN drivers d ON d.id = t.driver_id
JOIN users u_drv ON u_drv.id = d.user_id
JOIN routes r ON r.id = t.route_id
LEFT JOIN route_stops rs ON rs.route_id = r.id
WHERE t.status IN ('Started', 'InTransit')
GROUP BY t.id, b.bus_number, u_drv.full_name, d.phone, r.code, r.name, t.trip_date, t.shift, t.status
ORDER BY t.created_at DESC;
```

---

### Query 3 — Bus Current GPS Location vs Student Pickup/Drop Stop Distance
*(Backs Live Bus Location `GET /api/v1/buses/{id}/location` and stop proximity calculation)*

```sql
SELECT b.bus_number,
       s.admission_number,
       s.first_name || ' ' || s.last_name AS student_name,
       rs.stop_name AS pickup_stop,
       rs.latitude AS stop_lat,
       rs.longitude AS stop_lng,
       lbl.latitude AS bus_current_lat,
       lbl.longitude AS bus_current_lng,
       lbl.speed_kmh,
       lbl.recorded_at AS last_gps_utc,
       CASE
           WHEN lbl.latitude IS NULL OR lbl.longitude IS NULL THEN NULL
           ELSE ROUND((6371 * acos(LEAST(1.0, GREATEST(-1.0,
               cos(radians(rs.latitude::double precision)) * cos(radians(lbl.latitude::double precision)) *
               cos(radians(lbl.longitude::double precision) - radians(rs.longitude::double precision)) +
               sin(radians(rs.latitude::double precision)) * sin(radians(lbl.latitude::double precision))
           ))))::numeric, 2)
       END AS distance_km
FROM students s
JOIN buses b ON b.id = s.bus_id
JOIN route_stops rs ON rs.id = s.assigned_stop_id
LEFT JOIN latest_bus_locations lbl ON lbl.bus_id = b.id
WHERE s.is_active = TRUE
ORDER BY s.admission_number;
```

---

### Query 4 — All School Bus Stops & Covering Drivers (Parent Stop-Change Options)
*(Backs `GET /api/v1/parents/stop-options`)*

```sql
SELECT b.id AS bus_id,
       b.bus_number,
       r.id AS route_id,
       r.name AS route_name,
       rs.id AS stop_id,
       rs.sequence_order AS stop_number,
       rs.stop_name,
       rs.latitude,
       rs.longitude,
       u.full_name AS driver_name,
       d.phone AS driver_phone
FROM buses b
JOIN routes r ON r.id = b.route_id
JOIN route_stops rs ON rs.route_id = r.id
LEFT JOIN bus_assignments ba ON ba.bus_id = b.id AND ba.is_current = TRUE
LEFT JOIN drivers d ON d.id = COALESCE(ba.driver_id, b.driver_id)
LEFT JOIN users u ON u.id = d.user_id
WHERE b.is_active = TRUE AND r.is_active = TRUE
ORDER BY b.bus_number, rs.sequence_order;
```

---

### Query 5 — Parent Stop-Change Override Insert & Previous-Override Deactivation
*(Backs `POST /api/v1/parents/children/{studentId}/change-stop`)*

```sql
-- 1. Deactivate any older override for the same student + date + shift
UPDATE student_stop_overrides
SET is_active = FALSE, updated_at = NOW()
WHERE student_id = :student_id
  AND service_date = :service_date
  AND shift = :shift
  AND is_active = TRUE;

-- 2. Insert new override (same bus or cross-bus transfer) with stop coordinate snapshot
INSERT INTO student_stop_overrides (
    id, school_id, student_id, requested_by_parent_id, shift, service_date,
    original_bus_id, original_stop_id, target_bus_id, target_route_id, target_stop_id,
    stop_name_snapshot, stop_sequence_snapshot, stop_latitude_snapshot, stop_longitude_snapshot,
    reason, is_active, created_at
)
VALUES (
    :id, :school_id, :student_id, :parent_id, :shift, :service_date,
    :original_bus_id, :original_stop_id, :target_bus_id, :target_route_id, :target_stop_id,
    :stop_name, :stop_sequence, :stop_lat, :stop_lng,
    :reason, TRUE, NOW()
);
```

---

### Query 6 — Driver Live Roster With Cross-Bus Overrides & Trip Boarding Status
*(Backs `GET /api/v1/boarding/driver-roster`)*

```sql
SELECT s.admission_number,
       s.first_name || ' ' || s.last_name AS student_name,
       b_usual.bus_number AS usual_bus,
       COALESCE(b_target.bus_number, b_usual.bus_number) AS effective_bus_today,
       COALESCE(sso.stop_sequence_snapshot, rs.sequence_order) AS stop_number,
       COALESCE(sso.stop_name_snapshot, rs.stop_name) AS effective_stop_name,
       COALESCE(sso.stop_latitude_snapshot, rs.latitude) AS stop_lat,
       COALESCE(sso.stop_longitude_snapshot, rs.longitude) AS stop_lng,
       CASE
           WHEN be.id IS NOT NULL THEN be.event_type
           ELSE 'NOT_BOARDED'
       END AS attendance_status,
       be.scanned_at
FROM students s
JOIN buses b_usual ON b_usual.id = s.bus_id
LEFT JOIN route_stops rs ON rs.id = s.assigned_stop_id
LEFT JOIN student_stop_overrides sso
       ON sso.student_id = s.id AND sso.is_active = TRUE AND sso.service_date = CURRENT_DATE
LEFT JOIN buses b_target ON b_target.id = sso.target_bus_id
LEFT JOIN trips t ON t.bus_id = COALESCE(sso.target_bus_id, s.bus_id)
                 AND t.status IN ('Started', 'InTransit')
LEFT JOIN boarding_events be ON be.trip_id = t.id
                             AND be.student_id = s.id
                             AND be.scan_status = 'CONFIRMED'
WHERE s.is_active = TRUE
ORDER BY s.admission_number;
```

---

### Query 7 — Live Barcode Scan Verification & Audit Trail
*(Backs `POST /api/v1/boarding/scan-barcode`)*

```sql
-- 1. Lookup student strictly by SHA-256 hash of scanned 1D Code 128 token (no raw UUIDs)
SELECT s.id, s.first_name, s.last_name, s.admission_number,
       s.bus_id AS usual_bus_id, b.bus_number AS usual_bus_number,
       u_drv.full_name AS usual_driver_name, d.phone AS usual_driver_phone
FROM students s
LEFT JOIN buses b ON b.id = s.bus_id
LEFT JOIN bus_assignments ba ON ba.bus_id = b.id AND ba.is_current = TRUE
LEFT JOIN drivers d ON d.id = COALESCE(ba.driver_id, b.driver_id)
LEFT JOIN users u_drv ON u_drv.id = d.user_id
WHERE s.barcode_token_hash = :sha256_token_hash;

-- 2. Prevent duplicate scan on the same active trip (enforced also by partial unique index)
-- Index: ix_boarding_events_unique_barcode_trip_student_event
SELECT id FROM boarding_events
WHERE trip_id = :active_trip_id
  AND student_id = :student_id
  AND event_type = 'BOARDING'
  AND scan_status = 'CONFIRMED';

-- 3. Inspect recent real scan audit logs (including phone GPS & WRONG_BUS mix-up reasons)
SELECT sal.attempted_at,
       b.bus_number AS scanned_on_bus,
       COALESCE(s.first_name || ' ' || s.last_name, 'Unknown') AS student_name,
       sal.event_type,
       sal.scan_status,
       sal.failure_reason,
       sal.latitude,
       sal.longitude,
       sal.device_id
FROM scan_audit_logs sal
LEFT JOIN buses b ON b.id = sal.bus_id
LEFT JOIN students s ON s.id = sal.student_id
ORDER BY sal.attempted_at DESC
LIMIT 10;
```

---

### Query 8 — Reached School Shift Reset (`Morning` → `Afternoon`/Evening `0 / N`)
*(Backs `POST /api/v1/boarding/reached-school`)*

```sql
-- 1. Close active Morning trip through valid state transitions (InTransit -> Arrived -> Completed)
UPDATE trips
SET status = 'Completed', actual_end_at = NOW(), updated_at = NOW()
WHERE bus_id = :bus_id AND status IN ('Started', 'InTransit', 'Arrived');

-- 2. Open fresh next-shift trip (Afternoon/Evening) so confirmed boarding_events start at 0/N
INSERT INTO trips (id, school_id, route_id, bus_id, driver_id, trip_date, shift, status, scheduled_start_at, created_at)
VALUES (:new_trip_id, :school_id, :route_id, :bus_id, :driver_id, :local_service_date, 'Afternoon', 'InTransit', NOW(), NOW());
```

---

## 3. Live Sample Evidence From Production DB (`173.249.59.181`)

- **Students & Parents (`students` + `parents` + `buses` + `route_stops`):**
  - `ST-2026-001` **Aarav Sharma** → Parent: `Rajesh Sharma` | `Bus 01` | Stop #1 `Anand Nagar Stop` (`18.5152, 73.8165`)
  - `ST-2026-002` **Ananya Sharma** → Parent: `Rajesh Sharma` | `Bus 01` | Stop #1 `Anand Nagar Stop` (`18.5152, 73.8165`)
  - `ST-2026-003` **Rohan Patel** → Parent: `Amit Patel` | `Bus 01` | Stop #2 `Kothrud Depot Stop` (`18.5074, 73.8077`)
  - `ST-2026-004` **Riya Patel** → Parent: `Amit Patel` | `Bus 02` | Stop #1 `Baner Road Stop` (`18.5590, 73.7868`)
  - `ST-2026-005` **Aditya Kulkarni** → Parent: `Suresh Kulkarni` | `Bus 01` | Stop #2 `Kothrud Depot Stop` (`18.5074, 73.8077`)
- **Live Mobile Barcode Scans (`scan_audit_logs` & `boarding_events`):**
  - `2026-12-04 08:04:52` | `Bus 01` | `Aditya Kulkarni` | `BOARDING` | `CONFIRMED` | Device `Android-SM-A356E-4eceda74` (`18.4748142, 73.8118599`)
  - `2026-12-04 08:04:20` | `Bus 01` | `Riya Patel` | `BOARDING` | `WRONG_BUS` | `"Riya Patel is usually on Bus 02, not Bus 01. Call Bus 02 driver Vikram Deshmukh (+919822090002) to coordinate."`
  - `2026-12-04 08:04:06` | `Bus 01` | `Ananya Sharma` | `BOARDING` | `CONFIRMED` | Device `Android-SM-A356E-4eceda74` (`18.4748142, 73.8118599`)
