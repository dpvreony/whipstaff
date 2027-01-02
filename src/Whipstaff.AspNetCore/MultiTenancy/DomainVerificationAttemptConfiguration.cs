// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Whipstaff.MultiTenancy
{
    /// <summary>Entity type configuration for <see cref="DomainVerificationAttempt"/>. Derive to make provider specific changes.</summary>
    public class DomainVerificationAttemptConfiguration : CreateableEntityTypeConfiguration<DomainVerificationAttempt>
    {
        /// <inheritdoc />
        public override void Configure(EntityTypeBuilder<DomainVerificationAttempt> builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            base.Configure(builder);
            _ = builder.Property(x => x.Detail).HasMaxLength(1000);
        }
    }
}
