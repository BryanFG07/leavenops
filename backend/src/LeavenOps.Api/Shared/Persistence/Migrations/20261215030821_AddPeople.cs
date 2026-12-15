using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LeavenOps.Api.Shared.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPeople : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "people",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    name_key = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    daily_rate = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_people", x => x.id);
                    table.CheckConstraint("ck_people_daily_rate", "daily_rate IS NULL OR daily_rate > 0");
                });

            migrationBuilder.CreateIndex(
                name: "ix_people_name_key",
                table: "people",
                column: "name_key",
                unique: true);

            migrationBuilder.AddColumn<Guid>(
                name: "person_id",
                table: "expenses",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "person_id",
                table: "recurring_expenses",
                type: "uuid",
                nullable: true);

            // Every "A quién se paga" text becomes a person (same key rules as NameKey: trimmed,
            // single spaces, lower case, no accents), and its expenses and templates are linked.
            // Ids follow the UUID v7 layout (time first, version 7, variant 10).
            migrationBuilder.Sql("""
                CREATE TEMP TABLE migrated_payees AS
                SELECT key, (array_agg(name ORDER BY seen DESC))[1] AS name
                FROM (
                    SELECT payee_key AS key, regexp_replace(trim(payee), '\s+', ' ', 'g') AS name, created_at AS seen
                    FROM expenses WHERE payee IS NOT NULL AND payee_key IS NOT NULL
                    UNION ALL
                    SELECT translate(lower(regexp_replace(trim(payee), '\s+', ' ', 'g')),
                               'áàäâãéèëêíìïîóòöôõúùüûñç', 'aaaaaeeeeiiiiooooouuuunc'),
                           regexp_replace(trim(payee), '\s+', ' ', 'g'), created_at
                    FROM recurring_expenses WHERE payee IS NOT NULL AND trim(payee) <> ''
                ) AS p
                GROUP BY key;

                INSERT INTO people (id, name, name_key, daily_rate, notes, is_active, created_at, updated_at)
                SELECT (lpad(to_hex((extract(epoch FROM clock_timestamp()) * 1000)::bigint), 12, '0')
                        || '7' || substr(md5(random()::text), 1, 3)
                        || substr('89ab', 1 + floor(random() * 4)::int, 1)
                        || substr(md5(random()::text), 1, 15))::uuid,
                       left(name, 80), left(key, 80), NULL, NULL, true, now(), now()
                FROM migrated_payees;

                UPDATE expenses e SET person_id = p.id
                FROM people p WHERE e.payee_key IS NOT NULL AND p.name_key = left(e.payee_key, 80);

                UPDATE recurring_expenses r SET person_id = p.id
                FROM people p
                WHERE r.payee IS NOT NULL AND trim(r.payee) <> ''
                  AND p.name_key = left(translate(lower(regexp_replace(trim(r.payee), '\s+', ' ', 'g')),
                                                  'áàäâãéèëêíìïîóòöôõúùüûñç', 'aaaaaeeeeiiiiooooouuuunc'), 80);

                DROP TABLE migrated_payees;
                """);

            migrationBuilder.DropIndex(
                name: "ix_expenses_payee_key",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "payee_key",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "payee",
                table: "recurring_expenses");

            migrationBuilder.CreateIndex(
                name: "ix_recurring_expenses_person_id",
                table: "recurring_expenses",
                column: "person_id");

            migrationBuilder.CreateIndex(
                name: "ix_expenses_person_id",
                table: "expenses",
                column: "person_id");

            migrationBuilder.AddForeignKey(
                name: "fk_expenses_people_person_id",
                table: "expenses",
                column: "person_id",
                principalTable: "people",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_recurring_expenses_people_person_id",
                table: "recurring_expenses",
                column: "person_id",
                principalTable: "people",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_expenses_people_person_id",
                table: "expenses");

            migrationBuilder.DropForeignKey(
                name: "fk_recurring_expenses_people_person_id",
                table: "recurring_expenses");

            migrationBuilder.DropTable(
                name: "people");

            migrationBuilder.DropIndex(
                name: "ix_recurring_expenses_person_id",
                table: "recurring_expenses");

            migrationBuilder.DropIndex(
                name: "ix_expenses_person_id",
                table: "expenses");

            migrationBuilder.DropColumn(
                name: "person_id",
                table: "recurring_expenses");

            migrationBuilder.DropColumn(
                name: "person_id",
                table: "expenses");

            migrationBuilder.AddColumn<string>(
                name: "payee",
                table: "recurring_expenses",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "payee_key",
                table: "expenses",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_expenses_payee_key",
                table: "expenses",
                column: "payee_key");
        }
    }
}
