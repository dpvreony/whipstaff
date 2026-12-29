// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NetTestRegimentation.XUnit.Logging;
using Xunit;

namespace Whipstaff.UnitTests.EntityFramework.MultiTenancy.SingleDatabase
{
    /// <summary>Unit Tests for the tenant isolation model builder extensions.</summary>
    public static class TenantIsolationModelBuilderExtensionsTests
    {
        /// <summary>Unit Tests for the ApplyTenantIsolation method.</summary>
        public sealed class ApplyTenantIsolationMethod : TestWithLoggingBase
        {
            /// <summary>
            /// Initializes a new instance of the <see cref="ApplyTenantIsolationMethod"/> class.
            /// </summary>
            /// <param name="output">XUnit test output helper instance.</param>
            public ApplyTenantIsolationMethod(ITestOutputHelper output)
                : base(output)
            {
            }

            /// <summary>Each context only reads its own tenant's rows, despite sharing a cached model.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task FiltersEachContextByItsOwnTenantAsync()
            {
                await using var connection = new SqliteConnection("Data Source=:memory:");
                await connection.OpenAsync(TestContext.Current.CancellationToken);
                var factory = new TenantedDbContextFactory(connection, LoggerFactory);
                var firstId = await factory.SeedAsync(TenantedDbContextFactory.FirstTenant);
                var secondId = await factory.SeedAsync(TenantedDbContextFactory.SecondTenant);

                await using var first = factory.CreateDbContext();
                factory.Tenant = TenantedDbContextFactory.SecondTenant;
                await using var second = factory.CreateDbContext();

                Assert.Equal(firstId, (await first.Documents.SingleAsync(TestContext.Current.CancellationToken)).Id);
                Assert.Equal(secondId, (await second.Documents.SingleAsync(TestContext.Current.CancellationToken)).Id);
                Assert.Null(await first.Documents.FindAsync(new object[] { secondId }, TestContext.Current.CancellationToken));
            }

            /// <summary>Bulk deletes are limited to the current tenant.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task FiltersBulkDeletesAsync()
            {
                await using var connection = new SqliteConnection("Data Source=:memory:");
                await connection.OpenAsync(TestContext.Current.CancellationToken);
                var factory = new TenantedDbContextFactory(connection, LoggerFactory);
                _ = await factory.SeedAsync(TenantedDbContextFactory.FirstTenant);
                _ = await factory.SeedAsync(TenantedDbContextFactory.SecondTenant);
                await using var database = factory.CreateDbContext();

                var deleted = await database.Documents.ExecuteDeleteAsync(TestContext.Current.CancellationToken);

                Assert.Equal(1, deleted);
                Assert.Equal(1, await database.Documents.IgnoreQueryFilters().CountAsync(TestContext.Current.CancellationToken));
            }
        }
    }
}
