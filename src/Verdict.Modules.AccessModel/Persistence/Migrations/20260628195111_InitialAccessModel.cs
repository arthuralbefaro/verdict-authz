using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Verdict.Modules.AccessModel.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialAccessModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "access_model");

            migrationBuilder.CreateTable(
                name: "assignments",
                schema: "access_model",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    subject_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_assignments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "permissions",
                schema: "access_model",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    Action = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_permissions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "role_permissions",
                schema: "access_model",
                columns: table => new
                {
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                    PermissionId = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_role_permissions", x => new { x.RoleId, x.PermissionId });
                });

            migrationBuilder.CreateTable(
                name: "roles",
                schema: "access_model",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_roles", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_assignments_tenant_id_subject_id_RoleId",
                schema: "access_model",
                table: "assignments",
                columns: new[] { "tenant_id", "subject_id", "RoleId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_permissions_tenant_id_Action_ResourceType",
                schema: "access_model",
                table: "permissions",
                columns: new[] { "tenant_id", "Action", "ResourceType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_roles_tenant_id_Name",
                schema: "access_model",
                table: "roles",
                columns: new[] { "tenant_id", "Name" },
                unique: true);

            foreach (var table in new[] { "roles", "permissions", "role_permissions", "assignments" })
            {
                migrationBuilder.Sql($@"
ALTER TABLE access_model.{table} ENABLE ROW LEVEL SECURITY;
ALTER TABLE access_model.{table} FORCE ROW LEVEL SECURITY;
CREATE POLICY tenant_isolation ON access_model.{table}
    USING (tenant_id = NULLIF(current_setting('verdict.tenant_id', true), '')::uuid)
    WITH CHECK (tenant_id = NULLIF(current_setting('verdict.tenant_id', true), '')::uuid);");
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "assignments",
                schema: "access_model");

            migrationBuilder.DropTable(
                name: "permissions",
                schema: "access_model");

            migrationBuilder.DropTable(
                name: "role_permissions",
                schema: "access_model");

            migrationBuilder.DropTable(
                name: "roles",
                schema: "access_model");
        }
    }
}
