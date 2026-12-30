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
                const int otherId = 2;
                _ = await database.Tenants.AddAsync(new Tenant { Id = otherId, Name = "Other", IsActive = true }, TestContext.Current.CancellationToken);
                _ = await database.Lookups.AddAsync(new TenantLookup { Source = TenantLookupSource.EmailDomain, Value = TenantLookup.Normalize(TenantLookupSource.EmailDomain, "@EXAMPLE.com"), TenantId = otherId }, TestContext.Current.CancellationToken);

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
                _ = await database.Tenants.AddAsync(new Tenant { Id = TenantResolutionTestEnvironment.TenantId, Name = "Customer", IsActive = true }, TestContext.Current.CancellationToken);
                _ = await database.Lookups.AddAsync(new TenantLookup { Source = source, Value = value, TenantId = TenantResolutionTestEnvironment.TenantId }, TestContext.Current.CancellationToken);

                _ = await Assert.ThrowsAsync<InvalidOperationException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
            }

            /// <summary>The creation time of an existing record is held at its original value.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task HoldsCreatedAtOriginalValueAsync()
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.Email, LoggerFactory);
                await environment.SeedAsync(TenantLookupSource.Email, "user@example.com");
                await using var database = environment.Factory.CreateDbContext();
                var lookup = await database.Lookups.SingleAsync(TestContext.Current.CancellationToken);

                var original = lookup.Created;

                lookup.Created = original.AddDays(-1);
                _ = await database.SaveChangesAsync(TestContext.Current.CancellationToken);

                Assert.Equal(original, lookup.Created);
                var stored = await database.Lookups.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken);
                Assert.Equal(original, stored.Created);
            }

            /// <summary>Updating a detached record without its creation time keeps the stored one.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task DetachedUpdateKeepsCreatedAsync()
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.Email, LoggerFactory);
                await environment.SeedAsync(TenantLookupSource.Email, "user@example.com");
                var ct = TestContext.Current.CancellationToken;
                await using var database = environment.Factory.CreateDbContext();
                var original = await database.Lookups.AsNoTracking().SingleAsync(ct);

                await using var update = environment.Factory.CreateDbContext();
                _ = update.Lookups.Update(new TenantLookup { Id = original.Id, Source = original.Source, Value = "OTHER@EXAMPLE.COM", TenantId = original.TenantId });
                _ = await update.SaveChangesAsync(ct);

                var stored = await database.Lookups.AsNoTracking().SingleAsync(ct);
                Assert.Equal("OTHER@EXAMPLE.COM", stored.Value);
                Assert.Equal(original.Created, stored.Created);
                Assert.True(stored.Modified > original.Modified);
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
                _ = await database.Lookups.AddAsync(new TenantLookup { Source = TenantLookupSource.Email, Value = TenantLookup.Normalize(TenantLookupSource.Email, "USER@example.com"), TenantId = TenantResolutionTestEnvironment.TenantId }, TestContext.Current.CancellationToken);
                _ = await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
            }

            /// <summary>A lookup cannot refer to a nonexistent tenant.</summary>
            /// <returns>The test task.</returns>
            [Fact]
            public async Task MissingTenantForeignKeyFailsAsync()
            {
                await using var environment = new TenantResolutionTestEnvironment(TenantLookupSource.Email, LoggerFactory);
                await using var database = environment.Factory.CreateDbContext();
                _ = await database.Lookups.AddAsync(new TenantLookup { Source = TenantLookupSource.Email, Value = TenantLookup.Normalize(TenantLookupSource.Email, "user@example.com"), TenantId = TenantResolutionTestEnvironment.TenantId }, TestContext.Current.CancellationToken);
                _ = await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
            }
        }
    }
}
