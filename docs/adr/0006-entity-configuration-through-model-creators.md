# 0006. Entity configuration through model creators

Date: 2026-12-29

## Status

Accepted

## Context

Applications may use different database providers and need provider-specific model changes.

## Decision

- Each entity has an `IEntityTypeConfiguration` class.
- An `IModelCreator<TDbContext>` applies them, and is injected into the context as a `Func`.
- A default creator is registered with `TryAddSingleton`.

## Consequences

- Applications can replace the model creator and derive from the configuration classes.
- Code constructing a context directly must supply a model creator.
- EF caches one model for each context type, so using different creators for the same context in one process also needs a custom model cache key.
