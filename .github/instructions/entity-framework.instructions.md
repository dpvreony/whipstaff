---
applyTo: "src/**/*DbContext*.cs,src/**/*Configuration.cs,src/**/*ModelCreator*.cs,src/**/*Interceptor*.cs,src/Whipstaff.Core/Entities/**/*.cs,src/Whipstaff.EntityFramework*/**/*.cs"
---

# Entity Framework conventions

## Entities

- Use `int` primary keys (`IIntId`), or `long` (`ILongId`) for high volume tables such as logs. Do not use `Guid` primary keys unless an external system dictates the identifier.
- Record audit times with `ICreateable` or `IModifiable` (`Created`, `Modified`), using the interfaces in `Whipstaff.Core.Entities`.
- `EntityTimestampSaveChangesInterceptor` sets the times. `Created` never changes after insert: it is held at its original value, without throwing.
- Seed data needs fixed keys and fixed timestamps.

## Model configuration

- One `IEntityTypeConfiguration<TEntity>` class per entity. Do not configure entities inline in `OnModelCreating`, or through `ModelBuilder` extension methods.
- Derive from `CreateableEntityTypeConfiguration<TEntity>` for `ICreateable` entities, and call the base `Configure`.
- Apply the classes from an `IModelCreator<TDbContext>` (`Whipstaff.EntityFramework.ModelCreation`). The context receives `Func<IModelCreator<TDbContext>>` in its constructor and calls it from `OnModelCreating`.
- Keep provider-specific changes in the model creator or in derived configuration classes.
- Register the default model creator with `TryAddSingleton`, so an application can replace it.

## Behaviour

- Enforce cross-entity rules in `SaveChanges` interceptors, and remember that `ExecuteUpdate`, `ExecuteDelete` and raw SQL bypass them.
- SQLite cannot order by `DateTimeOffset`. Store values which queries sort or compare as UTC `DateTime`, or apply a provider conversion in the model creator.
