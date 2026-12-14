--
-- PostgreSQL database dump
--


-- Dumped from database version 16.15 (Ubuntu 16.15-0ubuntu0.24.04.1)
-- Dumped by pg_dump version 16.15 (Ubuntu 16.15-0ubuntu0.24.04.1)

SET statement_timeout = 0;
SET lock_timeout = 0;
SET idle_in_transaction_session_timeout = 0;
SET client_encoding = 'UTF8';
SET standard_conforming_strings = on;
SELECT pg_catalog.set_config('search_path', '', false);
SET check_function_bodies = false;
SET xmloption = content;
SET client_min_messages = warning;
SET row_security = off;

SET default_tablespace = '';

SET default_table_access_method = heap;

--
-- Name: __EFMigrationsHistory; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public."__EFMigrationsHistory" (
    "MigrationId" character varying(150) NOT NULL,
    "ProductVersion" character varying(32) NOT NULL
);


--
-- Name: audit_logs; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.audit_logs (
    id uuid NOT NULL,
    school_id uuid,
    user_id uuid,
    action character varying(100) NOT NULL,
    entity_type character varying(100) NOT NULL,
    entity_id character varying(100),
    details_json text,
    ip_address character varying(50),
    occurred_at timestamp with time zone NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone
);


--
-- Name: boarding_events; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.boarding_events (
    id uuid NOT NULL,
    trip_id uuid NOT NULL,
    student_id uuid NOT NULL,
    rfid_card_id uuid,
    route_stop_id uuid,
    bus_id uuid NOT NULL,
    rfid_device_id uuid,
    scan_type character varying(50) NOT NULL,
    latitude numeric(10,7),
    longitude numeric(10,7),
    scanned_at timestamp with time zone NOT NULL,
    recorded_at timestamp with time zone NOT NULL,
    is_manual_override boolean DEFAULT false NOT NULL,
    notes character varying(500),
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    school_id uuid NOT NULL,
    device_id character varying(100),
    driver_id uuid,
    event_type character varying(30) DEFAULT 'BOARDING'::character varying NOT NULL,
    scan_status character varying(30) DEFAULT 'CONFIRMED'::character varying NOT NULL,
    verification_method character varying(30) DEFAULT 'RFID'::character varying NOT NULL
);


--
-- Name: bus_assignments; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.bus_assignments (
    id uuid NOT NULL,
    bus_id uuid NOT NULL,
    driver_id uuid NOT NULL,
    assigned_from timestamp with time zone NOT NULL,
    assigned_to timestamp with time zone,
    is_current boolean DEFAULT true NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    school_id uuid NOT NULL
);


--
-- Name: buses; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.buses (
    id uuid NOT NULL,
    bus_number character varying(50) NOT NULL,
    registration_number character varying(50) NOT NULL,
    model character varying(100),
    capacity integer DEFAULT 30 NOT NULL,
    maintenance_status character varying(50) DEFAULT 'Active'::character varying NOT NULL,
    insurance_expiry timestamp with time zone,
    fitness_expiry timestamp with time zone,
    is_active boolean DEFAULT true NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    school_id uuid NOT NULL,
    driver_id uuid,
    route_id uuid,
    status character varying(50) DEFAULT 'Active'::character varying NOT NULL
);


--
-- Name: classes; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.classes (
    id uuid NOT NULL,
    grade character varying(50) NOT NULL,
    division character varying(50) NOT NULL,
    academic_year character varying(20) NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    school_id uuid NOT NULL
);


--
-- Name: drivers; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.drivers (
    id uuid NOT NULL,
    user_id uuid NOT NULL,
    license_number character varying(50) NOT NULL,
    license_expiry timestamp with time zone,
    phone character varying(50) NOT NULL,
    availability_status character varying(50) DEFAULT 'Available'::character varying NOT NULL,
    years_experience integer DEFAULT 0 NOT NULL,
    rating double precision DEFAULT 5.0 NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    school_id uuid NOT NULL
);


--
-- Name: gps_devices; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.gps_devices (
    id uuid NOT NULL,
    device_code character varying(100) NOT NULL,
    bus_id uuid,
    imei character varying(50),
    model character varying(100),
    sim_card_number character varying(50),
    protocol_type character varying(50) DEFAULT 'Simulator'::character varying NOT NULL,
    status character varying(50) DEFAULT 'Offline'::character varying NOT NULL,
    last_seen_at timestamp with time zone,
    last_location_at timestamp with time zone,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    school_id uuid NOT NULL,
    api_key character varying(100)
);


--
-- Name: latest_bus_locations; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.latest_bus_locations (
    id uuid NOT NULL,
    bus_id uuid NOT NULL,
    trip_id uuid,
    latitude numeric(10,7) NOT NULL,
    longitude numeric(10,7) NOT NULL,
    speed_kmh numeric(5,2) NOT NULL,
    heading numeric(5,2) NOT NULL,
    altitude numeric(7,2),
    accuracy_meters numeric(5,2),
    ignition_on boolean DEFAULT true NOT NULL,
    is_online boolean DEFAULT true NOT NULL,
    recorded_at timestamp with time zone NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    school_id uuid NOT NULL
);


--
-- Name: location_logs; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.location_logs (
    id uuid NOT NULL,
    bus_id uuid NOT NULL,
    trip_id uuid,
    latitude numeric(10,7) NOT NULL,
    longitude numeric(10,7) NOT NULL,
    speed_kmh numeric(5,2) NOT NULL,
    heading numeric(5,2) NOT NULL,
    altitude numeric(7,2),
    accuracy_meters numeric(5,2),
    ignition_on boolean DEFAULT true NOT NULL,
    recorded_at timestamp with time zone NOT NULL,
    received_at timestamp with time zone NOT NULL,
    raw_payload text,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    school_id uuid NOT NULL
);


