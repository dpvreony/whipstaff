// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Whipstaff.MultiTenancy
{
    /// <summary>Entity type configuration for <see cref="TenantDomainVerification"/>. Derive to make provider specific changes.</summary>
    public class TenantDomainVerificationConfiguration : CreateableEntityTypeConfiguration<TenantDomainVerification>
    {
        /// <inheritdoc />
        public override void Configure(EntityTypeBuilder<TenantDomainVerification> builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            base.Configure(builder);
            _ = builder.Property(x => x.Domain).HasMaxLength(253);
            _ = builder.Property(x => x.TenantId).HasMaxLength(128);
            _ = builder.Property(x => x.Token).HasMaxLength(64);
            _ = builder.HasIndex(x => x.Domain).IsUnique();
            _ = builder.HasIndex(x => x.NextCheckDueUtc);
            _ = builder.HasMany(x => x.Attempts)
                .WithOne()
                .HasForeignKey(x => x.VerificationId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
