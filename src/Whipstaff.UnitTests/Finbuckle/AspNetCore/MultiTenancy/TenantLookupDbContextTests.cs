// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NetTestRegimentation.XUnit.Logging;
using Whipstaff.Finbuckle.AspNetCore.MultiTenancy;
using Whipstaff.MultiTenancy;
using Xunit;

namespace Whipstaff.UnitTests.Finbuckle.AspNetCore.MultiTenancy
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
                _ = await database.Lookups.AddAsync(
                    new TenantLookup
                    {
                        Source = TenantLookupSource.Email,
                        Value = TenantLookup.Normalize(TenantLookupSource.Email, "USER@example.com"),
                        TenantId = "tenant-1",
                    },
                    TestContext.Current.CancellationToken);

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
                await factory.SeedAsync(TenantLookupSource.EmailDomain, "example.com");
                await using var database = factory.CreateDbContext();

                Assert.Equal("example.com", Assert.Single(await database.PinnedEmailDomains.ToListAsync(TestContext.Current.CancellationToken)));
                var verification = await database.DomainVerifications.SingleAsync(TestContext.Current.CancellationToken);
                Assert.Equal("tenant-1", verification.TenantId);
                Assert.Equal(DomainVerificationStatus.Pending, verification.Status);
            }
        }
    }
}
