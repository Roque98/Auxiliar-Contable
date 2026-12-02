using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuxiliarContable.Migrations
{
    /// <inheritdoc />
    public partial class SellosYAccesoACredenciales : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Autorizados",
                table: "AppCredencialesDeClientes",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "AppSellosDigitales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizacionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Nombre = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    CerCifrado = table.Column<byte[]>(type: "bytea", nullable: false),
                    KeyCifrado = table.Column<byte[]>(type: "bytea", nullable: false),
                    ContrasenaCifrada = table.Column<byte[]>(type: "bytea", nullable: false),
                    Rfc = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: true),
                    NumeroDeCertificado = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    VigenteDesdeUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    VigenteHastaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExtraProperties = table.Column<string>(type: "text", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppSellosDigitales", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppSellosDigitales_OrganizacionId",
                table: "AppSellosDigitales",
                column: "OrganizacionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppSellosDigitales");

            migrationBuilder.DropColumn(
                name: "Autorizados",
                table: "AppCredencialesDeClientes");
        }
    }
}
