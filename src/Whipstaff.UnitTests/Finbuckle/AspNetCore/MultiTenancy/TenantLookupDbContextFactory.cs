// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Threading.Tasks;
using Finbuckle.MultiTenant.Abstractions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Whipstaff.Finbuckle.AspNetCore.MultiTenancy;
using Whipstaff.Testing.EntityFramework;
using Xunit;

namespace Whipstaff.UnitTests.Finbuckle.AspNetCore.MultiTenancy
{
    /// <summary>Creates and seeds the Finbuckle tenant lookup database.</summary>
    internal sealed class TenantLookupDbContextFactory : AbstractDbContextFactory<TenantLookupDbContext>
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TenantLookupDbContextFactory"/> class.
        /// </summary>
        /// <param name="connection">The database connection.</param>
        /// <param name="loggerFactory">The logger factory.</param>
        public TenantLookupDbContextFactory(SqliteConnection connection, ILoggerFactory loggerFactory)
            : base(connection, loggerFactory)
        {
        }

        /// <summary>Adds a tenant and a lookup entry for it.</summary>
        /// <param name="source">The lookup source.</param>
        /// <param name="value">The lookup value.</param>
        /// <returns>The seeding task.</returns>
        public async Task SeedAsync(TenantLookupSource source, string value)
        {
            await using var database = CreateDbContext();
            _ = await database.TenantInfo.AddAsync(new TenantInfo { Id = "tenant-1", Identifier = "canonical", Name = "Tenant" }, TestContext.Current.CancellationToken);
            _ = await database.Lookups.AddAsync(new TenantLookup { Source = source, Value = TenantLookup.Normalize(source, value), TenantId = "tenant-1" }, TestContext.Current.CancellationToken);
            _ = await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        /// <inheritdoc />
        protected override TenantLookupDbContext GetDbContext(DbContextOptions<TenantLookupDbContext> dbContextOptions)
        {
            return new TenantLookupDbContext(dbContextOptions, () => new TenantLookupModelCreator());
        }
    }
}
