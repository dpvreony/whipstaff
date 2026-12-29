// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Whipstaff.Core.Entities;

namespace Whipstaff.MultiTenancy
{
    /// <summary>Base configuration for entities which record when they were created.</summary>
    /// <typeparam name="TEntity">The entity type.</typeparam>
    public abstract class CreateableEntityTypeConfiguration<TEntity> : IEntityTypeConfiguration<TEntity>
        where TEntity : class, ICreateable
    {
        /// <inheritdoc />
        public virtual void Configure(EntityTypeBuilder<TEntity> builder)
        {
            ArgumentNullException.ThrowIfNull(builder);

            // An update never writes the creation time.
            builder.Property<DateTimeOffset>(nameof(ICreateable.Created)).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);
        }
    }
}
