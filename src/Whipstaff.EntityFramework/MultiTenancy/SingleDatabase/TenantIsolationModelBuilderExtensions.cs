// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Linq;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Whipstaff.Core.Entities;

namespace Whipstaff.EntityFramework.MultiTenancy.SingleDatabase
{
    /// <summary>
    /// Model configuration for isolating tenants that share a database.
    /// </summary>
    public static class TenantIsolationModelBuilderExtensions
    {
        /// <summary>
        /// The name of the query filter applied to tenant entities.
        /// </summary>
        public const string QueryFilterName = "Whipstaff.Tenant";

        /// <summary>
        /// Restricts queries on every <see cref="ITenantId{T}"/> entity to the current tenant, and makes the tenant id
        /// a concurrency token so updates and deletes cannot affect another tenant's rows.
        /// </summary>
        /// <typeparam name="TTenantId">The type of the tenant id.</typeparam>
        /// <param name="modelBuilder">The model builder. All entity types must already be configured.</param>
        /// <param name="tenantDbContext">The <see cref="DbContext"/> being configured, which supplies the current tenant id.</param>
        /// <returns>The model builder.</returns>
        public static ModelBuilder ApplyTenantIsolation<TTenantId>(
            this ModelBuilder modelBuilder,
            ITenantIdentifierProvider<TTenantId> tenantDbContext)
            where TTenantId : struct
        {
            ArgumentNullException.ThrowIfNull(modelBuilder);
            ArgumentNullException.ThrowIfNull(tenantDbContext);
            if (tenantDbContext is not DbContext)
            {
                // EF only re-evaluates a cached filter per context instance when the value is read from the context.
                throw new ArgumentException("The tenant identifier provider must be the DbContext being configured.", nameof(tenantDbContext));
            }

            const string propertyName = nameof(ITenantId<TTenantId>.TenantId);
            var currentTenantId = Expression.Property(
                Expression.Constant(tenantDbContext, tenantDbContext.GetType()),
                typeof(ITenantId<TTenantId>).GetProperty(propertyName)!);

            foreach (var entityType in modelBuilder.Model.GetEntityTypes().ToArray())
            {
                if (!typeof(ITenantId<TTenantId>).IsAssignableFrom(entityType.ClrType))
                {
                    continue;
                }

                var property = entityType.FindProperty(propertyName)
                    ?? throw new InvalidOperationException($"{entityType.DisplayName()} must map a {propertyName} property.");
                property.IsConcurrencyToken = true;

                // Owned types are filtered through their owner.
                if (entityType.IsOwned())
                {
                    continue;
                }

                if (entityType.BaseType != null)
                {
                    if (!typeof(ITenantId<TTenantId>).IsAssignableFrom(entityType.GetRootType().ClrType))
                    {
                        throw new InvalidOperationException($"{entityType.DisplayName()} cannot be tenant filtered because its root type has no tenant id.");
                    }

                    continue;
                }

                var entity = Expression.Parameter(entityType.ClrType, "entity");
                var entityTenantId = Expression.Call(
                    typeof(EF),
                    nameof(EF.Property),
                    [typeof(TTenantId)],
                    entity,
                    Expression.Constant(propertyName));
                _ = modelBuilder.Entity(entityType.Name).HasQueryFilter(
                    QueryFilterName,
                    Expression.Lambda(Expression.Equal(entityTenantId, currentTenantId), entity));
            }

            return modelBuilder;
        }
    }
}
