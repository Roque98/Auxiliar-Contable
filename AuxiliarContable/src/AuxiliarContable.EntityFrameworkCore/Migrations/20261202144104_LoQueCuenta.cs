using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuxiliarContable.Migrations
{
    /// <inheritdoc />
    public partial class LoQueCuenta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Texto",
                table: "AppAcercaDeLosNegocios",
                type: "character varying(8000)",
                maxLength: 8000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(4000)",
                oldMaxLength: 4000);

            migrationBuilder.CreateTable(
                name: "AppLoQueCuentan",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizacionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Tema = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Titulo = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Rfc = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: true),
                    Texto = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    RevisionPedida = table.Column<bool>(type: "boolean", nullable: false),
                    Revision = table.Column<string>(type: "character varying(1500)", maxLength: 1500, nullable: true),
                    Clasificacion = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Cuenta = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    RevisadaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ErrorDeRevision = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Intentos = table.Column<int>(type: "integer", nullable: false),
                    ExtraProperties = table.Column<string>(type: "text", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppLoQueCuentan", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppLoQueCuentan_OrganizacionId_Tema",
                table: "AppLoQueCuentan",
                columns: new[] { "OrganizacionId", "Tema" });

            migrationBuilder.CreateIndex(
                name: "IX_AppLoQueCuentan_RevisionPedida",
                table: "AppLoQueCuentan",
                column: "RevisionPedida");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppLoQueCuentan");

            migrationBuilder.AlterColumn<string>(
                name: "Texto",
                table: "AppAcercaDeLosNegocios",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(8000)",
                oldMaxLength: 8000);
        }
    }
}
