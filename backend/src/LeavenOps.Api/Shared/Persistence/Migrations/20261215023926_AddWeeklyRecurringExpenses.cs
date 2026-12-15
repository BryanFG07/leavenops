using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LeavenOps.Api.Shared.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWeeklyRecurringExpenses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_recurring_expenses_day",
                table: "recurring_expenses");

            migrationBuilder.AlterColumn<int>(
                name: "day_of_month",
                table: "recurring_expenses",
                type: "integer",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "integer");

            migrationBuilder.AddColumn<int>(
                name: "day_of_week",
                table: "recurring_expenses",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "frequency",
                table: "recurring_expenses",
                type: "character varying(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "monthly");

            migrationBuilder.AlterColumn<string>(
                name: "period",
                table: "recurring_expense_skips",
                type: "character varying(8)",
                maxLength: 8,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(7)",
                oldMaxLength: 7);

            migrationBuilder.AlterColumn<string>(
                name: "period",
                table: "expenses",
                type: "character varying(8)",
                maxLength: 8,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(7)",
                oldMaxLength: 7,
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_recurring_expenses_day",
                table: "recurring_expenses",
                sql: "(frequency = 'monthly' AND day_of_month BETWEEN 1 AND 28 AND day_of_week IS NULL) OR (frequency = 'weekly' AND day_of_week BETWEEN 1 AND 7 AND day_of_month IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_recurring_expenses_day",
                table: "recurring_expenses");

            migrationBuilder.DropColumn(
                name: "day_of_week",
                table: "recurring_expenses");

            migrationBuilder.DropColumn(
                name: "frequency",
                table: "recurring_expenses");

            migrationBuilder.AlterColumn<int>(
                name: "day_of_month",
                table: "recurring_expenses",
                type: "integer",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "period",
                table: "recurring_expense_skips",
                type: "character varying(7)",
                maxLength: 7,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(8)",
                oldMaxLength: 8);

            migrationBuilder.AlterColumn<string>(
                name: "period",
                table: "expenses",
                type: "character varying(7)",
                maxLength: 7,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(8)",
                oldMaxLength: 8,
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_recurring_expenses_day",
                table: "recurring_expenses",
                sql: "day_of_month BETWEEN 1 AND 28");
        }
    }
}
