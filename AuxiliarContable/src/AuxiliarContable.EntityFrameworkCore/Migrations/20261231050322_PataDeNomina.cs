using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuxiliarContable.Migrations
{
    /// <inheritdoc />
    public partial class PataDeNomina : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "NominaDocumentoId",
                table: "AppOperaciones",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "NominaEstado",
                table: "AppOperaciones",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "NominaMotivo",
                table: "AppOperaciones",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "NominaDocumentoId",
                table: "AppOperaciones");

            migrationBuilder.DropColumn(
                name: "NominaEstado",
                table: "AppOperaciones");

            migrationBuilder.DropColumn(
                name: "NominaMotivo",
                table: "AppOperaciones");
        }
    }
}
