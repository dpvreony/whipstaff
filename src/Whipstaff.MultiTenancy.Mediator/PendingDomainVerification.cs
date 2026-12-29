// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;

namespace Whipstaff.MultiTenancy.Mediator
{
    /// <summary>A domain which is due a verification check.</summary>
    /// <param name="VerificationId">The identifier to record the result against.</param>
    /// <param name="Domain">The domain to check.</param>
    /// <param name="TenantId">The tenant which pinned the domain.</param>
    /// <param name="Token">The value expected in DNS.</param>
    /// <param name="IsOnboarding">True if the domain has never passed; false if this is a periodic re-check.</param>
    /// <param name="LastAttemptUtc">When the last attempt was recorded.</param>
    public sealed record PendingDomainVerification(
        Guid VerificationId,
        string Domain,
        string TenantId,
        string Token,
        bool IsOnboarding,
        DateTime? LastAttemptUtc);
}
