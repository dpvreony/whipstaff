// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using global::Mediator;
using Microsoft.EntityFrameworkCore;

namespace Whipstaff.MultiTenancy.Mediator
{
    /// <summary>Handles <see cref="GetPendingDomainVerificationsQuery"/>.</summary>
    public sealed class GetPendingDomainVerificationsQueryHandler : IQueryHandler<GetPendingDomainVerificationsQuery, IReadOnlyList<PendingDomainVerification>>
    {
        private readonly IDomainVerificationDbContext _dbContext;
        private readonly TimeProvider _timeProvider;

        /// <summary>Initializes a new instance of the <see cref="GetPendingDomainVerificationsQueryHandler"/> class.</summary>
        /// <param name="dbContext">The lookup database.</param>
        /// <param name="timeProvider">The clock.</param>
        public GetPendingDomainVerificationsQueryHandler(IDomainVerificationDbContext dbContext, TimeProvider timeProvider)
        {
            ArgumentNullException.ThrowIfNull(dbContext);
            ArgumentNullException.ThrowIfNull(timeProvider);
            _dbContext = dbContext;
            _timeProvider = timeProvider;
        }

        /// <inheritdoc />
        public async ValueTask<IReadOnlyList<PendingDomainVerification>> Handle(GetPendingDomainVerificationsQuery query, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(query);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(query.BatchSize);
            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var pinned = _dbContext.PinnedEmailDomains;
            return await _dbContext.DomainVerifications
                .AsNoTracking()
                .Where(x => x.NextCheckDueUtc <= now && pinned.Contains(x.Domain))
                .OrderBy(x => x.NextCheckDueUtc)
                .Take(query.BatchSize)
                .Select(x => new PendingDomainVerification(x.Id, x.Domain, x.TenantId, x.Token, x.LastVerifiedUtc == null, x.LastAttemptUtc))
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
        }
    }
}
