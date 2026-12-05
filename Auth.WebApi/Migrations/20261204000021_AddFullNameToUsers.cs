using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Auth.WebApi.Migrations
{
    /// <inheritdoc />
    public partial class AddFullNameToUsers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FullName",
                table: "AspNetUsers",
                type: "character varying(150)",
                maxLength: 150,
                nullable: false,
                defaultValue: "");

            // Backfill: usuários anteriores a esta migration usavam o UserName como "nome".
            // O login continua funcionando porque é por e-mail; LEFT respeita o limite de 150.
            migrationBuilder.Sql(
                """
                UPDATE "AspNetUsers"
                   SET "FullName" = LEFT(COALESCE("UserName", ''), 150)
                 WHERE "FullName" = '';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FullName",
                table: "AspNetUsers");
        }
    }
}
