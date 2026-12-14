using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SchoolTrack.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGpsCoordinatesAndRouteOptimization : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "latitude",
                table: "schools",
                type: "numeric(10,7)",
                precision: 10,
                scale: 7,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "longitude",
                table: "schools",
                type: "numeric(10,7)",
                precision: 10,
                scale: 7,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "pickup_latitude",
                table: "parents",
                type: "numeric(10,7)",
                precision: 10,
                scale: 7,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "pickup_location_label",
                table: "parents",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "pickup_location_updated_at",
                table: "parents",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "pickup_longitude",
                table: "parents",
                type: "numeric(10,7)",
                precision: 10,
                scale: 7,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "route_optimization_proposals",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    shift = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    objective_mode = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    allow_cross_bus_transfer = table.Column<bool>(type: "boolean", nullable: false),
                    enforce_strict_capacity = table.Column<bool>(type: "boolean", nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    proposal_json = table.Column<string>(type: "text", nullable: false),
                    total_fleet_duration_minutes = table.Column<double>(type: "double precision", nullable: false),
                    total_fleet_distance_km = table.Column<double>(type: "double precision", nullable: false),
                    transfers_count = table.Column<int>(type: "integer", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    approved_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    approved_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    school_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_route_optimization_proposals", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_route_optimization_proposals_school_status",
                table: "route_optimization_proposals",
                columns: new[] { "school_id", "status", "created_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "route_optimization_proposals");

            migrationBuilder.DropColumn(
                name: "latitude",
                table: "schools");

            migrationBuilder.DropColumn(
                name: "longitude",
                table: "schools");

            migrationBuilder.DropColumn(
                name: "pickup_latitude",
                table: "parents");

            migrationBuilder.DropColumn(
                name: "pickup_location_label",
                table: "parents");

            migrationBuilder.DropColumn(
                name: "pickup_location_updated_at",
                table: "parents");

            migrationBuilder.DropColumn(
                name: "pickup_longitude",
                table: "parents");
        }
    }
}
