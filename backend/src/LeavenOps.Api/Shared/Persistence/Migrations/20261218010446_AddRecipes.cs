using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LeavenOps.Api.Shared.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRecipes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "ingredients_cost",
                table: "product_movements",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "recipe_id",
                table: "product_movements",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "recipes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    yield_pieces = table.Column<int>(type: "integer", nullable: false),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    retired_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_by_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_recipes", x => x.id);
                    table.CheckConstraint("ck_recipes_version", "version >= 1");
                    table.CheckConstraint("ck_recipes_yield", "yield_pieces >= 1");
                    table.ForeignKey(
                        name: "fk_recipes_products_product_id",
                        column: x => x.product_id,
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_recipes_users_created_by_id",
                        column: x => x.created_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "recipe_items",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    recipe_id = table.Column<Guid>(type: "uuid", nullable: false),
                    line_number = table.Column<int>(type: "integer", nullable: false),
                    ingredient_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quantity = table.Column<decimal>(type: "numeric(16,6)", precision: 16, scale: 6, nullable: false),
                    unit_id = table.Column<Guid>(type: "uuid", nullable: false),
                    base_quantity = table.Column<decimal>(type: "numeric(16,6)", precision: 16, scale: 6, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_recipe_items", x => x.id);
                    table.CheckConstraint("ck_recipe_items_base_quantity", "base_quantity > 0");
                    table.CheckConstraint("ck_recipe_items_quantity", "quantity > 0");
                    table.ForeignKey(
                        name: "fk_recipe_items_ingredients_ingredient_id",
                        column: x => x.ingredient_id,
                        principalTable: "ingredients",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_recipe_items_recipes_recipe_id",
                        column: x => x.recipe_id,
                        principalTable: "recipes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_recipe_items_units_unit_id",
                        column: x => x.unit_id,
                        principalTable: "units",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_product_movements_recipe_id",
                table: "product_movements",
                column: "recipe_id");

            migrationBuilder.CreateIndex(
                name: "ix_recipe_items_ingredient_id",
                table: "recipe_items",
                column: "ingredient_id");

            migrationBuilder.CreateIndex(
                name: "ix_recipe_items_recipe_id_ingredient_id",
                table: "recipe_items",
                columns: new[] { "recipe_id", "ingredient_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_recipe_items_recipe_id_line_number",
                table: "recipe_items",
                columns: new[] { "recipe_id", "line_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_recipe_items_unit_id",
                table: "recipe_items",
                column: "unit_id");

            migrationBuilder.CreateIndex(
                name: "ix_recipes_created_by_id",
                table: "recipes",
                column: "created_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_recipes_current",
                table: "recipes",
                column: "product_id",
                unique: true,
                filter: "retired_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_recipes_product_id_version",
                table: "recipes",
                columns: new[] { "product_id", "version" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_product_movements_recipes_recipe_id",
                table: "product_movements",
                column: "recipe_id",
                principalTable: "recipes",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_product_movements_recipes_recipe_id",
                table: "product_movements");

            migrationBuilder.DropTable(
                name: "recipe_items");

            migrationBuilder.DropTable(
                name: "recipes");

            migrationBuilder.DropIndex(
                name: "ix_product_movements_recipe_id",
                table: "product_movements");

            migrationBuilder.DropColumn(
                name: "ingredients_cost",
                table: "product_movements");

            migrationBuilder.DropColumn(
                name: "recipe_id",
                table: "product_movements");
        }
    }
}
