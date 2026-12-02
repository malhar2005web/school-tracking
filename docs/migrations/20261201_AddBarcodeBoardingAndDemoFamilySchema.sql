START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    ALTER TABLE students ADD barcode_token_encrypted character varying(512);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    ALTER TABLE students ADD barcode_token_expires_at timestamptz;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    ALTER TABLE students ADD barcode_token_hash character varying(128);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    ALTER TABLE students ADD barcode_token_issued_at timestamptz;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    ALTER TABLE students ADD bus_id uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    ALTER TABLE students ADD is_barcode_token_revoked boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    ALTER TABLE students ADD parent_id uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    ALTER TABLE students ADD roll_number character varying(50);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    ALTER TABLE students ADD status character varying(30) NOT NULL DEFAULT 'Active';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    ALTER TABLE parents ADD email character varying(200) NOT NULL DEFAULT '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    ALTER TABLE parents ADD full_name character varying(150) NOT NULL DEFAULT '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    ALTER TABLE parents ADD phone character varying(50) NOT NULL DEFAULT '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    ALTER TABLE buses ADD driver_id uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    ALTER TABLE buses ADD route_id uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    ALTER TABLE buses ADD status character varying(50) NOT NULL DEFAULT 'Active';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    ALTER TABLE boarding_events ALTER COLUMN rfid_device_id DROP NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    ALTER TABLE boarding_events ALTER COLUMN rfid_card_id DROP NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    ALTER TABLE boarding_events ADD device_id character varying(100);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    ALTER TABLE boarding_events ADD driver_id uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    ALTER TABLE boarding_events ADD event_type character varying(30) NOT NULL DEFAULT 'BOARDING';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    ALTER TABLE boarding_events ADD scan_status character varying(30) NOT NULL DEFAULT 'CONFIRMED';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    ALTER TABLE boarding_events ADD verification_method character varying(30) NOT NULL DEFAULT 'RFID';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    CREATE TABLE parent_notifications (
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
        is_read boolean NOT NULL DEFAULT FALSE,
        read_at timestamptz,
        occurred_at timestamptz NOT NULL,
        created_at timestamptz NOT NULL,
        updated_at timestamptz,
        school_id uuid NOT NULL,
        CONSTRAINT "PK_parent_notifications" PRIMARY KEY (id),
        CONSTRAINT "FK_parent_notifications_boarding_events_boarding_event_id" FOREIGN KEY (boarding_event_id) REFERENCES boarding_events (id) ON DELETE SET NULL,
        CONSTRAINT "FK_parent_notifications_buses_bus_id" FOREIGN KEY (bus_id) REFERENCES buses (id) ON DELETE RESTRICT,
        CONSTRAINT "FK_parent_notifications_parents_parent_id" FOREIGN KEY (parent_id) REFERENCES parents (id) ON DELETE CASCADE,
        CONSTRAINT "FK_parent_notifications_students_student_id" FOREIGN KEY (student_id) REFERENCES students (id) ON DELETE CASCADE,
        CONSTRAINT "FK_parent_notifications_users_parent_user_id" FOREIGN KEY (parent_user_id) REFERENCES users (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    CREATE TABLE scan_audit_logs (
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
        attempted_at timestamptz NOT NULL,
        created_at timestamptz NOT NULL,
        updated_at timestamptz,
        school_id uuid NOT NULL,
        CONSTRAINT "PK_scan_audit_logs" PRIMARY KEY (id),
        CONSTRAINT "FK_scan_audit_logs_buses_bus_id" FOREIGN KEY (bus_id) REFERENCES buses (id) ON DELETE SET NULL,
        CONSTRAINT "FK_scan_audit_logs_drivers_driver_id" FOREIGN KEY (driver_id) REFERENCES drivers (id) ON DELETE SET NULL,
        CONSTRAINT "FK_scan_audit_logs_students_student_id" FOREIGN KEY (student_id) REFERENCES students (id) ON DELETE SET NULL,
        CONSTRAINT "FK_scan_audit_logs_trips_trip_id" FOREIGN KEY (trip_id) REFERENCES trips (id) ON DELETE SET NULL
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    CREATE UNIQUE INDEX ix_students_barcode_token_hash ON students (barcode_token_hash) WHERE barcode_token_hash IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    CREATE INDEX ix_students_bus_id ON students (bus_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    CREATE INDEX ix_students_parent_id ON students (parent_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    CREATE INDEX "IX_buses_driver_id" ON buses (driver_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    CREATE INDEX "IX_buses_route_id" ON buses (route_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    CREATE INDEX "IX_boarding_events_driver_id" ON boarding_events (driver_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    CREATE UNIQUE INDEX ix_boarding_events_unique_barcode_trip_student_event ON boarding_events (trip_id, student_id, event_type) WHERE scan_status = 'CONFIRMED' AND verification_method = 'BARCODE';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    CREATE INDEX "IX_parent_notifications_boarding_event_id" ON parent_notifications (boarding_event_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    CREATE INDEX "IX_parent_notifications_bus_id" ON parent_notifications (bus_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    CREATE INDEX "IX_parent_notifications_parent_id" ON parent_notifications (parent_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    CREATE INDEX ix_parent_notifications_student_occurred ON parent_notifications (student_id, occurred_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    CREATE INDEX ix_parent_notifications_user_occurred ON parent_notifications (parent_user_id, occurred_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    CREATE INDEX ix_scan_audit_logs_bus_attempted_at ON scan_audit_logs (bus_id, attempted_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    CREATE INDEX ix_scan_audit_logs_driver_attempted_at ON scan_audit_logs (driver_id, attempted_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    CREATE INDEX ix_scan_audit_logs_school_attempted_at ON scan_audit_logs (school_id, attempted_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    CREATE INDEX "IX_scan_audit_logs_student_id" ON scan_audit_logs (student_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    CREATE INDEX "IX_scan_audit_logs_trip_id" ON scan_audit_logs (trip_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    ALTER TABLE boarding_events ADD CONSTRAINT "FK_boarding_events_drivers_driver_id" FOREIGN KEY (driver_id) REFERENCES drivers (id) ON DELETE RESTRICT;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    ALTER TABLE buses ADD CONSTRAINT "FK_buses_drivers_driver_id" FOREIGN KEY (driver_id) REFERENCES drivers (id) ON DELETE SET NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    ALTER TABLE buses ADD CONSTRAINT "FK_buses_routes_route_id" FOREIGN KEY (route_id) REFERENCES routes (id) ON DELETE SET NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    ALTER TABLE students ADD CONSTRAINT "FK_students_buses_bus_id" FOREIGN KEY (bus_id) REFERENCES buses (id) ON DELETE SET NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    ALTER TABLE students ADD CONSTRAINT "FK_students_parents_parent_id" FOREIGN KEY (parent_id) REFERENCES parents (id) ON DELETE SET NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261201073210_AddBarcodeBoardingAndDemoFamilySchema') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261201073210_AddBarcodeBoardingAndDemoFamilySchema', '10.0.9');
    END IF;
END $EF$;
COMMIT;