--
-- Name: parent_notifications; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.parent_notifications (
    id uuid NOT NULL,
    parent_id uuid NOT NULL,
    parent_user_id uuid NOT NULL,
    student_id uuid NOT NULL,
    bus_id uuid NOT NULL,
    boarding_event_id uuid,
    title character varying(200) NOT NULL,
    message character varying(500) NOT NULL,
    event_type character varying(30) NOT NULL,
    bus_number character varying(50) NOT NULL,
    latitude numeric(10,7),
    longitude numeric(10,7),
    location_label character varying(250),
    delivery_channel character varying(50) NOT NULL,
    push_provider_status character varying(50) NOT NULL,
    is_read boolean DEFAULT false NOT NULL,
    read_at timestamp with time zone,
    occurred_at timestamp with time zone NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    school_id uuid NOT NULL
);


--
-- Name: parent_students; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.parent_students (
    id uuid NOT NULL,
    parent_id uuid NOT NULL,
    student_id uuid NOT NULL,
    relationship character varying(50) NOT NULL,
    is_primary_guardian boolean DEFAULT true NOT NULL,
    can_authorize_pickup boolean DEFAULT true NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    school_id uuid NOT NULL
);


--
-- Name: parents; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.parents (
    id uuid NOT NULL,
    user_id uuid NOT NULL,
    primary_phone character varying(50) NOT NULL,
    alternate_phone character varying(50),
    emergency_contact_name character varying(150),
    emergency_contact_phone character varying(50),
    address character varying(500),
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    school_id uuid NOT NULL,
    email character varying(200) DEFAULT ''::character varying NOT NULL,
    full_name character varying(150) DEFAULT ''::character varying NOT NULL,
    phone character varying(50) DEFAULT ''::character varying NOT NULL
);


--
-- Name: refresh_tokens; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.refresh_tokens (
    id uuid NOT NULL,
    user_id uuid NOT NULL,
    token_hash character varying(128) NOT NULL,
    expires_at timestamp with time zone NOT NULL,
    revoked_at timestamp with time zone,
    replaced_by_token_hash character varying(128),
    created_by_ip character varying(50),
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone
);


--
-- Name: rfid_cards; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.rfid_cards (
    id uuid NOT NULL,
    card_uid character varying(50) NOT NULL,
    student_id uuid,
    card_type character varying(50) DEFAULT 'Permanent'::character varying NOT NULL,
    status character varying(50) DEFAULT 'Active'::character varying NOT NULL,
    issued_at timestamp with time zone NOT NULL,
    expires_at timestamp with time zone,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    school_id uuid NOT NULL
);


--
-- Name: rfid_devices; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.rfid_devices (
    id uuid NOT NULL,
    device_code character varying(100) NOT NULL,
    bus_id uuid,
    gate_location character varying(150),
    model character varying(100),
    ip_address character varying(50),
    port integer,
    protocol_type character varying(50) DEFAULT 'Simulator'::character varying NOT NULL,
    status character varying(50) DEFAULT 'Offline'::character varying NOT NULL,
    last_seen_at timestamp with time zone,
    last_scan_at timestamp with time zone,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    school_id uuid NOT NULL,
    api_key character varying(100),
    mac_address character varying(50)
);


--
-- Name: route_assignments; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.route_assignments (
    id uuid NOT NULL,
    route_id uuid NOT NULL,
    bus_id uuid NOT NULL,
    driver_id uuid NOT NULL,
    shift character varying(50) NOT NULL,
    effective_from timestamp with time zone NOT NULL,
    effective_to timestamp with time zone,
    is_active boolean DEFAULT true NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    school_id uuid NOT NULL
);


--
-- Name: route_stops; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.route_stops (
    id uuid NOT NULL,
    route_id uuid NOT NULL,
    stop_name character varying(100) NOT NULL,
    sequence_order integer NOT NULL,
    latitude numeric(10,7) NOT NULL,
    longitude numeric(10,7) NOT NULL,
    scheduled_offset_minutes integer DEFAULT 0 NOT NULL,
    geofence_radius_meters integer DEFAULT 50 NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    school_id uuid NOT NULL
);


--
-- Name: routes; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.routes (
    id uuid NOT NULL,
    name character varying(100) NOT NULL,
    code character varying(50) NOT NULL,
    direction_type character varying(50) NOT NULL,
    is_active boolean DEFAULT true NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    school_id uuid NOT NULL
);


--
-- Name: scan_audit_logs; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.scan_audit_logs (
    id uuid NOT NULL,
    student_id uuid,
    bus_id uuid,
    driver_id uuid,
    trip_id uuid,
    token_hash character varying(128) NOT NULL,
    token_hint character varying(32) NOT NULL,
    event_type character varying(30) NOT NULL,
    scan_status character varying(50) NOT NULL,
    failure_reason character varying(500),
    latitude numeric(10,7),
    longitude numeric(10,7),
    device_id character varying(100),
    ip_address character varying(64),
    attempted_at timestamp with time zone NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    school_id uuid NOT NULL
);


--
-- Name: school_settings; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.school_settings (
    id uuid NOT NULL,
    school_id uuid NOT NULL,
    duplicate_scan_window_seconds integer DEFAULT 60 NOT NULL,
    device_offline_threshold_seconds integer DEFAULT 180 NOT NULL,
    gps_retention_days integer DEFAULT 90 NOT NULL,
    enable_sms_fallback boolean DEFAULT false NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone
);


--
-- Name: schools; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.schools (
    id uuid NOT NULL,
    name character varying(200) NOT NULL,
    code character varying(50) NOT NULL,
    time_zone_id character varying(100) DEFAULT 'UTC'::character varying NOT NULL,
    contact_email character varying(256) NOT NULL,
    contact_phone character varying(50) NOT NULL,
    address character varying(500),
    is_active boolean DEFAULT true NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone
);


