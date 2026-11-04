using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LeavenOps.Api.Shared.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddInventory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "average_cost",
                table: "ingredients",
                type: "numeric(18,6)",
                precision: 18,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "current_stock",
                table: "ingredients",
                type: "numeric(16,6)",
                precision: 16,
                scale: 6,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "inventory_movements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    ingredient_id = table.Column<Guid>(type: "uuid", nullable: false),
                    occurred_on = table.Column<DateOnly>(type: "date", nullable: false),
                    type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    quantity = table.Column<decimal>(type: "numeric(16,6)", precision: 16, scale: 6, nullable: false),
                    unit_cost = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false),
                    total_cost = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    source_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    source_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reverses_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    created_by_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_inventory_movements", x => x.id);
                    table.CheckConstraint("ck_inventory_movements_quantity", "quantity <> 0");
                    table.CheckConstraint("ck_inventory_movements_reversal", "(type = 'reversal') = (reverses_id IS NOT NULL)");
                    table.CheckConstraint("ck_inventory_movements_source", "source_type IN ('purchase_item', 'stock_count_item', 'manual')");
                    table.CheckConstraint("ck_inventory_movements_type", "type IN ('opening', 'purchase', 'count_consumption', 'count_surplus', 'waste', 'adjustment', 'reversal')");
                    table.CheckConstraint("ck_inventory_movements_unit_cost", "unit_cost >= 0");
                    table.ForeignKey(
                        name: "fk_inventory_movements_ingredients_ingredient_id",
                        column: x => x.ingredient_id,
                        principalTable: "ingredients",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_inventory_movements_inventory_movements_reverses_id",
                        column: x => x.reverses_id,
                        principalTable: "inventory_movements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_inventory_movements_users_created_by_id",
                        column: x => x.created_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "stock_counts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    counted_on = table.Column<DateOnly>(type: "date", nullable: false),
                    type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    idempotency_key = table.Column<Guid>(type: "uuid", nullable: false),
                    created_by_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stock_counts", x => x.id);
                    table.CheckConstraint("ck_stock_counts_type", "type IN ('opening', 'periodic')");
                    table.ForeignKey(
                        name: "fk_stock_counts_users_created_by_id",
                        column: x => x.created_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "stock_count_items",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    stock_count_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ingredient_id = table.Column<Guid>(type: "uuid", nullable: false),
                    expected_quantity = table.Column<decimal>(type: "numeric(16,6)", precision: 16, scale: 6, nullable: false),
                    counted_quantity = table.Column<decimal>(type: "numeric(16,6)", precision: 16, scale: 6, nullable: false),
                    difference = table.Column<decimal>(type: "numeric(16,6)", precision: 16, scale: 6, nullable: false),
                    unit_cost = table.Column<decimal>(type: "numeric(18,6)", precision: 18, scale: 6, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_stock_count_items", x => x.id);
                    table.CheckConstraint("ck_stock_count_items_counted", "counted_quantity >= 0");
                    table.ForeignKey(
                        name: "fk_stock_count_items_ingredients_ingredient_id",
                        column: x => x.ingredient_id,
                        principalTable: "ingredients",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_stock_count_items_stock_counts_stock_count_id",
                        column: x => x.stock_count_id,
                        principalTable: "stock_counts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_inventory_movements_created_by_id",
                table: "inventory_movements",
                column: "created_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_inventory_movements_ingredient_id_created_at",
                table: "inventory_movements",
                columns: new[] { "ingredient_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_inventory_movements_reverses_id",
                table: "inventory_movements",
                column: "reverses_id",
                unique: true,
                filter: "reverses_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_inventory_movements_source_type_source_id_type",
                table: "inventory_movements",
                columns: new[] { "source_type", "source_id", "type" },
                unique: true,
                filter: "source_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_stock_count_items_ingredient_id",
                table: "stock_count_items",
                column: "ingredient_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_count_items_stock_count_id_ingredient_id",
                table: "stock_count_items",
                columns: new[] { "stock_count_id", "ingredient_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_stock_counts_created_by_id",
                table: "stock_counts",
                column: "created_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_stock_counts_idempotency_key",
                table: "stock_counts",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_stock_counts_single_opening",
                table: "stock_counts",
                column: "type",
                unique: true,
                filter: "type = 'opening'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "inventory_movements");

            migrationBuilder.DropTable(
                name: "stock_count_items");

            migrationBuilder.DropTable(
                name: "stock_counts");

            migrationBuilder.DropColumn(
                name: "average_cost",
                table: "ingredients");

            migrationBuilder.DropColumn(
                name: "current_stock",
                table: "ingredients");
        }
    }
}
