// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Whipstaff.Core.Entities;
using Whipstaff.EntityFramework.MultiTenancy.SingleDatabase;

namespace Whipstaff.UnitTests.EntityFramework.MultiTenancy.SingleDatabase
{
    /// <summary>A shared database containing tenant owned rows.</summary>
    internal sealed class TenantedDbContext : DbContext, ITenantIdentifierProvider<Guid>
    {
        private readonly ILoggerFactory _loggerFactory;
        private readonly bool _isolate;

        /// <summary>
        /// Initializes a new instance of the <see cref="TenantedDbContext"/> class.
        /// </summary>
        /// <param name="options">Database options.</param>
        /// <param name="tenantId">The current tenant.</param>
        /// <param name="loggerFactory">The logger factory.</param>
        /// <param name="isolate">Whether to configure tenant isolation.</param>
        public TenantedDbContext(DbContextOptions<TenantedDbContext> options, Guid tenantId, ILoggerFactory loggerFactory, bool isolate = true)
            : base(options)
        {
            TenantId = tenantId;
            _loggerFactory = loggerFactory;
            _isolate = isolate;
        }

        /// <inheritdoc />
        public Guid TenantId { get; }

        /// <summary>Gets the tenant owned rows.</summary>
        public DbSet<Document> Documents => Set<Document>();

        /// <inheritdoc />
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            _ = optionsBuilder.AddInterceptors(new TenantGuardSaveChangesInterceptor<Guid>(
                this,
                _loggerFactory.CreateLogger<TenantGuardSaveChangesInterceptor<Guid>>()));
        }

        /// <inheritdoc />
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            _ = modelBuilder.Entity<Document>();
            if (_isolate)
            {
                _ = modelBuilder.ApplyTenantIsolation(this);
            }
        }

        /// <summary>A tenant owned row.</summary>
        internal sealed class Document : IGuidTenantId
        {
            /// <summary>Gets or sets the ID.</summary>
            public int Id { get; set; }

            /// <summary>Gets or sets the owning tenant.</summary>
            public Guid TenantId { get; set; }

            /// <summary>Gets or sets the title.</summary>
            public string Title { get; set; } = string.Empty;
        }
    }
}