--
-- Name: student_stop_overrides; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.student_stop_overrides (
    id uuid NOT NULL,
    student_id uuid NOT NULL,
    requested_by_parent_id uuid NOT NULL,
    shift character varying(20) NOT NULL,
    service_date date NOT NULL,
    original_bus_id uuid NOT NULL,
    original_stop_id uuid,
    target_bus_id uuid NOT NULL,
    target_route_id uuid NOT NULL,
    target_stop_id uuid NOT NULL,
    stop_name_snapshot character varying(200) NOT NULL,
    stop_sequence_snapshot integer NOT NULL,
    stop_latitude_snapshot numeric(10,7) NOT NULL,
    stop_longitude_snapshot numeric(10,7) NOT NULL,
    reason character varying(300),
    is_active boolean DEFAULT true NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    school_id uuid NOT NULL
);


--
-- Name: students; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.students (
    id uuid NOT NULL,
    class_id uuid NOT NULL,
    admission_number character varying(50) NOT NULL,
    first_name character varying(100) NOT NULL,
    last_name character varying(100) NOT NULL,
    photo_url character varying(500),
    gender character varying(20),
    date_of_birth timestamp with time zone,
    emergency_contact_phone character varying(50),
    seat_number character varying(20),
    assigned_route_id uuid,
    assigned_stop_id uuid,
    is_active boolean DEFAULT true NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    school_id uuid NOT NULL,
    barcode_token_encrypted character varying(512),
    barcode_token_expires_at timestamp with time zone,
    barcode_token_hash character varying(128),
    barcode_token_issued_at timestamp with time zone,
    bus_id uuid,
    is_barcode_token_revoked boolean DEFAULT false NOT NULL,
    parent_id uuid,
    roll_number character varying(50),
    status character varying(30) DEFAULT 'Active'::character varying NOT NULL
);


--
-- Name: trip_status_history; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.trip_status_history (
    id uuid NOT NULL,
    trip_id uuid NOT NULL,
    from_status character varying(50) NOT NULL,
    to_status character varying(50) NOT NULL,
    changed_by_user_id uuid NOT NULL,
    notes character varying(500),
    changed_at timestamp with time zone NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    school_id uuid NOT NULL
);


--
-- Name: trip_stops; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.trip_stops (
    id uuid NOT NULL,
    trip_id uuid NOT NULL,
    route_stop_id uuid NOT NULL,
    sequence_order integer NOT NULL,
    status character varying(50) DEFAULT 'Pending'::character varying NOT NULL,
    estimated_arrival_at timestamp with time zone,
    actual_arrival_at timestamp with time zone,
    actual_departure_at timestamp with time zone,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    school_id uuid NOT NULL
);


--
-- Name: trips; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.trips (
    id uuid NOT NULL,
    route_id uuid NOT NULL,
    bus_id uuid NOT NULL,
    driver_id uuid NOT NULL,
    trip_date date NOT NULL,
    shift character varying(50) NOT NULL,
    status character varying(50) DEFAULT 'Scheduled'::character varying NOT NULL,
    scheduled_start_at timestamp with time zone,
    actual_start_at timestamp with time zone,
    actual_end_at timestamp with time zone,
    cancellation_reason character varying(500),
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    school_id uuid NOT NULL
);


--
-- Name: unknown_card_taps; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.unknown_card_taps (
    id uuid NOT NULL,
    bus_id uuid,
    trip_id uuid,
    rfid_device_id uuid,
    device_code character varying(100) NOT NULL,
    card_uid character varying(100) NOT NULL,
    reason character varying(100) NOT NULL,
    latitude numeric(10,7),
    longitude numeric(10,7),
    scanned_at timestamp with time zone NOT NULL,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone,
    school_id uuid NOT NULL
);


--
-- Name: users; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.users (
    id uuid NOT NULL,
    school_id uuid,
    email character varying(256) NOT NULL,
    phone_number character varying(50),
    full_name character varying(150) NOT NULL,
    password_hash character varying(500) NOT NULL,
    role character varying(50) NOT NULL,
    is_active boolean DEFAULT true NOT NULL,
    last_login_at timestamp with time zone,
    created_at timestamp with time zone NOT NULL,
    updated_at timestamp with time zone
);


--
-- Name: __EFMigrationsHistory PK___EFMigrationsHistory; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public."__EFMigrationsHistory"
    ADD CONSTRAINT "PK___EFMigrationsHistory" PRIMARY KEY ("MigrationId");


--
-- Name: audit_logs PK_audit_logs; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.audit_logs
    ADD CONSTRAINT "PK_audit_logs" PRIMARY KEY (id);


--
-- Name: boarding_events PK_boarding_events; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.boarding_events
    ADD CONSTRAINT "PK_boarding_events" PRIMARY KEY (id);


--
-- Name: bus_assignments PK_bus_assignments; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.bus_assignments
    ADD CONSTRAINT "PK_bus_assignments" PRIMARY KEY (id);


--
-- Name: buses PK_buses; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.buses
    ADD CONSTRAINT "PK_buses" PRIMARY KEY (id);


--
-- Name: classes PK_classes; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.classes
    ADD CONSTRAINT "PK_classes" PRIMARY KEY (id);


--
-- Name: drivers PK_drivers; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.drivers
    ADD CONSTRAINT "PK_drivers" PRIMARY KEY (id);


--
-- Name: gps_devices PK_gps_devices; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.gps_devices
    ADD CONSTRAINT "PK_gps_devices" PRIMARY KEY (id);


--
-- Name: latest_bus_locations PK_latest_bus_locations; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.latest_bus_locations
    ADD CONSTRAINT "PK_latest_bus_locations" PRIMARY KEY (id);


--
-- Name: location_logs PK_location_logs; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.location_logs
    ADD CONSTRAINT "PK_location_logs" PRIMARY KEY (id);


--
-- Name: parent_notifications PK_parent_notifications; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.parent_notifications
    ADD CONSTRAINT "PK_parent_notifications" PRIMARY KEY (id);


--
-- Name: parent_students PK_parent_students; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.parent_students
    ADD CONSTRAINT "PK_parent_students" PRIMARY KEY (id);


--
-- Name: parents PK_parents; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.parents
    ADD CONSTRAINT "PK_parents" PRIMARY KEY (id);


