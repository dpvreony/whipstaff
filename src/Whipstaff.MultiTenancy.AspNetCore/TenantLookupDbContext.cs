// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Whipstaff.EntityFramework.ModelCreation;
using Whipstaff.MultiTenancy;
using Whipstaff.MultiTenancy.Internal;

namespace Whipstaff.MultiTenancy.AspNetCore
{
    /// <summary>A host-level database containing tenants and their lookup keys.</summary>
    public sealed class TenantLookupDbContext : DbContext, IDomainVerificationDbContext
    {
        private readonly Func<IModelCreator<TenantLookupDbContext>> _modelCreatorFunc;

        /// <summary>Initializes a new instance of the <see cref="TenantLookupDbContext"/> class.</summary>
        /// <param name="options">Database options.</param>
        /// <param name="modelCreatorFunc">Builds the database model, allowing provider specific changes.</param>
        public TenantLookupDbContext(
            DbContextOptions<TenantLookupDbContext> options,
            Func<IModelCreator<TenantLookupDbContext>> modelCreatorFunc)
            : base(options)
        {
            ArgumentNullException.ThrowIfNull(modelCreatorFunc);
            _modelCreatorFunc = modelCreatorFunc;
        }

        /// <summary>Gets the tenants.</summary>
        public DbSet<Tenant> Tenants => Set<Tenant>();

        /// <summary>Gets the tenant resolution keys.</summary>
        public DbSet<TenantLookup> Lookups => Set<TenantLookup>();

        /// <summary>Gets the email domains which no tenant may use.</summary>
        public DbSet<BlockedEmailDomain> BlockedEmailDomains => Set<BlockedEmailDomain>();

        /// <inheritdoc />
        public DbSet<TenantDomainVerification> DomainVerifications => Set<TenantDomainVerification>();

        /// <inheritdoc />
        public DbSet<DomainVerificationAttempt> DomainVerificationAttempts => Set<DomainVerificationAttempt>();

        /// <inheritdoc />
        public IQueryable<string> PinnedEmailDomains => Lookups.Where(x => x.Source == TenantLookupSource.EmailDomain).Select(x => x.Value);

        /// <summary>Decides whether the user's email claim may be used for the tenant it matched.</summary>
        internal async Task<bool> IsEmailTrustedAsync(HttpContext context, string email, int tenantId, CancellationToken cancellationToken)
        {
            var domain = EmailDomains.FromAddress(email);
            if (domain == null)
            {
                return false;
            }

            var candidates = EmailDomains.WithParents(domain);
            if (await BlockedEmailDomains.AnyAsync(x => candidates.Contains(x.Domain), cancellationToken).ConfigureAwait(false))
            {
                return false;
            }

            if (!TenantKeyReader.HasEntraTenantId(context))
            {
                return true;
            }

            // Any directory's administrator can set an email claim, so the directory must belong to the tenant too.
            var directory = TenantKeyReader.Read(context, false, true, null);
            if (directory == null)
            {
                return false;
            }

            var normalized = TenantKeyReader.Normalize(directory, false, true);
            if (await IsDirectoryOfTenantAsync(normalized, tenantId, cancellationToken).ConfigureAwait(false))
            {
                return true;
            }

            var registration = context.RequestServices.GetService<EntraDirectoryAutoRegistration>();
            if (registration == null ||
                !TenantKeyReader.IsEmailDomainOwnerDirectory(context, email) ||
                !await Lookups.AnyAsync(x => x.Source == TenantLookupSource.EmailDomain && x.Value == domain && x.TenantId == tenantId, cancellationToken).ConfigureAwait(false) ||
                await Lookups.AnyAsync(x => x.Source == TenantLookupSource.EntraTenantId && x.Value == normalized, cancellationToken).ConfigureAwait(false))
            {
                return false;
            }

            var lookup = new TenantLookup { Source = TenantLookupSource.EntraTenantId, Value = normalized, TenantId = tenantId };
            _ = await Lookups.AddAsync(lookup, cancellationToken).ConfigureAwait(false);
            try
            {
                _ = await SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (DbUpdateException)
            {
                // Another request may have registered the directory first.
                Entry(lookup).State = EntityState.Detached;
                return await IsDirectoryOfTenantAsync(normalized, tenantId, cancellationToken).ConfigureAwait(false);
            }

            registration.LogRegistered(normalized, tenantId.ToString(CultureInfo.InvariantCulture), domain);
            return true;
        }

        /// <inheritdoc />
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            ArgumentNullException.ThrowIfNull(optionsBuilder);
            base.OnConfiguring(optionsBuilder);
            _ = optionsBuilder.AddInterceptors(new EmailDomainSaveChangesInterceptor(entity => entity is TenantLookup { Source: TenantLookupSource.Email or TenantLookupSource.EmailDomain } lookup
                ? (lookup.Value, lookup.Source == TenantLookupSource.EmailDomain)
                : null));
            _ = optionsBuilder.AddInterceptors(new DomainVerificationSaveChangesInterceptor(entity => entity is TenantLookup { Source: TenantLookupSource.EmailDomain } lookup
                ? (lookup.Value, lookup.TenantId.ToString(CultureInfo.InvariantCulture))
                : null));
            _ = optionsBuilder.AddInterceptors(new EntityTimestampSaveChangesInterceptor());
        }

        /// <inheritdoc />
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            ArgumentNullException.ThrowIfNull(modelBuilder);
            base.OnModelCreating(modelBuilder);
            _modelCreatorFunc().CreateModel(modelBuilder);
        }

        private Task<bool> IsDirectoryOfTenantAsync(string directory, int tenantId, CancellationToken cancellationToken)
        {
            return Lookups.AnyAsync(x => x.Source == TenantLookupSource.EntraTenantId && x.Value == directory && x.TenantId == tenantId, cancellationToken);
        }
    }
}
