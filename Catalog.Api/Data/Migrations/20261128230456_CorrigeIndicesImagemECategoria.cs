using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Catalog.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class CorrigeIndicesImagemECategoria : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_categoria_nome",
                table: "imagem");

            migrationBuilder.DropIndex(
                name: "IX_categoria_categoria_pai",
                table: "categoria");

            migrationBuilder.CreateIndex(
                name: "IX_imagem_produto_Id",
                table: "imagem",
                column: "produto_Id");

            migrationBuilder.CreateIndex(
                name: "IX_categoria_pai_nome",
                table: "categoria",
                columns: new[] { "categoria_pai", "nome" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_imagem_produto_Id",
                table: "imagem");

            migrationBuilder.DropIndex(
                name: "IX_categoria_pai_nome",
                table: "categoria");

            migrationBuilder.CreateIndex(
                name: "IX_categoria_nome",
                table: "imagem",
                column: "produto_Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_categoria_categoria_pai",
                table: "categoria",
                column: "categoria_pai");
        }
    }
}
