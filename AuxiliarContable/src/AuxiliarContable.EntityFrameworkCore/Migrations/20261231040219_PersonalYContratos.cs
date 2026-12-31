using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuxiliarContable.Migrations
{
    /// <inheritdoc />
    public partial class PersonalYContratos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Area",
                table: "AppTrabajadores",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Domicilio",
                table: "AppTrabajadores",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FinDelContrato",
                table: "AppTrabajadores",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Puesto",
                table: "AppTrabajadores",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TipoDeContrato",
                table: "AppTrabajadores",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AppCandidatos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizacionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Nombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Curp = table.Column<string>(type: "character varying(18)", maxLength: 18, nullable: true),
                    Rfc = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: true),
                    Puesto = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Area = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Telefono = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    Domicilio = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Notas = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    ExtraProperties = table.Column<string>(type: "text", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppCandidatos", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AppContratos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizacionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Titulo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Contraparte = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Clase = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Rfc = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: true),
                    NombreDeLaContraparte = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    TrabajadorId = table.Column<Guid>(type: "uuid", nullable: true),
                    Inicio = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Fin = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Monto = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    Periodicidad = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    DocumentoId = table.Column<Guid>(type: "uuid", nullable: true),
                    Notas = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    ExtraProperties = table.Column<string>(type: "text", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppContratos", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppCandidatos_OrganizacionId",
                table: "AppCandidatos",
                column: "OrganizacionId");

            migrationBuilder.CreateIndex(
                name: "IX_AppContratos_OrganizacionId_Rfc",
                table: "AppContratos",
                columns: new[] { "OrganizacionId", "Rfc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppCandidatos");

            migrationBuilder.DropTable(
                name: "AppContratos");

            migrationBuilder.DropColumn(
                name: "Area",
                table: "AppTrabajadores");

            migrationBuilder.DropColumn(
                name: "Domicilio",
                table: "AppTrabajadores");

            migrationBuilder.DropColumn(
                name: "FinDelContrato",
                table: "AppTrabajadores");

            migrationBuilder.DropColumn(
                name: "Puesto",
                table: "AppTrabajadores");

            migrationBuilder.DropColumn(
                name: "TipoDeContrato",
                table: "AppTrabajadores");
        }
    }
}
