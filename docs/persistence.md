# Persistence

How the API stores data. For anyone who adds or changes a table.

The database is PostgreSQL 18, and the API uses it with EF Core 10 and one `DbContext`, `KaizenDbContext`. When deployed, the API shares the database of Next.js. Each schema has one owner:

| Schema | Owner | Migrations |
| --- | --- | --- |
| `auth` | This API | EF Core, history in `auth.__ef_migrations_history` |
| `public` | `nextjs-kaizen-app` | Prisma. This API never reads or changes it |

## Roles

| Role | Used by | May |
| --- | --- | --- |
| `kaizen_auth_migration` | The `migrate` command | Own the `auth` schema and its tables |
| `kaizen_auth_runtime` | The running API | Read and write rows of `auth`, and only read the migration history |

[`database/setup-roles.sql`](../database/setup-roles.sql) creates both roles and the empty schema. Compose runs it when it creates the local database. In another database, an administrator runs it once with `psql`, before the first migration, with the passwords in `KAIZEN_AUTH_MIGRATION_PASSWORD` and `KAIZEN_AUTH_RUNTIME_PASSWORD`. It was tested only with a superuser.

`DatabaseTests` checks that neither role can change a table that another role owns in `public`.

## Conventions

| Topic | Rule |
| --- | --- |
| Names | Tables in the singular, and everything in `snake_case`. A naming convention does it from the class name, so add no `DbSet` property, which would give a plural name |
| IDs | `uuid`, version 7, created by the application with `Guid.CreateVersion7()` |
| Timestamps | `timestamp with time zone`, in UTC, with a name that ends in `_at` |
| Fixed values | `text` with a public code. Never the number of a C# enum |
| Mapping | One `IEntityTypeConfiguration` for each entity, in the folder of its module, applied in `KaizenDbContext` |

The domain types carry no EF Core attribute.

## Create a migration

```shell
dotnet tool restore
dotnet ef migrations add <Name> --project src/Kaizen.Infrastructure --startup-project src/Kaizen.Api --output-dir Persistence/Migrations
```

Read the generated file before the commit. Never edit a migration that is already in `develop`; add another one. CI fails when the model has a change without a migration.

## Apply the migrations

This command takes an empty or older `auth` schema to the current version, and it can run again:

```shell
dotnet run --project src/Kaizen.Api -- migrate
```

A deploy step runs it before the new version starts. Starting the API applies no migration, so two instances never migrate at the same time.

A Prisma reset can remove `auth` from a shared local database. Run the setup file and `migrate` again after it.

## Logs

The API logs the type of a database error and never its message, because the message can hold the value of a column. `AddInfrastructure` turns off the EF Core events that would log it.
