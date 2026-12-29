// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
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
            foreach (var entry in GetPinChanges(context))
            {
                var pin = _domainPin(entry.Entity)!.Value;
                var existing = context.Set<TenantDomainVerification>().SingleOrDefault(x => x.Domain == pin.Domain);
                Apply(context, entry.State, pin, existing);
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
            foreach (var entry in GetPinChanges(context))
            {
                var pin = _domainPin(entry.Entity)!.Value;
                var existing = await context.Set<TenantDomainVerification>()
                    .SingleOrDefaultAsync(x => x.Domain == pin.Domain, cancellationToken)
                    .ConfigureAwait(false);
                Apply(context, entry.State, pin, existing);
            }

            return result;
        }

        private static void Apply(
            DbContext context,
            EntityState state,
            (string Domain, string TenantId) pin,
            TenantDomainVerification? existing)
        {
            if (state == EntityState.Modified && existing?.TenantId == pin.TenantId)
            {
                return;
            }

            // A new or moved pin starts again, so an earlier result can never verify it.
            if (existing != null)
            {
                _ = context.Remove(existing);
            }

            if (state == EntityState.Deleted)
            {
                return;
            }

            var now = DateTime.UtcNow;
            _ = context.Add(new TenantDomainVerification
            {
                Id = Guid.NewGuid(),
                Domain = pin.Domain,
                TenantId = pin.TenantId,
                Token = RandomNumberGenerator.GetHexString(32, true),
                Status = DomainVerificationStatus.Pending,
                CreatedUtc = now,
                NextCheckDueUtc = now,
            });
        }

        private EntityEntry[] GetPinChanges(DbContext context)
        {
            return context.ChangeTracker.Entries()
                .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
                    && _domainPin(entry.Entity) != null)
                .ToArray();
        }
    }
}
