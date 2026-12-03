using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolTrack.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStudentStopOverrides : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "student_stop_overrides",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    requested_by_parent_id = table.Column<Guid>(type: "uuid", nullable: false),
                    shift = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    service_date = table.Column<DateOnly>(type: "date", nullable: false),
                    original_bus_id = table.Column<Guid>(type: "uuid", nullable: false),
                    original_stop_id = table.Column<Guid>(type: "uuid", nullable: true),
                    target_bus_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_route_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_stop_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stop_name_snapshot = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    stop_sequence_snapshot = table.Column<int>(type: "integer", nullable: false),
                    stop_latitude_snapshot = table.Column<decimal>(type: "numeric(10,7)", precision: 10, scale: 7, nullable: false),
                    stop_longitude_snapshot = table.Column<decimal>(type: "numeric(10,7)", precision: 10, scale: 7, nullable: false),
                    reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    school_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_student_stop_overrides", x => x.id);
                    table.ForeignKey(
                        name: "FK_student_stop_overrides_buses_original_bus_id",
                        column: x => x.original_bus_id,
                        principalTable: "buses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_student_stop_overrides_buses_target_bus_id",
                        column: x => x.target_bus_id,
                        principalTable: "buses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_student_stop_overrides_parents_requested_by_parent_id",
                        column: x => x.requested_by_parent_id,
                        principalTable: "parents",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_student_stop_overrides_route_stops_target_stop_id",
                        column: x => x.target_stop_id,
                        principalTable: "route_stops",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_student_stop_overrides_routes_target_route_id",
                        column: x => x.target_route_id,
                        principalTable: "routes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_student_stop_overrides_students_student_id",
                        column: x => x.student_id,
                        principalTable: "students",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_student_stop_overrides_original_bus_id",
                table: "student_stop_overrides",
                column: "original_bus_id");

            migrationBuilder.CreateIndex(
                name: "IX_student_stop_overrides_requested_by_parent_id",
                table: "student_stop_overrides",
                column: "requested_by_parent_id");

            migrationBuilder.CreateIndex(
                name: "IX_student_stop_overrides_student_id",
                table: "student_stop_overrides",
                column: "student_id");

            migrationBuilder.CreateIndex(
                name: "ix_student_stop_overrides_student_shift",
                table: "student_stop_overrides",
                columns: new[] { "school_id", "student_id", "service_date", "shift", "is_active" });

            migrationBuilder.CreateIndex(
                name: "IX_student_stop_overrides_target_bus_id",
                table: "student_stop_overrides",
                column: "target_bus_id");

            migrationBuilder.CreateIndex(
                name: "ix_student_stop_overrides_target_bus_shift",
                table: "student_stop_overrides",
                columns: new[] { "school_id", "target_bus_id", "service_date", "shift", "is_active" });

            migrationBuilder.CreateIndex(
                name: "IX_student_stop_overrides_target_route_id",
                table: "student_stop_overrides",
                column: "target_route_id");

            migrationBuilder.CreateIndex(
                name: "IX_student_stop_overrides_target_stop_id",
                table: "student_stop_overrides",
                column: "target_stop_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "student_stop_overrides");
        }
    }
}
