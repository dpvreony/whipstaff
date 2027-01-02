// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Whipstaff.MultiTenancy;

namespace Whipstaff.Finbuckle.AspNetCore.MultiTenancy
{
    /// <summary>Entity type configuration for <see cref="TenantLookup"/>. Derive to make provider specific changes.</summary>
    public class TenantLookupConfiguration : CreateableEntityTypeConfiguration<TenantLookup>
    {
        /// <inheritdoc />
        public override void Configure(EntityTypeBuilder<TenantLookup> builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            base.Configure(builder);
            _ = builder.HasIndex(x => new { x.Source, x.Value }).IsUnique();
            _ = builder.Property(x => x.Value).HasMaxLength(320);
            _ = builder.Property(x => x.TenantId).HasMaxLength(128);
            _ = builder
                .HasOne(x => x.Tenant)
                .WithMany()
                .HasForeignKey(x => x.TenantId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
