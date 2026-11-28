using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TapNi.Api.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261128194118_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "institutions",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                slug = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_institutions", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "desks",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                institution_id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                desk_key_hash = table.Column<byte[]>(type: "bytea", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_desks", x => x.id);
                table.ForeignKey(
                    name: "fk_desks_institutions_institution_id",
                    column: x => x.institution_id,
                    principalTable: "institutions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "form_packages",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                institution_id = table.Column<Guid>(type: "uuid", nullable: false),
                service_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                required_fields = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'[]'::jsonb")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_form_packages", x => x.id);
                table.ForeignKey(
                    name: "fk_form_packages_institutions_institution_id",
                    column: x => x.institution_id,
                    principalTable: "institutions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "form_templates",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                institution_id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                type = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                original_file = table.Column<byte[]>(type: "bytea", nullable: false),
                analysis_result = table.Column<string>(type: "jsonb", nullable: true),
                analyzer_version = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_form_templates", x => x.id);
                table.CheckConstraint("ck_form_templates_type", "type IN ('pdf')");
                table.ForeignKey(
                    name: "fk_form_templates_institutions_institution_id",
                    column: x => x.institution_id,
                    principalTable: "institutions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "users",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                institution_id = table.Column<Guid>(type: "uuid", nullable: false),
                username = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                display_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                password_hash = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                role = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                desk_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_users", x => x.id);
                table.CheckConstraint("ck_users_clerk_has_desk", "role <> 'clerk' OR desk_id IS NOT NULL");
                table.CheckConstraint("ck_users_role", "role IN ('clerk', 'admin')");
                table.ForeignKey(
                    name: "fk_users_desks_desk_id",
                    column: x => x.desk_id,
                    principalTable: "desks",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_users_institutions_institution_id",
                    column: x => x.institution_id,
                    principalTable: "institutions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "sessions",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                desk_id = table.Column<Guid>(type: "uuid", nullable: false),
                package_id = table.Column<Guid>(type: "uuid", nullable: false),
                status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                public_key = table.Column<byte[]>(type: "bytea", nullable: true),
                private_key = table.Column<byte[]>(type: "bytea", nullable: true),
                token_hash = table.Column<byte[]>(type: "bytea", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_sessions", x => x.id);
                table.CheckConstraint("ck_sessions_status", "status IN ('waiting', 'received', 'printed', 'expired')");
                table.ForeignKey(
                    name: "fk_sessions_desks_desk_id",
                    column: x => x.desk_id,
                    principalTable: "desks",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_sessions_form_packages_package_id",
                    column: x => x.package_id,
                    principalTable: "form_packages",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "form_package_templates",
            columns: table => new
            {
                package_id = table.Column<Guid>(type: "uuid", nullable: false),
                template_id = table.Column<Guid>(type: "uuid", nullable: false),
                position = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_form_package_templates", x => new { x.package_id, x.template_id });
                table.ForeignKey(
                    name: "fk_form_package_templates_form_packages_package_id",
                    column: x => x.package_id,
                    principalTable: "form_packages",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_form_package_templates_form_templates_template_id",
                    column: x => x.template_id,
                    principalTable: "form_templates",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "submissions",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                session_id = table.Column<Guid>(type: "uuid", nullable: false),
                data = table.Column<string>(type: "jsonb", nullable: false),
                filled_document = table.Column<byte[]>(type: "bytea", nullable: true),
                received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                delete_after = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_submissions", x => x.id);
                table.ForeignKey(
                    name: "fk_submissions_sessions_session_id",
                    column: x => x.session_id,
                    principalTable: "sessions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_desks_desk_key_hash",
            table: "desks",
            column: "desk_key_hash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_desks_institution_id_name",
            table: "desks",
            columns: new[] { "institution_id", "name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_form_package_templates_template_id",
            table: "form_package_templates",
            column: "template_id");

        migrationBuilder.CreateIndex(
            name: "ix_form_packages_institution_id_service_name",
            table: "form_packages",
            columns: new[] { "institution_id", "service_name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_form_templates_institution_id",
            table: "form_templates",
            column: "institution_id");

        migrationBuilder.CreateIndex(
            name: "ix_institutions_slug",
            table: "institutions",
            column: "slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_sessions_desk_id_status",
            table: "sessions",
            columns: new[] { "desk_id", "status" });

        migrationBuilder.CreateIndex(
            name: "ix_sessions_package_id",
            table: "sessions",
            column: "package_id");

        migrationBuilder.CreateIndex(
            name: "ix_submissions_delete_after",
            table: "submissions",
            column: "delete_after");

        migrationBuilder.CreateIndex(
            name: "ix_submissions_session_id",
            table: "submissions",
            column: "session_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_users_desk_id",
            table: "users",
            column: "desk_id");

        migrationBuilder.CreateIndex(
            name: "ix_users_institution_id",
            table: "users",
            column: "institution_id");

        migrationBuilder.CreateIndex(
            name: "ix_users_username",
            table: "users",
            column: "username",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "form_package_templates");

        migrationBuilder.DropTable(
            name: "submissions");

        migrationBuilder.DropTable(
            name: "users");

        migrationBuilder.DropTable(
            name: "form_templates");

        migrationBuilder.DropTable(
            name: "sessions");

        migrationBuilder.DropTable(
            name: "desks");

        migrationBuilder.DropTable(
            name: "form_packages");

        migrationBuilder.DropTable(
            name: "institutions");
    }
}
