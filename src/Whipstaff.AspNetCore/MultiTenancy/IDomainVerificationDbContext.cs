// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace Whipstaff.MultiTenancy
{
    /// <summary>A lookup database which tracks domain verification.</summary>
    public interface IDomainVerificationDbContext
    {
        /// <summary>Gets the domain verifications.</summary>
        DbSet<TenantDomainVerification> DomainVerifications { get; }

        /// <summary>Gets the log of verification attempts.</summary>
        DbSet<DomainVerificationAttempt> DomainVerificationAttempts { get; }

        /// <summary>Gets the email domains which are currently pinned to a tenant.</summary>
        IQueryable<string> PinnedEmailDomains { get; }

        /// <summary>Saves the changes.</summary>
        /// <param name="cancellationToken">A cancellation token.</param>
        /// <returns>The number of rows written.</returns>
        Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    }
}
