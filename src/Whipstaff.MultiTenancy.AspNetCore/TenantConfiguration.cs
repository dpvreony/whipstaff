// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Whipstaff.MultiTenancy;

namespace Whipstaff.MultiTenancy.AspNetCore
{
    /// <summary>Entity type configuration for <see cref="Tenant"/>. Derive to make provider specific changes.</summary>
    public class TenantConfiguration : CreateableEntityTypeConfiguration<Tenant>
    {
        /// <inheritdoc />
        public override void Configure(EntityTypeBuilder<Tenant> builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            base.Configure(builder);
            _ = builder.HasKey(x => x.Id);
            _ = builder.Property(x => x.Name).HasMaxLength(256).IsRequired();
        }
    }
}
