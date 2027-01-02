---
applyTo: "src/**/*.cs,src/**/*.csproj"
---

# C# and project conventions

## Code style

- Warnings are errors, and code style is enforced in the build.
- Start each file with the repository's three line copyright header.
- One type per file. Sort `using` directives.
- Add XML documentation to types and members.
- Validate arguments of externally visible methods, including overrides (`ArgumentNullException.ThrowIfNull`).
- Discard unused results explicitly with `_ =`.
- Prefer typed members over reflection or string-based lookups when the object is already available. Make an interface member settable if shared infrastructure needs to assign it.

## Projects

- Share code with a `ProjectReference`. Do not link source files between projects; it duplicates types (CS0433).
- A new project needs a `readme.md` and a row in the Projects table of the root `README.md`.
- Restore after changing package or project references.