--
-- Name: refresh_tokens PK_refresh_tokens; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.refresh_tokens
    ADD CONSTRAINT "PK_refresh_tokens" PRIMARY KEY (id);


--
-- Name: rfid_cards PK_rfid_cards; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.rfid_cards
    ADD CONSTRAINT "PK_rfid_cards" PRIMARY KEY (id);


--
-- Name: rfid_devices PK_rfid_devices; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.rfid_devices
    ADD CONSTRAINT "PK_rfid_devices" PRIMARY KEY (id);


--
-- Name: route_assignments PK_route_assignments; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.route_assignments
    ADD CONSTRAINT "PK_route_assignments" PRIMARY KEY (id);


--
-- Name: route_stops PK_route_stops; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.route_stops
    ADD CONSTRAINT "PK_route_stops" PRIMARY KEY (id);


--
-- Name: routes PK_routes; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.routes
    ADD CONSTRAINT "PK_routes" PRIMARY KEY (id);


--
-- Name: scan_audit_logs PK_scan_audit_logs; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.scan_audit_logs
    ADD CONSTRAINT "PK_scan_audit_logs" PRIMARY KEY (id);


--
-- Name: school_settings PK_school_settings; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.school_settings
    ADD CONSTRAINT "PK_school_settings" PRIMARY KEY (id);


--
-- Name: schools PK_schools; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.schools
    ADD CONSTRAINT "PK_schools" PRIMARY KEY (id);


--
-- Name: student_stop_overrides PK_student_stop_overrides; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.student_stop_overrides
    ADD CONSTRAINT "PK_student_stop_overrides" PRIMARY KEY (id);


--
-- Name: students PK_students; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.students
    ADD CONSTRAINT "PK_students" PRIMARY KEY (id);


--
-- Name: trip_status_history PK_trip_status_history; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.trip_status_history
    ADD CONSTRAINT "PK_trip_status_history" PRIMARY KEY (id);


--
-- Name: trip_stops PK_trip_stops; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.trip_stops
    ADD CONSTRAINT "PK_trip_stops" PRIMARY KEY (id);


--
-- Name: trips PK_trips; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.trips
    ADD CONSTRAINT "PK_trips" PRIMARY KEY (id);


--
-- Name: unknown_card_taps PK_unknown_card_taps; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.unknown_card_taps
    ADD CONSTRAINT "PK_unknown_card_taps" PRIMARY KEY (id);


--
-- Name: users PK_users; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.users
    ADD CONSTRAINT "PK_users" PRIMARY KEY (id);


--
-- Name: IX_boarding_events_bus_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_boarding_events_bus_id" ON public.boarding_events USING btree (bus_id);


--
-- Name: IX_boarding_events_driver_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_boarding_events_driver_id" ON public.boarding_events USING btree (driver_id);


--
-- Name: IX_boarding_events_rfid_card_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_boarding_events_rfid_card_id" ON public.boarding_events USING btree (rfid_card_id);


--
-- Name: IX_boarding_events_rfid_device_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_boarding_events_rfid_device_id" ON public.boarding_events USING btree (rfid_device_id);


--
-- Name: IX_boarding_events_route_stop_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_boarding_events_route_stop_id" ON public.boarding_events USING btree (route_stop_id);


--
-- Name: IX_boarding_events_school_id_scanned_at; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_boarding_events_school_id_scanned_at" ON public.boarding_events USING btree (school_id, scanned_at);


--
-- Name: IX_boarding_events_student_id_scanned_at; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_boarding_events_student_id_scanned_at" ON public.boarding_events USING btree (student_id, scanned_at);


--
-- Name: IX_boarding_events_trip_id_student_id_scanned_at; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_boarding_events_trip_id_student_id_scanned_at" ON public.boarding_events USING btree (trip_id, student_id, scanned_at);


--
-- Name: IX_bus_assignments_bus_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_bus_assignments_bus_id" ON public.bus_assignments USING btree (bus_id);


--
-- Name: IX_bus_assignments_driver_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_bus_assignments_driver_id" ON public.bus_assignments USING btree (driver_id);


--
-- Name: IX_buses_driver_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_buses_driver_id" ON public.buses USING btree (driver_id);


--
-- Name: IX_buses_route_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_buses_route_id" ON public.buses USING btree (route_id);


--
-- Name: IX_drivers_user_id; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX "IX_drivers_user_id" ON public.drivers USING btree (user_id);


--
-- Name: IX_gps_devices_bus_id; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX "IX_gps_devices_bus_id" ON public.gps_devices USING btree (bus_id);


--
-- Name: IX_latest_bus_locations_bus_id; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX "IX_latest_bus_locations_bus_id" ON public.latest_bus_locations USING btree (bus_id);


--
-- Name: IX_latest_bus_locations_school_id_is_online; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_latest_bus_locations_school_id_is_online" ON public.latest_bus_locations USING btree (school_id, is_online);


--
-- Name: IX_latest_bus_locations_trip_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_latest_bus_locations_trip_id" ON public.latest_bus_locations USING btree (trip_id);


--
-- Name: IX_location_logs_bus_id_recorded_at; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_location_logs_bus_id_recorded_at" ON public.location_logs USING btree (bus_id, recorded_at);


--
-- Name: IX_location_logs_school_id_recorded_at; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_location_logs_school_id_recorded_at" ON public.location_logs USING btree (school_id, recorded_at);


--
-- Name: IX_location_logs_trip_id_recorded_at; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_location_logs_trip_id_recorded_at" ON public.location_logs USING btree (trip_id, recorded_at);


--
-- Name: IX_parent_notifications_boarding_event_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_parent_notifications_boarding_event_id" ON public.parent_notifications USING btree (boarding_event_id);


--
-- Name: IX_parent_notifications_bus_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_parent_notifications_bus_id" ON public.parent_notifications USING btree (bus_id);


--
-- Name: IX_parent_notifications_parent_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_parent_notifications_parent_id" ON public.parent_notifications USING btree (parent_id);


--
-- Name: IX_parent_students_student_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_parent_students_student_id" ON public.parent_students USING btree (student_id);


