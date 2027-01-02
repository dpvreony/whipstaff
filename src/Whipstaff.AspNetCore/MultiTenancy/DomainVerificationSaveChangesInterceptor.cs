// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Whipstaff.MultiTenancy
{
    /// <summary>Keeps a verification record for each pinned email domain, saved together with the pin.</summary>
    public sealed class DomainVerificationSaveChangesInterceptor : SaveChangesInterceptor
    {
        private readonly Func<object, (string Domain, string TenantId)?> _domainPin;

        /// <summary>Initializes a new instance of the <see cref="DomainVerificationSaveChangesInterceptor"/> class.</summary>
        /// <param name="domainPin">Gets the domain and tenant of a pinned domain entity, or null for other entities.</param>
        public DomainVerificationSaveChangesInterceptor(Func<object, (string Domain, string TenantId)?> domainPin)
        {
            ArgumentNullException.ThrowIfNull(domainPin);
            _domainPin = domainPin;
        }

        /// <inheritdoc />
        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
        {
            ArgumentNullException.ThrowIfNull(eventData);
            var context = eventData.Context!;
            foreach (var change in GetPinChanges(context))
            {
                if (change.Before is { } before && before.Domain != change.After?.Domain)
                {
                    Remove(context, context.Set<TenantDomainVerification>().SingleOrDefault(x => x.Domain == before.Domain));
                }

                if (change.After is { } after)
                {
                    Replace(context, change, context.Set<TenantDomainVerification>().SingleOrDefault(x => x.Domain == after.Domain));
                }
            }

            return result;
        }

        /// <inheritdoc />
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(eventData);
            var context = eventData.Context!;
            foreach (var change in GetPinChanges(context))
            {
                if (change.Before is { } before && before.Domain != change.After?.Domain)
                {
                    var old = await context.Set<TenantDomainVerification>()
                        .SingleOrDefaultAsync(x => x.Domain == before.Domain, cancellationToken)
                        .ConfigureAwait(false);
                    Remove(context, old);
                }

                if (change.After is { } after)
                {
                    var current = await context.Set<TenantDomainVerification>()
                        .SingleOrDefaultAsync(x => x.Domain == after.Domain, cancellationToken)
                        .ConfigureAwait(false);
                    Replace(context, change, current);
                }
            }

            return result;
        }

        private static void Remove(DbContext context, TenantDomainVerification? verification)
        {
            if (verification != null)
            {
                _ = context.Remove(verification);
            }
        }

        private static void Replace(DbContext context, PinChange change, TenantDomainVerification? existing)
        {
            var after = change.After!.Value;
            if (change.State == EntityState.Modified && change.Before == change.After && existing?.TenantId == after.TenantId)
            {
                return;
            }

            // A new or moved pin starts again, so an earlier result can never verify it.
            Remove(context, existing);
            _ = context.Add(new TenantDomainVerification
            {
                Domain = after.Domain,
                TenantId = after.TenantId,
                Token = RandomNumberGenerator.GetHexString(32, true),
                Status = DomainVerificationStatus.Pending,
                NextCheckDueUtc = DateTime.UtcNow,
            });
        }

        private PinChange[] GetPinChanges(DbContext context)
        {
            return context.ChangeTracker.Entries()
                .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                .Select(entry => new PinChange(
                    entry.State,
                    entry.State == EntityState.Added ? null : _domainPin(entry.OriginalValues.ToObject()),
                    entry.State == EntityState.Deleted ? null : _domainPin(entry.Entity)))
                .Where(change => change.Before != null || change.After != null)
                .ToArray();
        }

        private readonly record struct PinChange(EntityState State, (string Domain, string TenantId)? Before, (string Domain, string TenantId)? After);
    }
}
