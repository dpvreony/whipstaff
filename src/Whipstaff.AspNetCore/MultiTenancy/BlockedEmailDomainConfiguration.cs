// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Whipstaff.MultiTenancy
{
    /// <summary>Entity type configuration for <see cref="BlockedEmailDomain"/>. Derive to make provider specific changes.</summary>
    public class BlockedEmailDomainConfiguration : CreateableEntityTypeConfiguration<BlockedEmailDomain>
    {
        /// <inheritdoc />
        public override void Configure(EntityTypeBuilder<BlockedEmailDomain> builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            base.Configure(builder);
            _ = builder.HasIndex(x => x.Domain).IsUnique();
            _ = builder.Property(x => x.Domain).HasMaxLength(253);
            _ = builder.HasData(EmailDomains.DefaultBlockedSeed());
        }
    }
}
