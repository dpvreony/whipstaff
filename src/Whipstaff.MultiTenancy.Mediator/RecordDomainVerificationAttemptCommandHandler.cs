// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using global::Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Whipstaff.MultiTenancy.Mediator
{
    /// <summary>Handles <see cref="RecordDomainVerificationAttemptCommand"/>.</summary>
    public sealed class RecordDomainVerificationAttemptCommandHandler : ICommandHandler<RecordDomainVerificationAttemptCommand, bool>
    {
        private readonly IDomainVerificationDbContext _dbContext;
        private readonly TimeProvider _timeProvider;
        private readonly IOptions<DomainVerificationOptions> _options;

        /// <summary>Initializes a new instance of the <see cref="RecordDomainVerificationAttemptCommandHandler"/> class.</summary>
        /// <param name="dbContext">The lookup database.</param>
        /// <param name="timeProvider">The clock.</param>
        /// <param name="options">The check intervals.</param>
        public RecordDomainVerificationAttemptCommandHandler(
            IDomainVerificationDbContext dbContext,
            TimeProvider timeProvider,
            IOptions<DomainVerificationOptions> options)
        {
            ArgumentNullException.ThrowIfNull(dbContext);
            ArgumentNullException.ThrowIfNull(timeProvider);
            ArgumentNullException.ThrowIfNull(options);
            _dbContext = dbContext;
            _timeProvider = timeProvider;
            _options = options;
        }

        /// <inheritdoc />
        public async ValueTask<bool> Handle(RecordDomainVerificationAttemptCommand command, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(command);
            var pinned = _dbContext.PinnedEmailDomains;
            var verification = await _dbContext.DomainVerifications
                .SingleOrDefaultAsync(x => x.Id == command.VerificationId && pinned.Contains(x.Domain), cancellationToken)
                .ConfigureAwait(false);
            if (verification == null)
            {
                return false;
            }

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var options = _options.Value;
            verification.LastAttemptUtc = now;
            if (command.Passed)
            {
                verification.Status = DomainVerificationStatus.Verified;
                verification.LastVerifiedUtc = now;
                verification.NextCheckDueUtc = now + options.RecheckInterval;
            }
            else
            {
                verification.Status = DomainVerificationStatus.Failed;
                verification.NextCheckDueUtc = now + options.RetryInterval;
            }

            var detail = command.Detail;
            _ = await _dbContext.DomainVerificationAttempts.AddAsync(
                new DomainVerificationAttempt
                {
                    Id = Guid.NewGuid(),
                    VerificationId = verification.Id,
                    AttemptedUtc = now,
                    Passed = command.Passed,
                    Detail = detail?.Length > 1000 ? detail[..1000] : detail,
                },
                cancellationToken).ConfigureAwait(false);
            _ = await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
    }
}
