// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using NetTestRegimentation.XUnit.Logging;
using Whipstaff.MultiTenancy;
using Whipstaff.MultiTenancy.AspNetCore;
using Xunit;

namespace Whipstaff.UnitTests.MultiTenancy.AspNetCore
{
    /// <summary>Unit Tests for the standalone tenant lookup database context.</summary>
    public static class TenantLookupDbContextTests
    {
        /// <summary>Unit Tests for the SaveChangesAsync method.</summary>
        public sealed class SaveChangesAsyncMethod : TestWithLoggingBase
        {
            /// <summary>
            /// Initializes a new instance of the <see cref="SaveChangesAsyncMethod"/> class.
            /// </summary>
            /// <param name="output">XUnit test output helper instance.</param>
            public SaveChangesAsyncMethod(ITestOutputHelper output)
                : base(output)
            {
            }

            /// <summary>A tenant can have many domains, but a domain cannot belong to two tenants.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task DomainBelongsToOneTenantAsync()
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.EmailDomain, LoggerFactory);
                await environment.SeedAsync(TenantLookupSource.EmailDomain, "example.com");
                await environment.AddLookupAsync(TenantLookupSource.EmailDomain, "example.org");
                await using var database = environment.Factory.CreateDbContext();
                var otherId = Guid.NewGuid();
                _ = database.Tenants.Add(new Tenant { Id = otherId, Name = "Other", IsActive = true });
                _ = database.Lookups.Add(new TenantLookup { Source = TenantLookupSource.EmailDomain, Value = TenantLookup.Normalize(TenantLookupSource.EmailDomain, "@EXAMPLE.com"), TenantId = otherId });

                _ = await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
            }

            /// <summary>Blocked or unnormalized values cannot be stored.</summary>
            /// <param name="source">The lookup source.</param>
            /// <param name="value">The stored value.</param>
            /// <returns>The test task.</returns>
            [Theory]
            [InlineData(TenantLookupSource.EmailDomain, "gmail.com")]
            [InlineData(TenantLookupSource.EmailDomain, "mail.hotmail.com")]
            [InlineData(TenantLookupSource.EmailDomain, "Example.com")]
            [InlineData(TenantLookupSource.EmailDomain, "example.com.")]
            [InlineData(TenantLookupSource.Email, "USER@HOTMAIL.COM")]
            [InlineData(TenantLookupSource.Email, "NOT-AN-EMAIL")]
            public async Task RejectsInvalidEmailLookupAsync(TenantLookupSource source, string value)
            {
                await using var environment = new TenantResolutionTestEnvironment(source, LoggerFactory);
                await using var database = environment.Factory.CreateDbContext();
                _ = database.Tenants.Add(new Tenant { Id = TenantResolutionTestEnvironment.TenantId, Name = "Customer", IsActive = true });
                _ = database.Lookups.Add(new TenantLookup { Source = source, Value = value, TenantId = TenantResolutionTestEnvironment.TenantId });

                _ = await Assert.ThrowsAsync<InvalidOperationException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
            }
        }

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
