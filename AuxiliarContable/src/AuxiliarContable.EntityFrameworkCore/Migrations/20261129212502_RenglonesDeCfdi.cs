using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuxiliarContable.Migrations
{
    /// <inheritdoc />
    public partial class RenglonesDeCfdi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "RenglonesLeidosUtc",
                table: "AppDocumentos",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AppRenglonesDeCfdi",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizacionId = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentoId = table.Column<Guid>(type: "uuid", nullable: false),
                    Uuid = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: true),
                    Fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    TipoDeComprobante = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    EmisorRfc = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: false),
                    EmisorNombre = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    ReceptorRfc = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: false),
                    Moneda = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                    TipoDeCambio = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    ClaveProdServ = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    ClaveUnidad = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                    Unidad = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Descripcion = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Cantidad = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    ValorUnitario = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    Importe = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Descuento = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppRenglonesDeCfdi", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppRenglonesDeCfdi_ClaveProdServ_ClaveUnidad_Fecha",
                table: "AppRenglonesDeCfdi",
                columns: new[] { "ClaveProdServ", "ClaveUnidad", "Fecha" });

            migrationBuilder.CreateIndex(
                name: "IX_AppRenglonesDeCfdi_DocumentoId",
                table: "AppRenglonesDeCfdi",
                column: "DocumentoId");

            migrationBuilder.CreateIndex(
                name: "IX_AppRenglonesDeCfdi_OrganizacionId_EmisorRfc",
                table: "AppRenglonesDeCfdi",
                columns: new[] { "OrganizacionId", "EmisorRfc" });

            migrationBuilder.CreateIndex(
                name: "IX_AppRenglonesDeCfdi_OrganizacionId_ReceptorRfc_Fecha",
                table: "AppRenglonesDeCfdi",
                columns: new[] { "OrganizacionId", "ReceptorRfc", "Fecha" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppRenglonesDeCfdi");

            migrationBuilder.DropColumn(
                name: "RenglonesLeidosUtc",
                table: "AppDocumentos");
        }
    }
}
