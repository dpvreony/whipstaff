// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using Microsoft.EntityFrameworkCore;
using Whipstaff.EntityFramework.ModelCreation;
using Whipstaff.MultiTenancy;

namespace Whipstaff.Finbuckle.AspNetCore.MultiTenancy
{
    /// <summary>
    /// The default model of <see cref="TenantLookupDbContext"/>. Register another
    /// <see cref="IModelCreator{TDbContext}"/> to make provider specific changes.
    /// </summary>
    public sealed class TenantLookupModelCreator : IModelCreator<TenantLookupDbContext>
    {
        /// <inheritdoc />
        public void CreateModel(ModelBuilder modelBuilder)
        {
            ArgumentNullException.ThrowIfNull(modelBuilder);
            _ = modelBuilder.ApplyConfiguration(new BlockedEmailDomainConfiguration());
            _ = modelBuilder.ApplyConfiguration(new TenantDomainVerificationConfiguration());
            _ = modelBuilder.ApplyConfiguration(new DomainVerificationAttemptConfiguration());
            _ = modelBuilder.ApplyConfiguration(new TenantInfoConfiguration());
            _ = modelBuilder.ApplyConfiguration(new TenantLookupConfiguration());
        }
    }
}
