// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Whipstaff.Core.Entities;

namespace Whipstaff.MultiTenancy
{
    /// <summary>Sets the created and modified times of <see cref="IModifiable"/> entities.</summary>
    public sealed class EntityTimestampSaveChangesInterceptor : SaveChangesInterceptor
    {
        /// <inheritdoc />
        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
        {
            ArgumentNullException.ThrowIfNull(eventData);
            SetTimestamps(eventData.Context!);
            return result;
        }

        /// <inheritdoc />
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(eventData);
            SetTimestamps(eventData.Context!);
            return ValueTask.FromResult(result);
        }

        private static void SetTimestamps(DbContext context)
        {
            var now = DateTimeOffset.UtcNow;
            foreach (var entry in context.ChangeTracker.Entries<IModifiable>())
            {
                if (entry.State == EntityState.Added)
                {
                    if (entry.Entity.Created == default)
                    {
                        entry.Entity.Created = now;
                    }

                    entry.Entity.Modified = entry.Entity.Created;
                }
                else if (entry.State == EntityState.Modified)
                {
                    entry.Entity.Created = entry.OriginalValues.GetValue<DateTimeOffset>(nameof(IModifiable.Created));
                    entry.Entity.Modified = now;
                }
            }
        }
    }
}
