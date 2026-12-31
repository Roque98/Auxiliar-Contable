using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuxiliarContable.Migrations
{
    /// <inheritdoc />
    public partial class RevisionesDeBancos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AppRevisionesDeBancos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizacionId = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentoId = table.Column<Guid>(type: "uuid", nullable: false),
                    Clase = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    TipoDeCuenta = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    Banco = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    Terminacion = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: true),
                    PeriodoInicial = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    PeriodoFinal = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    SaldoInicial = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    SaldoFinal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    Intereses = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    PagoParaNoGenerarIntereses = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    Signo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    MovimientosJson = table.Column<string>(type: "text", nullable: true),
                    Correcciones = table.Column<int>(type: "integer", nullable: false),
                    Confirmada = table.Column<bool>(type: "boolean", nullable: false),
                    ConfirmadaUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExtraProperties = table.Column<string>(type: "text", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppRevisionesDeBancos", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppRevisionesDeBancos_OrganizacionId_DocumentoId",
                table: "AppRevisionesDeBancos",
                columns: new[] { "OrganizacionId", "DocumentoId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppRevisionesDeBancos");
        }
    }
}
