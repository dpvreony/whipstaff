// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Whipstaff.MultiTenancy
{
    /// <summary>Stops lookup databases storing blocked or ambiguously written email domains.</summary>
    public sealed class EmailDomainSaveChangesInterceptor : SaveChangesInterceptor
    {
        private readonly Func<object, (string Value, bool IsDomain)?> _emailKey;

        /// <summary>Initializes a new instance of the <see cref="EmailDomainSaveChangesInterceptor"/> class.</summary>
        /// <param name="emailKey">Gets the email address or domain held by a lookup entity, or null for other entities.</param>
        public EmailDomainSaveChangesInterceptor(Func<object, (string Value, bool IsDomain)?> emailKey)
        {
            ArgumentNullException.ThrowIfNull(emailKey);
            _emailKey = emailKey;
        }

        /// <inheritdoc />
        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
        {
            ArgumentNullException.ThrowIfNull(eventData);
            var context = eventData.Context!;
            foreach (var candidates in GetDomainsToCheck(context))
            {
                ThrowIfBlocked(context.Set<BlockedEmailDomain>().Any(x => candidates.Contains(x.Domain)));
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
            foreach (var candidates in GetDomainsToCheck(context))
            {
                ThrowIfBlocked(await context.Set<BlockedEmailDomain>()
                    .AnyAsync(x => candidates.Contains(x.Domain), cancellationToken)
                    .ConfigureAwait(false));
            }

            return result;
        }

        private static void ThrowIfBlocked(bool blocked)
        {
            if (blocked)
            {
                throw new InvalidOperationException("The email domain is blocked.");
            }
        }

        private static void ThrowIfNotNormalized(string domain)
        {
            if (!string.Equals(domain, EmailDomains.Normalize(domain), StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Email domains must be stored normalized: '{domain}'.");
            }
        }

        private List<string[]> GetDomainsToCheck(DbContext context)
        {
            var entities = context.ChangeTracker.Entries()
                .Where(entry => entry.State is EntityState.Added or EntityState.Modified)
                .Select(entry => entry.Entity)
                .ToArray();

            var pendingBlocks = new HashSet<string>(StringComparer.Ordinal);
            foreach (var domain in entities.OfType<BlockedEmailDomain>().Select(blocked => blocked.Domain))
            {
                ThrowIfNotNormalized(domain);
                _ = pendingBlocks.Add(domain);
            }

            var result = new List<string[]>();
            foreach (var entity in entities)
            {
                if (_emailKey(entity) is not { } key)
                {
                    continue;
                }

                if (key.IsDomain)
                {
                    ThrowIfNotNormalized(key.Value);
                }

                var domain = (key.IsDomain ? key.Value : EmailDomains.FromAddress(key.Value))
                    ?? throw new InvalidOperationException("A valid email address is required.");
                var candidates = EmailDomains.WithParents(domain);
                ThrowIfBlocked(candidates.Any(pendingBlocks.Contains));
                result.Add(candidates);
            }

            return result;
        }
    }
}
