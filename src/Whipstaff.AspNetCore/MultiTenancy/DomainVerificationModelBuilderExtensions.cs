// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using Microsoft.EntityFrameworkCore;

namespace Whipstaff.MultiTenancy
{
    /// <summary>Configures the domain verification tables.</summary>
    public static class DomainVerificationModelBuilderExtensions
    {
        /// <summary>Adds the domain verification and attempt log tables to a model.</summary>
        /// <param name="modelBuilder">The model builder.</param>
        /// <returns>The original model builder.</returns>
        public static ModelBuilder ApplyDomainVerification(this ModelBuilder modelBuilder)
        {
            ArgumentNullException.ThrowIfNull(modelBuilder);
            var verification = modelBuilder.Entity<TenantDomainVerification>();
            _ = verification.Property(x => x.Domain).HasMaxLength(253);
            _ = verification.Property(x => x.TenantId).HasMaxLength(128);
            _ = verification.Property(x => x.Token).HasMaxLength(64);
            _ = verification.HasIndex(x => x.Domain).IsUnique();
            _ = verification.HasIndex(x => x.NextCheckDueUtc);
            _ = verification.HasMany(x => x.Attempts)
                .WithOne()
                .HasForeignKey(x => x.VerificationId)
                .OnDelete(DeleteBehavior.Cascade);
            _ = modelBuilder.Entity<DomainVerificationAttempt>().Property(x => x.Detail).HasMaxLength(1000);
            return modelBuilder;
        }
    }
}
