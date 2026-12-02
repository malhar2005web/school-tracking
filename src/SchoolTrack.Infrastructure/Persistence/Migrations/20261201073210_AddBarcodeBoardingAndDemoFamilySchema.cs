using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolTrack.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBarcodeBoardingAndDemoFamilySchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "barcode_token_encrypted",
                table: "students",
                type: "character varying(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "barcode_token_expires_at",
                table: "students",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "barcode_token_hash",
                table: "students",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "barcode_token_issued_at",
                table: "students",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "bus_id",
                table: "students",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_barcode_token_revoked",
                table: "students",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "parent_id",
                table: "students",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "roll_number",
                table: "students",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "status",
                table: "students",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "Active");

            migrationBuilder.AddColumn<string>(
                name: "email",
                table: "parents",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "full_name",
                table: "parents",
                type: "character varying(150)",
                maxLength: 150,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "phone",
                table: "parents",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "driver_id",
                table: "buses",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "route_id",
                table: "buses",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "status",
                table: "buses",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "Active");

            migrationBuilder.AlterColumn<Guid>(
                name: "rfid_device_id",
                table: "boarding_events",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AlterColumn<Guid>(
                name: "rfid_card_id",
                table: "boarding_events",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<string>(
                name: "device_id",
                table: "boarding_events",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "driver_id",
                table: "boarding_events",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "event_type",
                table: "boarding_events",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "BOARDING");

            migrationBuilder.AddColumn<string>(
                name: "scan_status",
                table: "boarding_events",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "CONFIRMED");

            migrationBuilder.AddColumn<string>(
                name: "verification_method",
                table: "boarding_events",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "RFID");

            migrationBuilder.CreateTable(
                name: "parent_notifications",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    parent_id = table.Column<Guid>(type: "uuid", nullable: false),
                    parent_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    bus_id = table.Column<Guid>(type: "uuid", nullable: false),
                    boarding_event_id = table.Column<Guid>(type: "uuid", nullable: true),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    message = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    event_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    bus_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    latitude = table.Column<decimal>(type: "numeric(10,7)", precision: 10, scale: 7, nullable: true),
                    longitude = table.Column<decimal>(type: "numeric(10,7)", precision: 10, scale: 7, nullable: true),
                    location_label = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    delivery_channel = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    push_provider_status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    is_read = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    read_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    school_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_parent_notifications", x => x.id);
                    table.ForeignKey(
                        name: "FK_parent_notifications_boarding_events_boarding_event_id",
                        column: x => x.boarding_event_id,
                        principalTable: "boarding_events",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_parent_notifications_buses_bus_id",
                        column: x => x.bus_id,
                        principalTable: "buses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_parent_notifications_parents_parent_id",
                        column: x => x.parent_id,
                        principalTable: "parents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_parent_notifications_students_student_id",
                        column: x => x.student_id,
                        principalTable: "students",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_parent_notifications_users_parent_user_id",
                        column: x => x.parent_user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "scan_audit_logs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: true),
                    bus_id = table.Column<Guid>(type: "uuid", nullable: true),
                    driver_id = table.Column<Guid>(type: "uuid", nullable: true),
                    trip_id = table.Column<Guid>(type: "uuid", nullable: true),
                    token_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    token_hint = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    event_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    scan_status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    failure_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    latitude = table.Column<decimal>(type: "numeric(10,7)", precision: 10, scale: 7, nullable: true),
                    longitude = table.Column<decimal>(type: "numeric(10,7)", precision: 10, scale: 7, nullable: true),
                    device_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ip_address = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    attempted_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    school_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_scan_audit_logs", x => x.id);
                    table.ForeignKey(
                        name: "FK_scan_audit_logs_buses_bus_id",
                        column: x => x.bus_id,
                        principalTable: "buses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_scan_audit_logs_drivers_driver_id",
                        column: x => x.driver_id,
                        principalTable: "drivers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_scan_audit_logs_students_student_id",
                        column: x => x.student_id,
                        principalTable: "students",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_scan_audit_logs_trips_trip_id",
                        column: x => x.trip_id,
                        principalTable: "trips",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "ix_students_barcode_token_hash",
                table: "students",
                column: "barcode_token_hash",
                unique: true,
                filter: "barcode_token_hash IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_students_bus_id",
                table: "students",
                column: "bus_id");

            migrationBuilder.CreateIndex(
                name: "ix_students_parent_id",
                table: "students",
                column: "parent_id");

            migrationBuilder.CreateIndex(
                name: "IX_buses_driver_id",
                table: "buses",
                column: "driver_id");

            migrationBuilder.CreateIndex(
                name: "IX_buses_route_id",
                table: "buses",
                column: "route_id");

            migrationBuilder.CreateIndex(
                name: "IX_boarding_events_driver_id",
                table: "boarding_events",
                column: "driver_id");

            migrationBuilder.CreateIndex(
                name: "ix_boarding_events_unique_barcode_trip_student_event",
                table: "boarding_events",
                columns: new[] { "trip_id", "student_id", "event_type" },
                unique: true,
                filter: "scan_status = 'CONFIRMED' AND verification_method = 'BARCODE'");

            migrationBuilder.CreateIndex(
                name: "IX_parent_notifications_boarding_event_id",
                table: "parent_notifications",
                column: "boarding_event_id");

            migrationBuilder.CreateIndex(
                name: "IX_parent_notifications_bus_id",
                table: "parent_notifications",
                column: "bus_id");

            migrationBuilder.CreateIndex(
                name: "IX_parent_notifications_parent_id",
                table: "parent_notifications",
                column: "parent_id");

            migrationBuilder.CreateIndex(
                name: "ix_parent_notifications_student_occurred",
                table: "parent_notifications",
                columns: new[] { "student_id", "occurred_at" });

            migrationBuilder.CreateIndex(
                name: "ix_parent_notifications_user_occurred",
                table: "parent_notifications",
                columns: new[] { "parent_user_id", "occurred_at" });

            migrationBuilder.CreateIndex(
                name: "ix_scan_audit_logs_bus_attempted_at",
                table: "scan_audit_logs",
                columns: new[] { "bus_id", "attempted_at" });

            migrationBuilder.CreateIndex(
                name: "ix_scan_audit_logs_driver_attempted_at",
                table: "scan_audit_logs",
                columns: new[] { "driver_id", "attempted_at" });

            migrationBuilder.CreateIndex(
                name: "ix_scan_audit_logs_school_attempted_at",
                table: "scan_audit_logs",
                columns: new[] { "school_id", "attempted_at" });

            migrationBuilder.CreateIndex(
                name: "IX_scan_audit_logs_student_id",
                table: "scan_audit_logs",
                column: "student_id");

            migrationBuilder.CreateIndex(
                name: "IX_scan_audit_logs_trip_id",
                table: "scan_audit_logs",
                column: "trip_id");

            migrationBuilder.AddForeignKey(
                name: "FK_boarding_events_drivers_driver_id",
                table: "boarding_events",
                column: "driver_id",
                principalTable: "drivers",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_buses_drivers_driver_id",
                table: "buses",
                column: "driver_id",
                principalTable: "drivers",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_buses_routes_route_id",
                table: "buses",
                column: "route_id",
                principalTable: "routes",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_students_buses_bus_id",
                table: "students",
                column: "bus_id",
                principalTable: "buses",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_students_parents_parent_id",
                table: "students",
                column: "parent_id",
                principalTable: "parents",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_boarding_events_drivers_driver_id",
                table: "boarding_events");

            migrationBuilder.DropForeignKey(
                name: "FK_buses_drivers_driver_id",
                table: "buses");

            migrationBuilder.DropForeignKey(
                name: "FK_buses_routes_route_id",
                table: "buses");

            migrationBuilder.DropForeignKey(
                name: "FK_students_buses_bus_id",
                table: "students");

            migrationBuilder.DropForeignKey(
                name: "FK_students_parents_parent_id",
                table: "students");

            migrationBuilder.DropTable(
                name: "parent_notifications");

            migrationBuilder.DropTable(
                name: "scan_audit_logs");

            migrationBuilder.DropIndex(
                name: "ix_students_barcode_token_hash",
                table: "students");

            migrationBuilder.DropIndex(
                name: "ix_students_bus_id",
                table: "students");

            migrationBuilder.DropIndex(
                name: "ix_students_parent_id",
                table: "students");

            migrationBuilder.DropIndex(
                name: "IX_buses_driver_id",
                table: "buses");

            migrationBuilder.DropIndex(
                name: "IX_buses_route_id",
                table: "buses");

            migrationBuilder.DropIndex(
                name: "IX_boarding_events_driver_id",
                table: "boarding_events");

            migrationBuilder.DropIndex(
                name: "ix_boarding_events_unique_barcode_trip_student_event",
                table: "boarding_events");

            migrationBuilder.DropColumn(
                name: "barcode_token_encrypted",
                table: "students");

            migrationBuilder.DropColumn(
                name: "barcode_token_expires_at",
                table: "students");

            migrationBuilder.DropColumn(
                name: "barcode_token_hash",
                table: "students");

            migrationBuilder.DropColumn(
                name: "barcode_token_issued_at",
                table: "students");

            migrationBuilder.DropColumn(
                name: "bus_id",
                table: "students");

            migrationBuilder.DropColumn(
                name: "is_barcode_token_revoked",
                table: "students");

            migrationBuilder.DropColumn(
                name: "parent_id",
                table: "students");

            migrationBuilder.DropColumn(
                name: "roll_number",
                table: "students");

            migrationBuilder.DropColumn(
                name: "status",
                table: "students");

            migrationBuilder.DropColumn(
                name: "email",
                table: "parents");

            migrationBuilder.DropColumn(
                name: "full_name",
                table: "parents");

            migrationBuilder.DropColumn(
                name: "phone",
                table: "parents");

            migrationBuilder.DropColumn(
                name: "driver_id",
                table: "buses");

            migrationBuilder.DropColumn(
                name: "route_id",
                table: "buses");

            migrationBuilder.DropColumn(
                name: "status",
                table: "buses");

            migrationBuilder.DropColumn(
                name: "device_id",
                table: "boarding_events");

            migrationBuilder.DropColumn(
                name: "driver_id",
                table: "boarding_events");

            migrationBuilder.DropColumn(
                name: "event_type",
                table: "boarding_events");

            migrationBuilder.DropColumn(
                name: "scan_status",
                table: "boarding_events");

            migrationBuilder.DropColumn(
                name: "verification_method",
                table: "boarding_events");

            migrationBuilder.AlterColumn<Guid>(
                name: "rfid_device_id",
                table: "boarding_events",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "rfid_card_id",
                table: "boarding_events",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
