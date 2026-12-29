// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Whipstaff.Abp.AspNetCore.MultiTenancy;
using Whipstaff.Testing.EntityFramework;

namespace Whipstaff.UnitTests.Abp.AspNetCore.MultiTenancy
{
    /// <summary>Creates the ABP tenant lookup database.</summary>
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

        /// <inheritdoc />
        protected override TenantLookupDbContext GetDbContext(DbContextOptions<TenantLookupDbContext> dbContextOptions)
        {
            return new TenantLookupDbContext(dbContextOptions, () => new TenantLookupModelCreator());
        }
    }
}
