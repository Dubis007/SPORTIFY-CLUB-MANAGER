using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace Sportify.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AgentesInteligentes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AgenteEventos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    Agente = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false),
                    Tipo = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false),
                    Entidad = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false),
                    EntidadId = table.Column<int>(type: "int", nullable: true),
                    Mensaje = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AgenteEventos", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PropuestasAgente",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    UsuarioId = table.Column<int>(type: "int", nullable: false),
                    MembresiaId = table.Column<int>(type: "int", nullable: true),
                    Accion = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false),
                    Prioridad = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    Justificacion = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: false),
                    Modo = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    Estado = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false),
                    DecididoPorId = table.Column<int>(type: "int", nullable: true),
                    DecididoEn = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PropuestasAgente", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PropuestasAgente_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_AgenteEventos_Agente_Tipo_EntidadId",
                table: "AgenteEventos",
                columns: new[] { "Agente", "Tipo", "EntidadId" });

            migrationBuilder.CreateIndex(
                name: "IX_PropuestasAgente_UsuarioId",
                table: "PropuestasAgente",
                column: "UsuarioId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AgenteEventos");

            migrationBuilder.DropTable(
                name: "PropuestasAgente");

        }
    }
}
