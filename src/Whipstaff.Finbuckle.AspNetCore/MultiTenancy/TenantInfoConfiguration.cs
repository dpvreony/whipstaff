// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using Finbuckle.MultiTenant.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Whipstaff.Finbuckle.AspNetCore.MultiTenancy
{
    /// <summary>Entity type configuration for <see cref="TenantInfo"/>. Derive to make provider specific changes.</summary>
    public class TenantInfoConfiguration : IEntityTypeConfiguration<TenantInfo>
    {
        /// <inheritdoc />
        public virtual void Configure(EntityTypeBuilder<TenantInfo> builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            _ = builder.Property(x => x.Id).HasMaxLength(128);
            _ = builder.Property(x => x.Identifier).HasMaxLength(128);
        }
    }
}
