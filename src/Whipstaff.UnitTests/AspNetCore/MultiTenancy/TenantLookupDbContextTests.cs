// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NetTestRegimentation.XUnit.Logging;
using Whipstaff.AspNetCore.MultiTenancy;
using Xunit;

namespace Whipstaff.UnitTests.Features.MultiTenancy
{
    /// <summary>Unit Tests for the Finbuckle tenant lookup database context.</summary>
    public static class TenantLookupDbContextTests
    {
        /// <summary>Unit Tests for the OnModelCreating method.</summary>
        public sealed class OnModelCreatingMethod : TestWithLoggingBase
        {
            /// <summary>
            /// Initializes a new instance of the <see cref="OnModelCreatingMethod"/> class.
            /// </summary>
            /// <param name="output">XUnit test output helper instance.</param>
            public OnModelCreatingMethod(ITestOutputHelper output)
                : base(output)
            {
            }

            /// <summary>Enforces a unique lookup key in the relational database.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task DuplicateLookupKeyFailsAsync()
            {
                await using var connection = new SqliteConnection("Data Source=:memory:");
                await connection.OpenAsync(TestContext.Current.CancellationToken);
                var factory = new TenantLookupDbContextFactory(connection, LoggerFactory);
                await factory.SeedAsync(TenantLookupSource.Email, "user@example.com");
                await using var database = factory.CreateDbContext();
                _ = database.Lookups.Add(new TenantLookup
                {
                    Source = TenantLookupSource.Email,
                    Value = TenantLookup.Normalize(TenantLookupSource.Email, "USER@example.com"),
                    TenantId = "tenant-1",
                });
                _ = await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
            }
        }
    }
}
