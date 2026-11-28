using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TapNi.Api.Infrastructure.Persistence.Migrations;

/// <summary>
/// Druga migracija (bootstrap-architecture, task 4.12): šema po modelu iz TAPNI_SPEC.md 2.0, odeljak 5.2.
/// <c>form_packages</c> postaju <c>processes</c> + <c>process_templates</c>, <c>form_templates</c> dobija stanje i
/// mapiranje, <c>submissions</c> nov oblik uz <c>submission_documents</c>, a <c>sessions</c> se uklanja.
/// </summary>
/// <remarks>
/// Čuvaju se ustanove, šalteri i nalozi radnika. Pre izmena se brišu: nalozi koji nisu radnik sa šalterom (uloga
/// <c>admin</c> iz ranijeg seed-a), privremeni podnesci starog toka (nijedan kod ih nije upisivao, a podnesci ionako
/// žive najviše 24h) i, posredno, sesije i paketi. Postojeći obrasci prelaze u stanje <c>draft</c>, jer njihovo
/// mapiranje niko nije potvrdio.
/// </remarks>
public partial class _20261128231403_ProcessModel : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DELETE FROM submissions;");
        migrationBuilder.Sql("DELETE FROM users WHERE role <> 'clerk' OR desk_id IS NULL;");

        migrationBuilder.DropForeignKey(
            name: "fk_submissions_sessions_session_id",
            table: "submissions");

        migrationBuilder.DropTable(
            name: "form_package_templates");

        migrationBuilder.DropTable(
            name: "sessions");

        migrationBuilder.DropTable(
            name: "form_packages");

        migrationBuilder.DropCheckConstraint(
            name: "ck_users_clerk_has_desk",
            table: "users");

        migrationBuilder.DropCheckConstraint(
            name: "ck_users_role",
            table: "users");

        migrationBuilder.DropIndex(
            name: "ix_submissions_session_id",
            table: "submissions");

        migrationBuilder.DropCheckConstraint(
            name: "ck_form_templates_type",
            table: "form_templates");

        migrationBuilder.DropColumn(
            name: "filled_document",
            table: "submissions");

        migrationBuilder.RenameColumn(
            name: "session_id",
            table: "submissions",
            newName: "process_id");

        migrationBuilder.RenameColumn(
            name: "type",
            table: "form_templates",
            newName: "status");

        migrationBuilder.RenameColumn(
            name: "analysis_result",
            table: "form_templates",
            newName: "mapping");

        // Kolona type ('pdf') postaje status; ranija vrednost nema značenje stanja.
        migrationBuilder.Sql("UPDATE form_templates SET status = 'draft';");

        migrationBuilder.AlterColumn<Guid>(
            name: "desk_id",
            table: "users",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
            oldClrType: typeof(Guid),
            oldType: "uuid",
            oldNullable: true);

        migrationBuilder.AlterColumn<string>(
            name: "data",
            table: "submissions",
            type: "jsonb",
            nullable: true,
            oldClrType: typeof(string),
            oldType: "jsonb");

        migrationBuilder.AddColumn<Guid>(
            name: "desk_id",
            table: "submissions",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

        migrationBuilder.AddColumn<string>(
            name: "problems",
            table: "submissions",
            type: "jsonb",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "status",
            table: "submissions",
            type: "character varying(16)",
            maxLength: 16,
            nullable: false,
            defaultValue: "");

        migrationBuilder.CreateTable(
            name: "processes",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                institution_id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_processes", x => x.id);
                table.ForeignKey(
                    name: "fk_processes_institutions_institution_id",
                    column: x => x.institution_id,
                    principalTable: "institutions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "submission_documents",
            columns: table => new
            {
                submission_id = table.Column<Guid>(type: "uuid", nullable: false),
                template_id = table.Column<Guid>(type: "uuid", nullable: false),
                status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                file = table.Column<byte[]>(type: "bytea", nullable: true),
                error_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_submission_documents", x => new { x.submission_id, x.template_id });
                table.CheckConstraint("ck_submission_documents_file_only_ready", "status = 'ready' OR file IS NULL");
                table.CheckConstraint("ck_submission_documents_status", "status IN ('ready', 'failed')");
                table.ForeignKey(
                    name: "fk_submission_documents_form_templates_template_id",
                    column: x => x.template_id,
                    principalTable: "form_templates",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_submission_documents_submissions_submission_id",
                    column: x => x.submission_id,
                    principalTable: "submissions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "process_templates",
            columns: table => new
            {
                process_id = table.Column<Guid>(type: "uuid", nullable: false),
                template_id = table.Column<Guid>(type: "uuid", nullable: false),
                position = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_process_templates", x => new { x.process_id, x.template_id });
                table.ForeignKey(
                    name: "fk_process_templates_form_templates_template_id",
                    column: x => x.template_id,
                    principalTable: "form_templates",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_process_templates_processes_process_id",
                    column: x => x.process_id,
                    principalTable: "processes",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.AddCheckConstraint(
            name: "ck_users_role",
            table: "users",
            sql: "role IN ('clerk')");

        migrationBuilder.CreateIndex(
            name: "ix_submissions_desk_id_status",
            table: "submissions",
            columns: new[] { "desk_id", "status" });

        migrationBuilder.CreateIndex(
            name: "ix_submissions_process_id",
            table: "submissions",
            column: "process_id");

        migrationBuilder.AddCheckConstraint(
            name: "ck_submissions_data_only_received",
            table: "submissions",
            sql: "status = 'received' OR data IS NULL");

        migrationBuilder.AddCheckConstraint(
            name: "ck_submissions_status",
            table: "submissions",
            sql: "status IN ('received', 'rejected', 'closed')");

        migrationBuilder.AddCheckConstraint(
            name: "ck_form_templates_status",
            table: "form_templates",
            sql: "status IN ('draft', 'confirmed')");

        migrationBuilder.CreateIndex(
            name: "ix_process_templates_template_id",
            table: "process_templates",
            column: "template_id");

        migrationBuilder.CreateIndex(
            name: "ix_processes_institution_id_name",
            table: "processes",
            columns: new[] { "institution_id", "name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_submission_documents_template_id",
            table: "submission_documents",
            column: "template_id");

        migrationBuilder.AddForeignKey(
            name: "fk_submissions_desks_desk_id",
            table: "submissions",
            column: "desk_id",
            principalTable: "desks",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_submissions_processes_process_id",
            table: "submissions",
            column: "process_id",
            principalTable: "processes",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Podnesci novog oblika ne mogu da se vrate u stari (nema sesija); privremeni su, pa se brišu.
        migrationBuilder.Sql("DELETE FROM submission_documents;");
        migrationBuilder.Sql("DELETE FROM submissions;");

        migrationBuilder.DropForeignKey(
            name: "fk_submissions_desks_desk_id",
            table: "submissions");

        migrationBuilder.DropForeignKey(
            name: "fk_submissions_processes_process_id",
            table: "submissions");

        migrationBuilder.DropTable(
            name: "process_templates");

        migrationBuilder.DropTable(
            name: "submission_documents");

        migrationBuilder.DropTable(
            name: "processes");

        migrationBuilder.DropCheckConstraint(
            name: "ck_users_role",
            table: "users");

        migrationBuilder.DropIndex(
            name: "ix_submissions_desk_id_status",
            table: "submissions");

        migrationBuilder.DropIndex(
            name: "ix_submissions_process_id",
            table: "submissions");

        migrationBuilder.DropCheckConstraint(
            name: "ck_submissions_data_only_received",
            table: "submissions");

        migrationBuilder.DropCheckConstraint(
            name: "ck_submissions_status",
            table: "submissions");

        migrationBuilder.DropCheckConstraint(
            name: "ck_form_templates_status",
            table: "form_templates");

        migrationBuilder.DropColumn(
            name: "desk_id",
            table: "submissions");

        migrationBuilder.DropColumn(
            name: "problems",
            table: "submissions");

        migrationBuilder.DropColumn(
            name: "status",
            table: "submissions");

        migrationBuilder.RenameColumn(
            name: "process_id",
            table: "submissions",
            newName: "session_id");

        migrationBuilder.RenameColumn(
            name: "status",
            table: "form_templates",
            newName: "type");

        migrationBuilder.Sql("UPDATE form_templates SET type = 'pdf';");

        migrationBuilder.RenameColumn(
            name: "mapping",
            table: "form_templates",
            newName: "analysis_result");

        migrationBuilder.AlterColumn<Guid>(
            name: "desk_id",
            table: "users",
            type: "uuid",
            nullable: true,
            oldClrType: typeof(Guid),
            oldType: "uuid");

        migrationBuilder.AlterColumn<string>(
            name: "data",
            table: "submissions",
            type: "jsonb",
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "jsonb",
            oldNullable: true);

        migrationBuilder.AddColumn<byte[]>(
            name: "filled_document",
            table: "submissions",
            type: "bytea",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "form_packages",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                institution_id = table.Column<Guid>(type: "uuid", nullable: false),
                required_fields = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'[]'::jsonb"),
                service_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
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
            name: "sessions",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                desk_id = table.Column<Guid>(type: "uuid", nullable: false),
                package_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                private_key = table.Column<byte[]>(type: "bytea", nullable: true),
                public_key = table.Column<byte[]>(type: "bytea", nullable: true),
                status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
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

        migrationBuilder.AddCheckConstraint(
            name: "ck_users_clerk_has_desk",
            table: "users",
            sql: "role <> 'clerk' OR desk_id IS NOT NULL");

        migrationBuilder.AddCheckConstraint(
            name: "ck_users_role",
            table: "users",
            sql: "role IN ('clerk', 'admin')");

        migrationBuilder.CreateIndex(
            name: "ix_submissions_session_id",
            table: "submissions",
            column: "session_id",
            unique: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_form_templates_type",
            table: "form_templates",
            sql: "type IN ('pdf')");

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
            name: "ix_sessions_desk_id_status",
            table: "sessions",
            columns: new[] { "desk_id", "status" });

        migrationBuilder.CreateIndex(
            name: "ix_sessions_package_id",
            table: "sessions",
            column: "package_id");

        migrationBuilder.AddForeignKey(
            name: "fk_submissions_sessions_session_id",
            table: "submissions",
            column: "session_id",
            principalTable: "sessions",
            principalColumn: "id",
            onDelete: ReferentialAction.Cascade);
    }
}
