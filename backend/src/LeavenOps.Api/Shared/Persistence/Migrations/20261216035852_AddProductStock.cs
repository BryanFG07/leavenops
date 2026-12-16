using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LeavenOps.Api.Shared.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProductStock : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "current_stock",
                table: "products",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "tracks_stock",
                table: "products",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "product_movements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    product_id = table.Column<Guid>(type: "uuid", nullable: false),
                    business_date = table.Column<DateOnly>(type: "date", nullable: false),
                    type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    waste_reason = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    notes = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    unit_price = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    sale_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reverses_id = table.Column<Guid>(type: "uuid", nullable: true),
                    idempotency_key = table.Column<Guid>(type: "uuid", nullable: true),
                    created_by_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_product_movements", x => x.id);
                    table.CheckConstraint("ck_product_movements_quantity", "quantity <> 0");
                    table.CheckConstraint("ck_product_movements_type", "type IN ('production', 'sale', 'sale_cancel', 'waste', 'reversal')");
                    table.CheckConstraint("ck_product_movements_waste_reason", "(type = 'waste') = (waste_reason IS NOT NULL)");
                    table.ForeignKey(
                        name: "fk_product_movements_product_movements_reverses_id",
                        column: x => x.reverses_id,
                        principalTable: "product_movements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_product_movements_products_product_id",
                        column: x => x.product_id,
                        principalTable: "products",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_product_movements_sales_sale_id",
                        column: x => x.sale_id,
                        principalTable: "sales",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_product_movements_users_created_by_id",
                        column: x => x.created_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_product_movements_business_date",
                table: "product_movements",
                column: "business_date");

            migrationBuilder.CreateIndex(
                name: "ix_product_movements_created_by_id",
                table: "product_movements",
                column: "created_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_product_movements_idempotency",
                table: "product_movements",
                columns: new[] { "idempotency_key", "product_id" },
                unique: true,
                filter: "idempotency_key IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_product_movements_product_id_business_date",
                table: "product_movements",
                columns: new[] { "product_id", "business_date" });

            migrationBuilder.CreateIndex(
                name: "ix_product_movements_reverses_id",
                table: "product_movements",
                column: "reverses_id",
                unique: true,
                filter: "reverses_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_product_movements_sale_id",
                table: "product_movements",
                column: "sale_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "product_movements");

            migrationBuilder.DropColumn(
                name: "current_stock",
                table: "products");

            migrationBuilder.DropColumn(
                name: "tracks_stock",
                table: "products");
        }
    }
}
