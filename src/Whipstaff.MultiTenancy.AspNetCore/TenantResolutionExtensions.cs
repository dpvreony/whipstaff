// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Whipstaff.EntityFramework.ModelCreation;
using Whipstaff.EntityFramework.MultiTenancy.SingleDatabase;

namespace Whipstaff.MultiTenancy.AspNetCore
{
    /// <summary>Registers standalone tenant resolution.</summary>
    public static class TenantResolutionExtensions
    {
        /// <summary>Registers the lookup database and request-scoped tenant accessor.</summary>
        /// <param name="services">The application services.</param>
        /// <param name="configureDatabase">Configures the independent host lookup database.</param>
        /// <param name="source">The resolution source.</param>
        /// <param name="hostDomain">The allowed parent domain for host-prefix resolution.</param>
        /// <returns>The original service collection.</returns>
        public static IServiceCollection AddStandaloneTenantResolution(
            this IServiceCollection services,
            Action<DbContextOptionsBuilder> configureDatabase,
            TenantLookupSource source,
            string? hostDomain = null)
        {
            ArgumentNullException.ThrowIfNull(services);
            ArgumentNullException.ThrowIfNull(configureDatabase);
            TenantResolutionOptions.Validate(source, hostDomain);

            _ = services.AddDbContext<TenantLookupDbContext>(configureDatabase);
            services.TryAddSingleton<Func<IModelCreator<TenantLookupDbContext>>>(_ => () => new TenantLookupModelCreator());
            services.TryAddScoped<IDomainVerificationDbContext>(provider => provider.GetRequiredService<TenantLookupDbContext>());
            services.TryAddSingleton(TimeProvider.System);
            _ = services.AddScoped<CurrentTenant>();
            services.TryAddScoped<ITenantIdentifierProvider<int>, CurrentTenantIdentifierProvider>();
            services.TryAddScoped<TenantGuardSaveChangesInterceptor<int>>();
            _ = services.Configure<TenantResolutionOptions>(options =>
            {
                options.Source = source;
                options.HostDomain = hostDomain;
            });
            return services;
        }

        /// <summary>Adds tenant resolution to the request pipeline.</summary>
        /// <param name="app">The application builder.</param>
        /// <returns>The original application builder.</returns>
        public static IApplicationBuilder UseStandaloneTenantResolution(this IApplicationBuilder app)
        {
            ArgumentNullException.ThrowIfNull(app);
            return app.UseMiddleware<TenantResolutionMiddleware>();
        }

        /// <summary>
        /// Rejects authenticated users who do not belong to the resolved tenant with a 403 status. Add this after
        /// tenant resolution, authentication and authorization.
        /// </summary>
        /// <param name="app">The application builder.</param>
        /// <param name="membershipSource">The claim whose lookup rows define membership: Entra tenant ID, email or email domain.</param>
        /// <returns>The original application builder.</returns>
        public static IApplicationBuilder UseStandaloneTenantMembershipValidation(
            this IApplicationBuilder app,
            TenantLookupSource membershipSource)
        {
            ArgumentNullException.ThrowIfNull(app);
            if (membershipSource is not (TenantLookupSource.EntraTenantId or TenantLookupSource.Email or TenantLookupSource.EmailDomain))
            {
                throw new ArgumentOutOfRangeException(nameof(membershipSource));
            }

            return app.UseMiddleware<TenantMembershipMiddleware>(membershipSource);
        }

        /// <summary>Lets an endpoint run without a tenant. Routing must run before tenant resolution.</summary>
        /// <typeparam name="TBuilder">The endpoint builder type.</typeparam>
        /// <param name="builder">The endpoint builder.</param>
        /// <returns>The original endpoint builder.</returns>
        public static TBuilder SkipTenantResolution<TBuilder>(this TBuilder builder)
            where TBuilder : IEndpointConventionBuilder
        {
            ArgumentNullException.ThrowIfNull(builder);
            builder.Add(endpoint => endpoint.Metadata.Add(new SkipTenantResolutionAttribute()));
            return builder;
        }
    }
}