--
-- Name: IX_parents_user_id; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX "IX_parents_user_id" ON public.parents USING btree (user_id);


--
-- Name: IX_refresh_tokens_user_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_refresh_tokens_user_id" ON public.refresh_tokens USING btree (user_id);


--
-- Name: IX_rfid_cards_student_id; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX "IX_rfid_cards_student_id" ON public.rfid_cards USING btree (student_id);


--
-- Name: IX_rfid_devices_bus_id; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX "IX_rfid_devices_bus_id" ON public.rfid_devices USING btree (bus_id);


--
-- Name: IX_route_assignments_bus_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_route_assignments_bus_id" ON public.route_assignments USING btree (bus_id);


--
-- Name: IX_route_assignments_driver_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_route_assignments_driver_id" ON public.route_assignments USING btree (driver_id);


--
-- Name: IX_route_assignments_route_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_route_assignments_route_id" ON public.route_assignments USING btree (route_id);


--
-- Name: IX_scan_audit_logs_student_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_scan_audit_logs_student_id" ON public.scan_audit_logs USING btree (student_id);


--
-- Name: IX_scan_audit_logs_trip_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_scan_audit_logs_trip_id" ON public.scan_audit_logs USING btree (trip_id);


--
-- Name: IX_student_stop_overrides_original_bus_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_student_stop_overrides_original_bus_id" ON public.student_stop_overrides USING btree (original_bus_id);


--
-- Name: IX_student_stop_overrides_requested_by_parent_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_student_stop_overrides_requested_by_parent_id" ON public.student_stop_overrides USING btree (requested_by_parent_id);


--
-- Name: IX_student_stop_overrides_student_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_student_stop_overrides_student_id" ON public.student_stop_overrides USING btree (student_id);


--
-- Name: IX_student_stop_overrides_target_bus_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_student_stop_overrides_target_bus_id" ON public.student_stop_overrides USING btree (target_bus_id);


--
-- Name: IX_student_stop_overrides_target_route_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_student_stop_overrides_target_route_id" ON public.student_stop_overrides USING btree (target_route_id);


--
-- Name: IX_student_stop_overrides_target_stop_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_student_stop_overrides_target_stop_id" ON public.student_stop_overrides USING btree (target_stop_id);


--
-- Name: IX_students_class_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_students_class_id" ON public.students USING btree (class_id);


--
-- Name: IX_trip_stops_route_stop_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_trip_stops_route_stop_id" ON public.trip_stops USING btree (route_stop_id);


--
-- Name: IX_trips_route_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_trips_route_id" ON public.trips USING btree (route_id);


--
-- Name: IX_unknown_card_taps_bus_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_unknown_card_taps_bus_id" ON public.unknown_card_taps USING btree (bus_id);


--
-- Name: IX_unknown_card_taps_card_uid; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_unknown_card_taps_card_uid" ON public.unknown_card_taps USING btree (card_uid);


--
-- Name: IX_unknown_card_taps_rfid_device_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_unknown_card_taps_rfid_device_id" ON public.unknown_card_taps USING btree (rfid_device_id);


--
-- Name: IX_unknown_card_taps_school_id_scanned_at; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_unknown_card_taps_school_id_scanned_at" ON public.unknown_card_taps USING btree (school_id, scanned_at);


--
-- Name: IX_unknown_card_taps_trip_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX "IX_unknown_card_taps_trip_id" ON public.unknown_card_taps USING btree (trip_id);


--
-- Name: ix_audit_logs_school_id_occurred_at; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_audit_logs_school_id_occurred_at ON public.audit_logs USING btree (school_id, occurred_at);


--
-- Name: ix_boarding_events_unique_barcode_trip_student_event; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ix_boarding_events_unique_barcode_trip_student_event ON public.boarding_events USING btree (trip_id, student_id, event_type) WHERE (((scan_status)::text = 'CONFIRMED'::text) AND ((verification_method)::text = 'BARCODE'::text));


--
-- Name: ix_buses_school_registration_number; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ix_buses_school_registration_number ON public.buses USING btree (school_id, registration_number);


--
-- Name: ix_classes_school_grade_division_year; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ix_classes_school_grade_division_year ON public.classes USING btree (school_id, grade, division, academic_year);


--
-- Name: ix_drivers_school_license_number; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ix_drivers_school_license_number ON public.drivers USING btree (school_id, license_number);


--
-- Name: ix_drivers_school_user_id; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ix_drivers_school_user_id ON public.drivers USING btree (school_id, user_id);


--
-- Name: ix_gps_devices_school_device_code; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ix_gps_devices_school_device_code ON public.gps_devices USING btree (school_id, device_code);


--
-- Name: ix_parent_notifications_student_occurred; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_parent_notifications_student_occurred ON public.parent_notifications USING btree (student_id, occurred_at);


--
-- Name: ix_parent_notifications_user_occurred; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_parent_notifications_user_occurred ON public.parent_notifications USING btree (parent_user_id, occurred_at);


--
-- Name: ix_parent_students_parent_student; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ix_parent_students_parent_student ON public.parent_students USING btree (parent_id, student_id);


--
-- Name: ix_parents_school_user_id; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ix_parents_school_user_id ON public.parents USING btree (school_id, user_id);


--
-- Name: ix_refresh_tokens_token_hash; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ix_refresh_tokens_token_hash ON public.refresh_tokens USING btree (token_hash);


--
-- Name: ix_rfid_cards_school_card_uid; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ix_rfid_cards_school_card_uid ON public.rfid_cards USING btree (school_id, card_uid);


--
-- Name: ix_rfid_devices_school_device_code; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ix_rfid_devices_school_device_code ON public.rfid_devices USING btree (school_id, device_code);


--
-- Name: ix_route_stops_route_sequence; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ix_route_stops_route_sequence ON public.route_stops USING btree (route_id, sequence_order);


--
-- Name: ix_routes_school_code; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ix_routes_school_code ON public.routes USING btree (school_id, code);


