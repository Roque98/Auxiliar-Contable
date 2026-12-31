using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuxiliarContable.Migrations
{
    /// <inheritdoc />
    public partial class Entes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AppEntes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizacionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Rfc = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: false),
                    Nombre = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    NombreComercial = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    Regimen = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    CodigoPostal = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: true),
                    Domicilio = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Actividad = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    LigaDeFacturacion = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Notas = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Origen = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ConstanciaLeidaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExtraProperties = table.Column<string>(type: "text", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppEntes", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppEntes_OrganizacionId_Rfc",
                table: "AppEntes",
                columns: new[] { "OrganizacionId", "Rfc" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppEntes");
        }
    }
}
