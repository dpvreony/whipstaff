// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using Whipstaff.Core.Entities;

namespace Whipstaff.EntityFramework.MultiTenancy.SingleDatabase
{
    /// <summary>
    /// Intercepts save changes operations to enforce tenant constraints.
    /// </summary>
    /// <typeparam name="TTenantType">The type of the tenant id.</typeparam>
    public sealed partial class TenantGuardSaveChangesInterceptor<TTenantType> : SaveChangesInterceptor
        where TTenantType : struct
    {
        private readonly ITenantIdentifierProvider<TTenantType> _tenantIdentifierProvider;
        private readonly ILogger<TenantGuardSaveChangesInterceptor<TTenantType>> _logger;

        /// <summary>
        /// Initializes a new instance of the <see cref="TenantGuardSaveChangesInterceptor{TTenantType}"/> class.
        /// </summary>
        /// <param name="tenantIdentifierProvider">The tenant identifier provider.</param>
        /// <param name="logger">The logger.</param>
        public TenantGuardSaveChangesInterceptor(ITenantIdentifierProvider<TTenantType> tenantIdentifierProvider, ILogger<TenantGuardSaveChangesInterceptor<TTenantType>> logger)
        {
            ArgumentNullException.ThrowIfNull(tenantIdentifierProvider);
            ArgumentNullException.ThrowIfNull(logger);
            _tenantIdentifierProvider = tenantIdentifierProvider;
            _logger = logger;
        }

        /// <inheritdoc/>
        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
        {
            ArgumentNullException.ThrowIfNull(eventData);
            Guard(eventData.Context);
            return result;
        }

        /// <inheritdoc/>
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // A DbContext is not thread safe, so the change tracker is inspected on the calling thread.
            return new ValueTask<InterceptionResult<int>>(SavingChanges(eventData, result));
        }

        [LoggerMessage(
            EventId = 25,
            Level = LogLevel.Error,
            Message = "Tenant ID mismatch. Entity Tenant ID: {EntityTenantId}, Provider Tenant ID: {ProviderTenantId}")]
        private static partial void LogTenantMismatch(
            ILogger logger,
            TTenantType entityTenantId,
            TTenantType providerTenantId);

        private void Guard(DbContext? context)
        {
            if (context == null)
            {
                return;
            }

            foreach (var entry in context.ChangeTracker.Entries())
            {
                if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)
                    || entry.Entity is not ITenantId<TTenantType>)
                {
                    continue;
                }

                var tenantId = _tenantIdentifierProvider.TenantId;
                if (tenantId.Equals(default(TTenantType)))
                {
                    throw new InvalidOperationException("No tenant has been set.");
                }

                var property = entry.Property(nameof(ITenantId<TTenantType>.TenantId));
                if (!property.Metadata.IsConcurrencyToken)
                {
                    throw new InvalidOperationException($"Tenant isolation is not configured. Call {nameof(TenantIsolationModelBuilderExtensions.ApplyTenantIsolation)} in OnModelCreating.");
                }

                Verify((TTenantType)property.CurrentValue!, tenantId);
                if (entry.State != EntityState.Added)
                {
                    Verify((TTenantType)property.OriginalValue!, tenantId);
                }
            }
        }

        private void Verify(TTenantType entityTenantId, TTenantType providerTenantId)
        {
            if (!entityTenantId.Equals(providerTenantId))
            {
                LogTenantMismatch(_logger, entityTenantId, providerTenantId);
                throw new InvalidOperationException("Tenant ID mismatch.");
            }
        }
    }
}
