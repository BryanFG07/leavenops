using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LeavenOps.Api.Shared.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRecipeConsumption : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_inventory_movements_source_type_source_id_type",
                table: "inventory_movements");

            migrationBuilder.DropCheckConstraint(
                name: "ck_inventory_movements_source",
                table: "inventory_movements");

            migrationBuilder.DropCheckConstraint(
                name: "ck_inventory_movements_type",
                table: "inventory_movements");

            migrationBuilder.CreateIndex(
                name: "ix_inventory_movements_source",
                table: "inventory_movements",
                columns: new[] { "source_type", "source_id", "type", "ingredient_id" },
                unique: true,
                filter: "source_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_inventory_movements_source",
                table: "inventory_movements",
                sql: "source_type IN ('purchase_item', 'stock_count_item', 'manual', 'product_movement')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_inventory_movements_type",
                table: "inventory_movements",
                sql: "type IN ('opening', 'purchase', 'count_consumption', 'count_surplus', 'waste', 'adjustment', 'reversal', 'production')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_inventory_movements_source",
                table: "inventory_movements");

            migrationBuilder.DropCheckConstraint(
                name: "ck_inventory_movements_source",
                table: "inventory_movements");

            migrationBuilder.DropCheckConstraint(
                name: "ck_inventory_movements_type",
                table: "inventory_movements");

            migrationBuilder.CreateIndex(
                name: "ix_inventory_movements_source_type_source_id_type",
                table: "inventory_movements",
                columns: new[] { "source_type", "source_id", "type" },
                unique: true,
                filter: "source_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_inventory_movements_source",
                table: "inventory_movements",
                sql: "source_type IN ('purchase_item', 'stock_count_item', 'manual')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_inventory_movements_type",
                table: "inventory_movements",
                sql: "type IN ('opening', 'purchase', 'count_consumption', 'count_surplus', 'waste', 'adjustment', 'reversal')");
        }
    }
}
