using LeavenOps.Api.Shared.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace LeavenOps.Api.Tests;

// The AddPeople migration turns the free-text "A quién se paga" into people without losing data.
public class PeopleMigrationTests
{
    private const string BeforePeople = "20261215023926_AddWeeklyRecurringExpenses";

    [Fact]
    public async Task Payee_texts_become_people_and_stay_linked()
    {
        var connection = new NpgsqlConnectionStringBuilder(ApiFactory.ConnectionString) { Database = "leavenops_test_people" }.ConnectionString;
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).UseSnakeCaseNamingConvention().Options;
        await using var db = new AppDbContext(options, TimeProvider.System);
        await db.Database.EnsureDeletedAsync();
        NpgsqlConnection.ClearAllPools();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(BeforePeople);

        var user = Guid.CreateVersion7();
        var gas = "019ac8a0-0000-7000-8000-000000000004";
        var wages = "019ac8a0-0000-7000-8000-000000000005";
#pragma warning disable EF1002 // Test-generated ids only.
        await db.Database.ExecuteSqlRawAsync($"""
            INSERT INTO users (id, name, email, password_hash, role, is_active, created_at, updated_at)
            VALUES ('{user}', 'Admin', 'admin@test.local', 'x', 'admin', true, now(), now());

            INSERT INTO expenses (id, incurred_on, category_id, description, amount, payee, payee_key, kind, paid_amount,
                                  payment_status, status, idempotency_key, created_by_id, created_at)
            VALUES ('{Guid.CreateVersion7()}', '2026-12-01', '{wages}', 'Sueldo', 500, 'Don  Juan', 'don juan', 'regular', 0,
                    'pending', 'confirmed', '{Guid.NewGuid()}', '{user}', now() - interval '1 day'),
                   ('{Guid.CreateVersion7()}', '2026-12-02', '{wages}', 'Sueldo', 500, 'don juan', 'don juan', 'regular', 0,
                    'pending', 'confirmed', '{Guid.NewGuid()}', '{user}', now()),
                   ('{Guid.CreateVersion7()}', '2026-12-02', '{gas}', 'Gas', 300, NULL, NULL, 'regular', 300,
                    'paid', 'confirmed', '{Guid.NewGuid()}', '{user}', now());

            INSERT INTO recurring_expenses (id, category_id, description, suggested_amount, frequency, day_of_month, payee,
                                            is_active, created_at, updated_at)
            VALUES ('{Guid.CreateVersion7()}', '{gas}', 'Renta', 4000, 'monthly', 1, ' Señor  Pérez ', true, now(), now());
            """);

        await migrator.MigrateAsync();

        var people = await db.People.AsNoTracking().OrderBy(p => p.NameKey).ToListAsync();
        var expenses = await db.Expenses.AsNoTracking().OrderBy(e => e.Description).ThenBy(e => e.IncurredOn).ToListAsync();
        var template = await db.RecurringExpenses.AsNoTracking().SingleAsync();

        Assert.Equal([("don juan", "don juan"), ("senor perez", "Señor Pérez")], people.Select(p => (p.NameKey, p.Name)));
        Assert.All(people, p => Assert.Equal(7, p.Id.Version));
        var juan = people[0].Id;
        Assert.Null(expenses[0].PersonId);
        Assert.Equal([juan, juan], expenses.Skip(1).Select(e => e.PersonId!.Value));
        Assert.Equal(["Don  Juan", "don juan"], expenses.Skip(1).Select(e => e.Payee!));
        Assert.Equal(people[1].Id, template.PersonId);

        await db.Database.EnsureDeletedAsync();
    }
}
