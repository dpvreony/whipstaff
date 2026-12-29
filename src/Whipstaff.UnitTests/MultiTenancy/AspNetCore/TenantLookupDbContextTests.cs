// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using NetTestRegimentation.XUnit.Logging;
using Whipstaff.MultiTenancy.AspNetCore;
using Xunit;

namespace Whipstaff.UnitTests.MultiTenancy.AspNetCore
{
    /// <summary>Unit Tests for the standalone tenant lookup database context.</summary>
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

            /// <summary>The lookup key is unique after normalization.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task DuplicateLookupKeyFailsAsync()
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.Email, LoggerFactory);
                await environment.SeedAsync(TenantLookupSource.Email, "user@example.com");
                await using var database = environment.Factory.CreateDbContext();
                _ = database.Lookups.Add(new TenantLookup { Source = TenantLookupSource.Email, Value = TenantLookup.Normalize(TenantLookupSource.Email, "USER@example.com"), TenantId = TenantResolutionTestEnvironment.TenantId });
                _ = await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
            }

            /// <summary>A lookup cannot refer to a nonexistent tenant.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task MissingTenantForeignKeyFailsAsync()
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.Email, LoggerFactory);
                await using var database = environment.Factory.CreateDbContext();
                _ = database.Lookups.Add(new TenantLookup { Source = TenantLookupSource.Email, Value = TenantLookup.Normalize(TenantLookupSource.Email, "user@example.com"), TenantId = TenantResolutionTestEnvironment.TenantId });
                _ = await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
            }
        }
    }
}
