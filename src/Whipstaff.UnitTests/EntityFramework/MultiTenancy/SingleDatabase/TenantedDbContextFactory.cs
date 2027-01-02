// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Whipstaff.Testing.EntityFramework;
using Xunit;

namespace Whipstaff.UnitTests.EntityFramework.MultiTenancy.SingleDatabase
{
    /// <summary>Creates contexts for different tenants over one database.</summary>
    internal sealed class TenantedDbContextFactory : AbstractDbContextFactory<TenantedDbContext>
    {
        private readonly ILoggerFactory _loggerFactory;

        /// <summary>
        /// Initializes a new instance of the <see cref="TenantedDbContextFactory"/> class.
        /// </summary>
        /// <param name="connection">The database connection.</param>
        /// <param name="loggerFactory">The logger factory.</param>
        public TenantedDbContextFactory(SqliteConnection connection, ILoggerFactory loggerFactory)
            : base(connection, loggerFactory)
        {
            _loggerFactory = loggerFactory;
        }

        /// <summary>Gets the first tenant.</summary>
        public static Guid FirstTenant { get; } = Guid.Parse("e43f729c-dc7b-4e84-9fd8-682b3d01d93e");

        /// <summary>Gets the second tenant.</summary>
        public static Guid SecondTenant { get; } = Guid.Parse("9232d548-f503-4635-a6bf-6c185db7e46f");

        /// <summary>Gets or sets the tenant of the next context created.</summary>
        public Guid Tenant { get; set; } = FirstTenant;

        /// <summary>Adds a row owned by a tenant, leaving the factory set to the first tenant.</summary>
        /// <param name="tenantId">The owning tenant.</param>
        /// <returns>The ID of the row.</returns>
        public async Task<int> SeedAsync(Guid tenantId)
        {
            Tenant = tenantId;
            await using var database = CreateDbContext();
            var document = new TenantedDbContext.Document { TenantId = tenantId, Title = "Original" };
            _ = await database.Documents.AddAsync(document, TestContext.Current.CancellationToken);
            _ = await database.SaveChangesAsync(TestContext.Current.CancellationToken);
            Tenant = FirstTenant;
            return document.Id;
        }

        /// <inheritdoc />
        protected override TenantedDbContext GetDbContext(DbContextOptions<TenantedDbContext> dbContextOptions)
        {
            return new TenantedDbContext(dbContextOptions, Tenant, _loggerFactory);
        }
    }
}
