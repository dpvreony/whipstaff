---
applyTo: "src/*Tests*/**/*.cs,src/Whipstaff.Testing/**/*.cs"
---

# Testing conventions

## Layout

- A static class named after the class under test (`FooTests`).
- Inside it, one sealed class per method under test (`BarAsyncMethod`).
- Each sealed class derives from `TestWithLoggingBase`, which routes .NET logging to the xUnit output. Pass `LoggerFactory` to the code under test.

```csharp
public static class FooTests
{
    public sealed class BarAsyncMethod : TestWithLoggingBase
    {
        public BarAsyncMethod(ITestOutputHelper output)
            : base(output)
        {
        }

        [Fact]
        public async Task ReturnsValueAsync()
        {
        }
    }
}
```

## Databases

- Use SQLite in memory, and create contexts with an implementation of `Whipstaff.Testing.EntityFramework.AbstractDbContextFactory<TDbContext>`.
- Do not build a service provider or service locator just to construct a `DbContext`.

## Running

- Pass `TestContext.Current.CancellationToken` to asynchronous calls.
- Run the smallest selection which covers the change, from `src`:

```powershell
dotnet test Whipstaff.UnitTests\Whipstaff.UnitTests.csproj --filter-namespace '*MultiTenancy*'
```
