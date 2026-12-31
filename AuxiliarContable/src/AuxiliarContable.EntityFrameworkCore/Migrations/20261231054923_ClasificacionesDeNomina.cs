using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuxiliarContable.Migrations
{
    /// <inheritdoc />
    public partial class ClasificacionesDeNomina : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AppClasificacionesDeNomina",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizacionId = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentoId = table.Column<Guid>(type: "uuid", nullable: false),
                    TrabajadorId = table.Column<Guid>(type: "uuid", nullable: true),
                    Materia = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Detalle = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Periodo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    Fundamento = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                    Origen = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Nota = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ExtraProperties = table.Column<string>(type: "text", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppClasificacionesDeNomina", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppClasificacionesDeNomina_OrganizacionId_DocumentoId",
                table: "AppClasificacionesDeNomina",
                columns: new[] { "OrganizacionId", "DocumentoId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppClasificacionesDeNomina");
        }
    }
}
