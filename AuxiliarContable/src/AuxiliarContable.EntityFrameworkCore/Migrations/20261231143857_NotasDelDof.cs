using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AuxiliarContable.Migrations
{
    /// <inheritdoc />
    public partial class NotasDelDof : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AppNotasDelDof",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CodNota = table.Column<int>(type: "integer", nullable: false),
                    Fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    Edicion = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Organismo = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Titulo = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    Materia = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Accion = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Relevancia = table.Column<int>(type: "integer", nullable: false),
                    Leyes = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    Motivo = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ExtraProperties = table.Column<string>(type: "text", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppNotasDelDof", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppNotasDelDof_CodNota",
                table: "AppNotasDelDof",
                column: "CodNota",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppNotasDelDof_Fecha_Relevancia",
                table: "AppNotasDelDof",
                columns: new[] { "Fecha", "Relevancia" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppNotasDelDof");
        }
    }
}
