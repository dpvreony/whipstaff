// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NetTestRegimentation.XUnit.Logging;
using Xunit;

namespace Whipstaff.UnitTests.EntityFramework.MultiTenancy.SingleDatabase
{
    /// <summary>Unit Tests for the tenant guard interceptor.</summary>
    public static class TenantGuardSaveChangesInterceptorTests
    {
        /// <summary>Unit Tests for the SavingChangesAsync method.</summary>
        public sealed class SavingChangesAsyncMethod : TestWithLoggingBase
        {
            /// <summary>
            /// Initializes a new instance of the <see cref="SavingChangesAsyncMethod"/> class.
            /// </summary>
            /// <param name="output">XUnit test output helper instance.</param>
            public SavingChangesAsyncMethod(ITestOutputHelper output)
                : base(output)
            {
            }

            /// <summary>Rows cannot be added, changed or deleted on behalf of another tenant.</summary>
            /// <param name="state">The change being attempted.</param>
            /// <returns>The test task.</returns>
            [Theory]
            [InlineData(EntityState.Added)]
            [InlineData(EntityState.Modified)]
            [InlineData(EntityState.Deleted)]
            public async Task RejectsOtherTenantAsync(EntityState state)
            {
                await using var connection = new SqliteConnection("Data Source=:memory:");
                await connection.OpenAsync(TestContext.Current.CancellationToken);
                var factory = new TenantedDbContextFactory(connection, LoggerFactory);
                await using var database = factory.CreateDbContext();
                database.Entry(new TenantedDbContext.Document { Id = 1, TenantId = TenantedDbContextFactory.SecondTenant }).State = state;

                _ = await Assert.ThrowsAsync<InvalidOperationException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
            }

            /// <summary>An attached entity cannot claim another tenant's row by presenting the current tenant id.</summary>
            /// <param name="state">The change being attempted.</param>
            /// <returns>The test task.</returns>
            [Theory]
            [InlineData(EntityState.Modified)]
            [InlineData(EntityState.Deleted)]
            public async Task CannotTakeOverAnotherTenantsRowAsync(EntityState state)
            {
                await using var connection = new SqliteConnection("Data Source=:memory:");
                await connection.OpenAsync(TestContext.Current.CancellationToken);
                var factory = new TenantedDbContextFactory(connection, LoggerFactory);
                var victimId = await factory.SeedAsync(TenantedDbContextFactory.SecondTenant);
                await using var database = factory.CreateDbContext();
                database.Entry(new TenantedDbContext.Document { Id = victimId, TenantId = TenantedDbContextFactory.FirstTenant, Title = "Taken" }).State = state;

                _ = await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));

                var victim = await database.Documents.IgnoreQueryFilters().AsNoTracking().SingleAsync(TestContext.Current.CancellationToken);
                Assert.Equal(TenantedDbContextFactory.SecondTenant, victim.TenantId);
                Assert.Equal("Original", victim.Title);
            }

            /// <summary>The current tenant can change and delete its own rows.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task AllowsOwnRowsAsync()
            {
                await using var connection = new SqliteConnection("Data Source=:memory:");
                await connection.OpenAsync(TestContext.Current.CancellationToken);
                var factory = new TenantedDbContextFactory(connection, LoggerFactory);
                _ = await factory.SeedAsync(TenantedDbContextFactory.FirstTenant);
                await using var database = factory.CreateDbContext();
                var document = await database.Documents.SingleAsync(TestContext.Current.CancellationToken);

                document.Title = "Changed";
                Assert.Equal(1, await database.SaveChangesAsync(TestContext.Current.CancellationToken));
                _ = database.Documents.Remove(document);
                Assert.Equal(1, await database.SaveChangesAsync(TestContext.Current.CancellationToken));
            }

            /// <summary>Saving fails when the model has not been configured for isolation.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task RejectsUnconfiguredModelAsync()
            {
                await using var connection = new SqliteConnection("Data Source=:memory:");
                await connection.OpenAsync(TestContext.Current.CancellationToken);
                var options = new DbContextOptionsBuilder<TenantedDbContext>()
                    .UseSqlite(connection)
                    .EnableServiceProviderCaching(false)
                    .Options;
                await using var database = new TenantedDbContext(options, TenantedDbContextFactory.FirstTenant, LoggerFactory, false);
                _ = await database.Documents.AddAsync(new TenantedDbContext.Document { TenantId = TenantedDbContextFactory.FirstTenant }, TestContext.Current.CancellationToken);

                _ = await Assert.ThrowsAsync<InvalidOperationException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
            }
        }
    }
}
