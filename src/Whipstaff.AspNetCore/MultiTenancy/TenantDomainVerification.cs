// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using Whipstaff.Core.Entities;

namespace Whipstaff.MultiTenancy
{
    /// <summary>The verification state of an email domain pinned to a tenant. All times are UTC.</summary>
    public sealed class TenantDomainVerification : IIntId, IModifiable
    {
        /// <inheritdoc />
        public int Id { get; set; }

        /// <summary>Gets or sets the normalized domain.</summary>
        public required string Domain { get; set; }

        /// <summary>Gets or sets the tenant which pinned the domain.</summary>
        public required string TenantId { get; set; }

        /// <summary>Gets or sets the value the tenant has to publish in DNS.</summary>
        public required string Token { get; set; }

        /// <summary>Gets or sets the outcome of the latest attempt.</summary>
        public DomainVerificationStatus Status { get; set; }

        /// <inheritdoc />
        public DateTimeOffset Created { get; set; }

        /// <inheritdoc />
        public DateTimeOffset Modified { get; set; }

        /// <summary>Gets or sets when the latest attempt was recorded.</summary>
        public DateTime? LastAttemptUtc { get; set; }

        /// <summary>Gets or sets when an attempt last passed. It is kept when a later attempt fails.</summary>
        public DateTime? LastVerifiedUtc { get; set; }

        /// <summary>Gets or sets when the domain next needs checking.</summary>
        public DateTime NextCheckDueUtc { get; set; }

        /// <summary>Gets the log of attempts.</summary>
        public ICollection<DomainVerificationAttempt> Attempts { get; } = new List<DomainVerificationAttempt>();
    }
}
