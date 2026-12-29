// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace Whipstaff.MultiTenancy
{
    /// <summary>The outcome of the latest verification of a tenant's domain.</summary>
    public enum DomainVerificationStatus
    {
        /// <summary>No status.</summary>
        None = 0,

        /// <summary>Onboarding: no attempt has been made.</summary>
        Pending = 1,

        /// <summary>The latest attempt passed.</summary>
        Verified = 2,

        /// <summary>The latest attempt failed.</summary>
        Failed = 3,
    }
}
