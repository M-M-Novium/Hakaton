using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TapNi.Api.Infrastructure.Persistence.Migrations;

/// <summary>
/// Treća migracija (mvp-flow-a grupa 3): obrasci i procesi dobijaju vreme izmene i brisanje bez uklanjanja reda
/// (<c>deleted_at</c>), da obrisan obrazac ili proces ne obori podneske koji još čekaju na šalteru. Procesi dobijaju i
/// vreme nastanka; naziv procesa je jedinstven samo među procesima koji nisu obrisani.
/// </summary>
public partial class _20261129014449_TemplatesAndProcesses : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_processes_institution_id_name",
            table: "processes");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "created_at",
            table: "processes",
            type: "timestamp with time zone",
            nullable: false,
            defaultValueSql: "now()");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "deleted_at",
            table: "processes",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "updated_at",
            table: "processes",
            type: "timestamp with time zone",
            nullable: false,
            defaultValueSql: "now()");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "deleted_at",
            table: "form_templates",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "updated_at",
            table: "form_templates",
            type: "timestamp with time zone",
            nullable: false,
            defaultValueSql: "now()");

        migrationBuilder.CreateIndex(
            name: "ix_processes_institution_id_name",
            table: "processes",
            columns: new[] { "institution_id", "name" },
            unique: true,
            filter: "deleted_at IS NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_processes_institution_id_name",
            table: "processes");

        migrationBuilder.DropColumn(
            name: "created_at",
            table: "processes");

        migrationBuilder.DropColumn(
            name: "deleted_at",
            table: "processes");

        migrationBuilder.DropColumn(
            name: "updated_at",
            table: "processes");

        migrationBuilder.DropColumn(
            name: "deleted_at",
            table: "form_templates");

        migrationBuilder.DropColumn(
            name: "updated_at",
            table: "form_templates");

        migrationBuilder.CreateIndex(
            name: "ix_processes_institution_id_name",
            table: "processes",
            columns: new[] { "institution_id", "name" },
            unique: true);
    }
}
