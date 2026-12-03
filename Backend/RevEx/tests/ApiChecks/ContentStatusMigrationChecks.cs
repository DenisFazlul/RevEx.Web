using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RevEx.Domain.Entities;
using RevEx.Infrastructure.Persistence;

internal static class ContentStatusMigrationChecks
{
    public static async Task VerifyAsync(PostgresDbContext database)
    {
        var migrator = database.GetService<IMigrator>();
        await migrator.MigrateAsync("20261126124816_AddVersionPublishedAt");
        await database.Database.ExecuteSqlRawAsync(@"
INSERT INTO categories (id, name, created_at, updated_at)
VALUES (900001, 'Status migration', now(), now());
INSERT INTO content_statuses (id, name, created_at, updated_at)
VALUES (900011, 'draft', now(), now()), (900022, 'На проверке', now(), now()),
       (900033, 'Действующий', now(), now()), (900044, 'Архивный', now(), now());
INSERT INTO contents (id, cid, name, description, category_id, content_status_id, created_at, updated_at)
VALUES (900001, '019a7b4c-1000-7000-8000-000000000001', 'Migration 1', 'Test', 900001, 900011, now(), now()),
       (900002, '019a7b4c-1000-7000-8000-000000000002', 'Migration 2', 'Test', 900001, 900022, now(), now()),
       (900003, '019a7b4c-1000-7000-8000-000000000003', 'Migration 3', 'Test', 900001, 900033, now(), now()),
       (900004, '019a7b4c-1000-7000-8000-000000000004', 'Migration 4', 'Test', 900001, 900044, now(), now());
");
        await database.Database.MigrateAsync();
        await VerifyValuesAsync(database);
        await migrator.MigrateAsync("20261126124816_AddVersionPublishedAt");
        await database.Database.MigrateAsync();
        await VerifyValuesAsync(database);
        await database.Database.ExecuteSqlRawAsync("DELETE FROM contents WHERE category_id = 900001; DELETE FROM categories WHERE id = 900001;");
        Console.WriteLine("PASS: content status migration and rollback preserve all four values independently of legacy IDs.");
    }

    private static async Task VerifyValuesAsync(PostgresDbContext database)
    {
        var statuses = await database.Contents.AsNoTracking()
            .Where(content => content.CategoryId == 900001)
            .OrderBy(content => content.Id)
            .Select(content => content.ContentStatus)
            .ToArrayAsync();
        if (!statuses.SequenceEqual(Enum.GetValues<ContentStatus>()))
        {
            throw new InvalidOperationException("Content status data migration changed existing card statuses.");
        }
    }
}