--
-- Name: ix_scan_audit_logs_bus_attempted_at; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_scan_audit_logs_bus_attempted_at ON public.scan_audit_logs USING btree (bus_id, attempted_at);


--
-- Name: ix_scan_audit_logs_driver_attempted_at; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_scan_audit_logs_driver_attempted_at ON public.scan_audit_logs USING btree (driver_id, attempted_at);


--
-- Name: ix_scan_audit_logs_school_attempted_at; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_scan_audit_logs_school_attempted_at ON public.scan_audit_logs USING btree (school_id, attempted_at);


--
-- Name: ix_school_settings_school_id; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ix_school_settings_school_id ON public.school_settings USING btree (school_id);


--
-- Name: ix_schools_code; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ix_schools_code ON public.schools USING btree (code);


--
-- Name: ix_student_stop_overrides_student_shift; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_student_stop_overrides_student_shift ON public.student_stop_overrides USING btree (school_id, student_id, service_date, shift, is_active);


--
-- Name: ix_student_stop_overrides_target_bus_shift; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_student_stop_overrides_target_bus_shift ON public.student_stop_overrides USING btree (school_id, target_bus_id, service_date, shift, is_active);


--
-- Name: ix_students_barcode_token_hash; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ix_students_barcode_token_hash ON public.students USING btree (barcode_token_hash) WHERE (barcode_token_hash IS NOT NULL);


--
-- Name: ix_students_bus_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_students_bus_id ON public.students USING btree (bus_id);


--
-- Name: ix_students_parent_id; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_students_parent_id ON public.students USING btree (parent_id);


--
-- Name: ix_students_school_admission_number; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ix_students_school_admission_number ON public.students USING btree (school_id, admission_number);


--
-- Name: ix_trip_status_history_trip_changed; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_trip_status_history_trip_changed ON public.trip_status_history USING btree (trip_id, changed_at);


--
-- Name: ix_trip_stops_trip_sequence; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ix_trip_stops_trip_sequence ON public.trip_stops USING btree (trip_id, sequence_order);


--
-- Name: ix_trips_bus_date_shift; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_trips_bus_date_shift ON public.trips USING btree (bus_id, trip_date, shift);


--
-- Name: ix_trips_driver_date_shift; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_trips_driver_date_shift ON public.trips USING btree (driver_id, trip_date, shift);


--
-- Name: ix_trips_school_date_shift; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_trips_school_date_shift ON public.trips USING btree (school_id, trip_date, shift);


--
-- Name: ix_users_email; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX ix_users_email ON public.users USING btree (email);


--
-- Name: ix_users_school_id_role; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX ix_users_school_id_role ON public.users USING btree (school_id, role);


--
-- Name: boarding_events FK_boarding_events_buses_bus_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.boarding_events
    ADD CONSTRAINT "FK_boarding_events_buses_bus_id" FOREIGN KEY (bus_id) REFERENCES public.buses(id) ON DELETE RESTRICT;


--
-- Name: boarding_events FK_boarding_events_drivers_driver_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.boarding_events
    ADD CONSTRAINT "FK_boarding_events_drivers_driver_id" FOREIGN KEY (driver_id) REFERENCES public.drivers(id) ON DELETE RESTRICT;


--
-- Name: boarding_events FK_boarding_events_rfid_cards_rfid_card_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.boarding_events
    ADD CONSTRAINT "FK_boarding_events_rfid_cards_rfid_card_id" FOREIGN KEY (rfid_card_id) REFERENCES public.rfid_cards(id) ON DELETE RESTRICT;


--
-- Name: boarding_events FK_boarding_events_rfid_devices_rfid_device_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.boarding_events
    ADD CONSTRAINT "FK_boarding_events_rfid_devices_rfid_device_id" FOREIGN KEY (rfid_device_id) REFERENCES public.rfid_devices(id) ON DELETE RESTRICT;


--
-- Name: boarding_events FK_boarding_events_route_stops_route_stop_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.boarding_events
    ADD CONSTRAINT "FK_boarding_events_route_stops_route_stop_id" FOREIGN KEY (route_stop_id) REFERENCES public.route_stops(id) ON DELETE SET NULL;


--
-- Name: boarding_events FK_boarding_events_students_student_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.boarding_events
    ADD CONSTRAINT "FK_boarding_events_students_student_id" FOREIGN KEY (student_id) REFERENCES public.students(id) ON DELETE RESTRICT;


--
-- Name: boarding_events FK_boarding_events_trips_trip_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.boarding_events
    ADD CONSTRAINT "FK_boarding_events_trips_trip_id" FOREIGN KEY (trip_id) REFERENCES public.trips(id) ON DELETE CASCADE;


--
-- Name: bus_assignments FK_bus_assignments_buses_bus_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.bus_assignments
    ADD CONSTRAINT "FK_bus_assignments_buses_bus_id" FOREIGN KEY (bus_id) REFERENCES public.buses(id) ON DELETE CASCADE;


--
-- Name: bus_assignments FK_bus_assignments_drivers_driver_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.bus_assignments
    ADD CONSTRAINT "FK_bus_assignments_drivers_driver_id" FOREIGN KEY (driver_id) REFERENCES public.drivers(id) ON DELETE CASCADE;


--
-- Name: buses FK_buses_drivers_driver_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.buses
    ADD CONSTRAINT "FK_buses_drivers_driver_id" FOREIGN KEY (driver_id) REFERENCES public.drivers(id) ON DELETE SET NULL;


--
-- Name: buses FK_buses_routes_route_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.buses
    ADD CONSTRAINT "FK_buses_routes_route_id" FOREIGN KEY (route_id) REFERENCES public.routes(id) ON DELETE SET NULL;


--
-- Name: drivers FK_drivers_users_user_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.drivers
    ADD CONSTRAINT "FK_drivers_users_user_id" FOREIGN KEY (user_id) REFERENCES public.users(id) ON DELETE CASCADE;


