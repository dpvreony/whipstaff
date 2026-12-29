// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;

namespace Whipstaff.MultiTenancy.Mediator
{
    /// <summary>How often domains are checked.</summary>
    public sealed class DomainVerificationOptions
    {
        /// <summary>Gets or sets how long a passed check lasts before the DNS record is checked again.</summary>
        public TimeSpan RecheckInterval { get; set; } = TimeSpan.FromDays(1);

        /// <summary>Gets or sets how long to wait after a failed check.</summary>
        public TimeSpan RetryInterval { get; set; } = TimeSpan.FromHours(1);
    }
}
