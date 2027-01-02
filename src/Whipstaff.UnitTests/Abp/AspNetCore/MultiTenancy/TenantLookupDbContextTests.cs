// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NetTestRegimentation.XUnit.Logging;
using Whipstaff.Abp.AspNetCore.MultiTenancy;
using Whipstaff.MultiTenancy;
using Xunit;

namespace Whipstaff.UnitTests.Abp.AspNetCore.MultiTenancy
{
    /// <summary>Unit Tests for the ABP tenant lookup database context.</summary>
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

            /// <summary>Relational storage rejects duplicate normalized lookup keys.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task DuplicateLookupKeyFailsAsync()
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.Email, LoggerFactory);
                await environment.SeedAsync(TenantLookupSource.Email, "user@example.com");
                await using var database = environment.Factory.CreateDbContext();
                _ = await database.Lookups.AddAsync(new TenantLookup { Source = TenantLookupSource.Email, Value = TenantLookup.Normalize(TenantLookupSource.Email, "USER@example.com"), TenantId = Guid.NewGuid() }, TestContext.Current.CancellationToken);
                _ = await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
            }
        }

        /// <summary>Unit Tests for the PinnedEmailDomains property.</summary>
        public sealed class PinnedEmailDomainsProperty : TestWithLoggingBase
        {
            /// <summary>
            /// Initializes a new instance of the <see cref="PinnedEmailDomainsProperty"/> class.
            /// </summary>
            /// <param name="output">XUnit test output helper instance.</param>
            public PinnedEmailDomainsProperty(ITestOutputHelper output)
                : base(output)
            {
            }

            /// <summary>Pinning a domain creates a pending verification.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task IncludesPinWithPendingVerificationAsync()
            {
                await using var connection = new SqliteConnection("Data Source=:memory:");
                await connection.OpenAsync(TestContext.Current.CancellationToken);
                var factory = new TenantLookupDbContextFactory(connection, LoggerFactory);
                await using var database = factory.CreateDbContext();
                _ = await database.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
                var tenantId = Guid.NewGuid();
                _ = await database.Lookups.AddAsync(new TenantLookup { Source = TenantLookupSource.EmailDomain, Value = "example.com", TenantId = tenantId }, TestContext.Current.CancellationToken);
                _ = await database.SaveChangesAsync(TestContext.Current.CancellationToken);

                Assert.Equal("example.com", Assert.Single(await database.PinnedEmailDomains.ToListAsync(TestContext.Current.CancellationToken)));
                var verification = await database.DomainVerifications.SingleAsync(TestContext.Current.CancellationToken);
                Assert.Equal(tenantId.ToString("D"), verification.TenantId);
                Assert.Equal(DomainVerificationStatus.Pending, verification.Status);
            }
        }
    }
}