--
-- Name: gps_devices FK_gps_devices_buses_bus_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.gps_devices
    ADD CONSTRAINT "FK_gps_devices_buses_bus_id" FOREIGN KEY (bus_id) REFERENCES public.buses(id) ON DELETE SET NULL;


--
-- Name: latest_bus_locations FK_latest_bus_locations_buses_bus_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.latest_bus_locations
    ADD CONSTRAINT "FK_latest_bus_locations_buses_bus_id" FOREIGN KEY (bus_id) REFERENCES public.buses(id) ON DELETE RESTRICT;


--
-- Name: latest_bus_locations FK_latest_bus_locations_trips_trip_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.latest_bus_locations
    ADD CONSTRAINT "FK_latest_bus_locations_trips_trip_id" FOREIGN KEY (trip_id) REFERENCES public.trips(id) ON DELETE SET NULL;


--
-- Name: location_logs FK_location_logs_buses_bus_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.location_logs
    ADD CONSTRAINT "FK_location_logs_buses_bus_id" FOREIGN KEY (bus_id) REFERENCES public.buses(id) ON DELETE RESTRICT;


--
-- Name: location_logs FK_location_logs_trips_trip_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.location_logs
    ADD CONSTRAINT "FK_location_logs_trips_trip_id" FOREIGN KEY (trip_id) REFERENCES public.trips(id) ON DELETE SET NULL;


--
-- Name: parent_notifications FK_parent_notifications_boarding_events_boarding_event_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.parent_notifications
    ADD CONSTRAINT "FK_parent_notifications_boarding_events_boarding_event_id" FOREIGN KEY (boarding_event_id) REFERENCES public.boarding_events(id) ON DELETE SET NULL;


--
-- Name: parent_notifications FK_parent_notifications_buses_bus_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.parent_notifications
    ADD CONSTRAINT "FK_parent_notifications_buses_bus_id" FOREIGN KEY (bus_id) REFERENCES public.buses(id) ON DELETE RESTRICT;


--
-- Name: parent_notifications FK_parent_notifications_parents_parent_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.parent_notifications
    ADD CONSTRAINT "FK_parent_notifications_parents_parent_id" FOREIGN KEY (parent_id) REFERENCES public.parents(id) ON DELETE CASCADE;


--
-- Name: parent_notifications FK_parent_notifications_students_student_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.parent_notifications
    ADD CONSTRAINT "FK_parent_notifications_students_student_id" FOREIGN KEY (student_id) REFERENCES public.students(id) ON DELETE CASCADE;


--
-- Name: parent_notifications FK_parent_notifications_users_parent_user_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.parent_notifications
    ADD CONSTRAINT "FK_parent_notifications_users_parent_user_id" FOREIGN KEY (parent_user_id) REFERENCES public.users(id) ON DELETE CASCADE;


--
-- Name: parent_students FK_parent_students_parents_parent_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.parent_students
    ADD CONSTRAINT "FK_parent_students_parents_parent_id" FOREIGN KEY (parent_id) REFERENCES public.parents(id) ON DELETE CASCADE;


--
-- Name: parent_students FK_parent_students_students_student_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.parent_students
    ADD CONSTRAINT "FK_parent_students_students_student_id" FOREIGN KEY (student_id) REFERENCES public.students(id) ON DELETE CASCADE;


--
-- Name: parents FK_parents_users_user_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.parents
    ADD CONSTRAINT "FK_parents_users_user_id" FOREIGN KEY (user_id) REFERENCES public.users(id) ON DELETE CASCADE;


--
-- Name: refresh_tokens FK_refresh_tokens_users_user_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.refresh_tokens
    ADD CONSTRAINT "FK_refresh_tokens_users_user_id" FOREIGN KEY (user_id) REFERENCES public.users(id) ON DELETE CASCADE;


--
-- Name: rfid_cards FK_rfid_cards_students_student_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.rfid_cards
    ADD CONSTRAINT "FK_rfid_cards_students_student_id" FOREIGN KEY (student_id) REFERENCES public.students(id) ON DELETE SET NULL;


--
-- Name: rfid_devices FK_rfid_devices_buses_bus_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.rfid_devices
    ADD CONSTRAINT "FK_rfid_devices_buses_bus_id" FOREIGN KEY (bus_id) REFERENCES public.buses(id) ON DELETE SET NULL;


--
-- Name: route_assignments FK_route_assignments_buses_bus_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.route_assignments
    ADD CONSTRAINT "FK_route_assignments_buses_bus_id" FOREIGN KEY (bus_id) REFERENCES public.buses(id) ON DELETE RESTRICT;


--
-- Name: route_assignments FK_route_assignments_drivers_driver_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.route_assignments
    ADD CONSTRAINT "FK_route_assignments_drivers_driver_id" FOREIGN KEY (driver_id) REFERENCES public.drivers(id) ON DELETE RESTRICT;


--
-- Name: route_assignments FK_route_assignments_routes_route_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.route_assignments
    ADD CONSTRAINT "FK_route_assignments_routes_route_id" FOREIGN KEY (route_id) REFERENCES public.routes(id) ON DELETE CASCADE;


--
-- Name: route_stops FK_route_stops_routes_route_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.route_stops
    ADD CONSTRAINT "FK_route_stops_routes_route_id" FOREIGN KEY (route_id) REFERENCES public.routes(id) ON DELETE CASCADE;


--
-- Name: scan_audit_logs FK_scan_audit_logs_buses_bus_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.scan_audit_logs
    ADD CONSTRAINT "FK_scan_audit_logs_buses_bus_id" FOREIGN KEY (bus_id) REFERENCES public.buses(id) ON DELETE SET NULL;


--
-- Name: scan_audit_logs FK_scan_audit_logs_drivers_driver_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.scan_audit_logs
    ADD CONSTRAINT "FK_scan_audit_logs_drivers_driver_id" FOREIGN KEY (driver_id) REFERENCES public.drivers(id) ON DELETE SET NULL;


