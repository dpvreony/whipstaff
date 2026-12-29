// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;

namespace Whipstaff.MultiTenancy
{
    /// <summary>A logged run of a domain verification check.</summary>
    public sealed class DomainVerificationAttempt
    {
        /// <summary>Gets or sets the identifier.</summary>
        public Guid Id { get; set; }

        /// <summary>Gets or sets the verification which was checked.</summary>
        public Guid VerificationId { get; set; }

        /// <summary>Gets or sets when the result was recorded, in UTC.</summary>
        public DateTime AttemptedUtc { get; set; }

        /// <summary>Gets or sets a value indicating whether the check passed.</summary>
        public bool Passed { get; set; }

        /// <summary>Gets or sets optional diagnostic text, such as why the check failed.</summary>
        public string? Detail { get; set; }
    }
}
