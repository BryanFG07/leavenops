using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LeavenOps.Api.Shared.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddExpenses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "expense_categories",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    name_key = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_expense_categories", x => x.id);
                    table.CheckConstraint("ck_expense_categories_type", "type IN ('operating', 'non_operating')");
                });

            migrationBuilder.CreateTable(
                name: "recurring_expenses",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    category_id = table.Column<Guid>(type: "uuid", nullable: false),
                    description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    suggested_amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    day_of_month = table.Column<int>(type: "integer", nullable: false),
                    payee = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_recurring_expenses", x => x.id);
                    table.CheckConstraint("ck_recurring_expenses_amount", "suggested_amount > 0");
                    table.CheckConstraint("ck_recurring_expenses_day", "day_of_month BETWEEN 1 AND 28");
                    table.ForeignKey(
                        name: "fk_recurring_expenses_expense_categories_category_id",
                        column: x => x.category_id,
                        principalTable: "expense_categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "expenses",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    incurred_on = table.Column<DateOnly>(type: "date", nullable: false),
                    category_id = table.Column<Guid>(type: "uuid", nullable: false),
                    description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    payee = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    payee_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    supplier_id = table.Column<Guid>(type: "uuid", nullable: true),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    paid_amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    payment_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    source_cash_movement_id = table.Column<Guid>(type: "uuid", nullable: true),
                    recurring_expense_id = table.Column<Guid>(type: "uuid", nullable: true),
                    period = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    cancelled_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    cancelled_by_id = table.Column<Guid>(type: "uuid", nullable: true),
                    cancel_reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    idempotency_key = table.Column<Guid>(type: "uuid", nullable: false),
                    created_by_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_expenses", x => x.id);
                    table.CheckConstraint("ck_expenses_amounts", "amount > 0 AND paid_amount >= 0 AND paid_amount <= amount");
                    table.CheckConstraint("ck_expenses_cancellation", "(status = 'cancelled') = (cancelled_at IS NOT NULL AND cancelled_by_id IS NOT NULL AND cancel_reason IS NOT NULL)");
                    table.CheckConstraint("ck_expenses_kind", "kind IN ('regular', 'rest_day')");
                    table.CheckConstraint("ck_expenses_payment_status", "(payment_status = 'pending' AND paid_amount = 0) OR (payment_status = 'partial' AND paid_amount > 0 AND paid_amount < amount) OR (payment_status = 'paid' AND paid_amount = amount)");
                    table.CheckConstraint("ck_expenses_status", "status IN ('confirmed', 'cancelled')");
                    table.ForeignKey(
                        name: "fk_expenses_cash_movements_source_cash_movement_id",
                        column: x => x.source_cash_movement_id,
                        principalTable: "cash_movements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_expenses_expense_categories_category_id",
                        column: x => x.category_id,
                        principalTable: "expense_categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_expenses_recurring_expenses_recurring_expense_id",
                        column: x => x.recurring_expense_id,
                        principalTable: "recurring_expenses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_expenses_suppliers_supplier_id",
                        column: x => x.supplier_id,
                        principalTable: "suppliers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_expenses_users_cancelled_by_id",
                        column: x => x.cancelled_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_expenses_users_created_by_id",
                        column: x => x.created_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "recurring_expense_skips",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    recurring_expense_id = table.Column<Guid>(type: "uuid", nullable: false),
                    period = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                    created_by_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_recurring_expense_skips", x => x.id);
                    table.ForeignKey(
                        name: "fk_recurring_expense_skips_recurring_expenses_recurring_expens",
                        column: x => x.recurring_expense_id,
                        principalTable: "recurring_expenses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "expense_payments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    expense_id = table.Column<Guid>(type: "uuid", nullable: false),
                    paid_on = table.Column<DateOnly>(type: "date", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    method = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    cash_movement_id = table.Column<Guid>(type: "uuid", nullable: true),
                    payment_group_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_by_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_expense_payments", x => x.id);
                    table.CheckConstraint("ck_expense_payments_amount", "amount > 0");
                    table.CheckConstraint("ck_expense_payments_cash", "cash_movement_id IS NULL OR method = 'cash'");
                    table.CheckConstraint("ck_expense_payments_method", "method IN ('cash', 'transfer', 'card')");
                    table.ForeignKey(
                        name: "fk_expense_payments_cash_movements_cash_movement_id",
                        column: x => x.cash_movement_id,
                        principalTable: "cash_movements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_expense_payments_expenses_expense_id",
                        column: x => x.expense_id,
                        principalTable: "expenses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_expense_payments_users_created_by_id",
                        column: x => x.created_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "expense_categories",
                columns: new[] { "id", "created_at", "is_active", "name", "name_key", "sort_order", "type", "updated_at" },
                values: new object[,]
                {
                    { new Guid("019ac8a0-0000-7000-8000-000000000001"), new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Utc), true, "Renta", "renta", 1, "operating", new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("019ac8a0-0000-7000-8000-000000000002"), new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Utc), true, "Luz", "luz", 2, "operating", new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("019ac8a0-0000-7000-8000-000000000003"), new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Utc), true, "Agua", "agua", 3, "operating", new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("019ac8a0-0000-7000-8000-000000000004"), new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Utc), true, "Gas", "gas", 4, "operating", new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("019ac8a0-0000-7000-8000-000000000005"), new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Utc), true, "Sueldos", "sueldos", 5, "operating", new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("019ac8a0-0000-7000-8000-000000000006"), new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Utc), true, "Internet y teléfono", "internet y telefono", 6, "operating", new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("019ac8a0-0000-7000-8000-000000000007"), new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Utc), true, "Limpieza", "limpieza", 7, "operating", new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("019ac8a0-0000-7000-8000-000000000008"), new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Utc), true, "Mantenimiento", "mantenimiento", 8, "operating", new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("019ac8a0-0000-7000-8000-000000000009"), new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Utc), true, "Otros", "otros", 9, "operating", new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("019ac8a0-0000-7000-8000-000000000010"), new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Utc), true, "Retiro del dueño", "retiro del dueno", 10, "non_operating", new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Utc) }
                });

            migrationBuilder.CreateIndex(
                name: "ix_expense_categories_name_key",
                table: "expense_categories",
                column: "name_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_expense_payments_cash_movement_id",
                table: "expense_payments",
                column: "cash_movement_id");

            migrationBuilder.CreateIndex(
                name: "ix_expense_payments_created_by_id",
                table: "expense_payments",
                column: "created_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_expense_payments_expense_id",
                table: "expense_payments",
                column: "expense_id");

            migrationBuilder.CreateIndex(
                name: "ix_expenses_cancelled_by_id",
                table: "expenses",
                column: "cancelled_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_expenses_category_id",
                table: "expenses",
                column: "category_id");

            migrationBuilder.CreateIndex(
                name: "ix_expenses_created_by_id",
                table: "expenses",
                column: "created_by_id");

            migrationBuilder.CreateIndex(
                name: "ix_expenses_idempotency_key",
                table: "expenses",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_expenses_incurred_on",
                table: "expenses",
                column: "incurred_on");

            migrationBuilder.CreateIndex(
                name: "ix_expenses_number",
                table: "expenses",
                column: "number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_expenses_payee_key",
                table: "expenses",
                column: "payee_key");

            migrationBuilder.CreateIndex(
                name: "ix_expenses_recurring_period",
                table: "expenses",
                columns: new[] { "recurring_expense_id", "period" },
                unique: true,
                filter: "recurring_expense_id IS NOT NULL AND status = 'confirmed'");

            migrationBuilder.CreateIndex(
                name: "ix_expenses_source_cash_movement",
                table: "expenses",
                column: "source_cash_movement_id",
                unique: true,
                filter: "source_cash_movement_id IS NOT NULL AND status = 'confirmed'");

            migrationBuilder.CreateIndex(
                name: "ix_expenses_supplier_id",
                table: "expenses",
                column: "supplier_id");

            migrationBuilder.CreateIndex(
                name: "ix_recurring_expense_skips_recurring_expense_id_period",
                table: "recurring_expense_skips",
                columns: new[] { "recurring_expense_id", "period" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_recurring_expenses_category_id",
                table: "recurring_expenses",
                column: "category_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "expense_payments");

            migrationBuilder.DropTable(
                name: "recurring_expense_skips");

            migrationBuilder.DropTable(
                name: "expenses");

            migrationBuilder.DropTable(
                name: "recurring_expenses");

            migrationBuilder.DropTable(
                name: "expense_categories");
        }
    }
}