--
-- Name: scan_audit_logs FK_scan_audit_logs_students_student_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.scan_audit_logs
    ADD CONSTRAINT "FK_scan_audit_logs_students_student_id" FOREIGN KEY (student_id) REFERENCES public.students(id) ON DELETE SET NULL;


--
-- Name: scan_audit_logs FK_scan_audit_logs_trips_trip_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.scan_audit_logs
    ADD CONSTRAINT "FK_scan_audit_logs_trips_trip_id" FOREIGN KEY (trip_id) REFERENCES public.trips(id) ON DELETE SET NULL;


--
-- Name: school_settings FK_school_settings_schools_school_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.school_settings
    ADD CONSTRAINT "FK_school_settings_schools_school_id" FOREIGN KEY (school_id) REFERENCES public.schools(id) ON DELETE CASCADE;


--
-- Name: student_stop_overrides FK_student_stop_overrides_buses_original_bus_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.student_stop_overrides
    ADD CONSTRAINT "FK_student_stop_overrides_buses_original_bus_id" FOREIGN KEY (original_bus_id) REFERENCES public.buses(id) ON DELETE RESTRICT;


--
-- Name: student_stop_overrides FK_student_stop_overrides_buses_target_bus_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.student_stop_overrides
    ADD CONSTRAINT "FK_student_stop_overrides_buses_target_bus_id" FOREIGN KEY (target_bus_id) REFERENCES public.buses(id) ON DELETE RESTRICT;


--
-- Name: student_stop_overrides FK_student_stop_overrides_parents_requested_by_parent_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.student_stop_overrides
    ADD CONSTRAINT "FK_student_stop_overrides_parents_requested_by_parent_id" FOREIGN KEY (requested_by_parent_id) REFERENCES public.parents(id) ON DELETE RESTRICT;


--
-- Name: student_stop_overrides FK_student_stop_overrides_route_stops_target_stop_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.student_stop_overrides
    ADD CONSTRAINT "FK_student_stop_overrides_route_stops_target_stop_id" FOREIGN KEY (target_stop_id) REFERENCES public.route_stops(id) ON DELETE RESTRICT;


--
-- Name: student_stop_overrides FK_student_stop_overrides_routes_target_route_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.student_stop_overrides
    ADD CONSTRAINT "FK_student_stop_overrides_routes_target_route_id" FOREIGN KEY (target_route_id) REFERENCES public.routes(id) ON DELETE RESTRICT;


--
-- Name: student_stop_overrides FK_student_stop_overrides_students_student_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.student_stop_overrides
    ADD CONSTRAINT "FK_student_stop_overrides_students_student_id" FOREIGN KEY (student_id) REFERENCES public.students(id) ON DELETE CASCADE;


--
-- Name: students FK_students_buses_bus_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.students
    ADD CONSTRAINT "FK_students_buses_bus_id" FOREIGN KEY (bus_id) REFERENCES public.buses(id) ON DELETE SET NULL;


--
-- Name: students FK_students_classes_class_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.students
    ADD CONSTRAINT "FK_students_classes_class_id" FOREIGN KEY (class_id) REFERENCES public.classes(id) ON DELETE RESTRICT;


--
-- Name: students FK_students_parents_parent_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.students
    ADD CONSTRAINT "FK_students_parents_parent_id" FOREIGN KEY (parent_id) REFERENCES public.parents(id) ON DELETE SET NULL;


--
-- Name: trip_status_history FK_trip_status_history_trips_trip_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.trip_status_history
    ADD CONSTRAINT "FK_trip_status_history_trips_trip_id" FOREIGN KEY (trip_id) REFERENCES public.trips(id) ON DELETE CASCADE;


--
-- Name: trip_stops FK_trip_stops_route_stops_route_stop_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.trip_stops
    ADD CONSTRAINT "FK_trip_stops_route_stops_route_stop_id" FOREIGN KEY (route_stop_id) REFERENCES public.route_stops(id) ON DELETE RESTRICT;


--
-- Name: trip_stops FK_trip_stops_trips_trip_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.trip_stops
    ADD CONSTRAINT "FK_trip_stops_trips_trip_id" FOREIGN KEY (trip_id) REFERENCES public.trips(id) ON DELETE CASCADE;


--
-- Name: trips FK_trips_buses_bus_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.trips
    ADD CONSTRAINT "FK_trips_buses_bus_id" FOREIGN KEY (bus_id) REFERENCES public.buses(id) ON DELETE RESTRICT;


--
-- Name: trips FK_trips_drivers_driver_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.trips
    ADD CONSTRAINT "FK_trips_drivers_driver_id" FOREIGN KEY (driver_id) REFERENCES public.drivers(id) ON DELETE RESTRICT;


--
-- Name: trips FK_trips_routes_route_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.trips
    ADD CONSTRAINT "FK_trips_routes_route_id" FOREIGN KEY (route_id) REFERENCES public.routes(id) ON DELETE RESTRICT;


--
-- Name: unknown_card_taps FK_unknown_card_taps_buses_bus_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.unknown_card_taps
    ADD CONSTRAINT "FK_unknown_card_taps_buses_bus_id" FOREIGN KEY (bus_id) REFERENCES public.buses(id) ON DELETE SET NULL;


--
-- Name: unknown_card_taps FK_unknown_card_taps_rfid_devices_rfid_device_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.unknown_card_taps
    ADD CONSTRAINT "FK_unknown_card_taps_rfid_devices_rfid_device_id" FOREIGN KEY (rfid_device_id) REFERENCES public.rfid_devices(id) ON DELETE SET NULL;


--
-- Name: unknown_card_taps FK_unknown_card_taps_trips_trip_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.unknown_card_taps
    ADD CONSTRAINT "FK_unknown_card_taps_trips_trip_id" FOREIGN KEY (trip_id) REFERENCES public.trips(id) ON DELETE SET NULL;


--
-- Name: users FK_users_schools_school_id; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.users
    ADD CONSTRAINT "FK_users_schools_school_id" FOREIGN KEY (school_id) REFERENCES public.schools(id) ON DELETE RESTRICT;


--
-- PostgreSQL database dump complete
--
