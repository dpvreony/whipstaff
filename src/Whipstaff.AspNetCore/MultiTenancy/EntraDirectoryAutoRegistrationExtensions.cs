// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Whipstaff.MultiTenancy
{
    /// <summary>Registers Entra ID directory auto registration.</summary>
    public static class EntraDirectoryAutoRegistrationExtensions
    {
        /// <summary>
        /// Adds an Entra ID directory to a tenant on first use, when the tenant pins the user's email domain and
        /// the claims show that the directory owns it. Requires the <c>email</c> and <c>xms_edov</c> optional claims.
        /// </summary>
        /// <param name="services">The service collection.</param>
        /// <returns>The same service collection.</returns>
        public static IServiceCollection AddEntraDirectoryAutoRegistration(this IServiceCollection services)
        {
            ArgumentNullException.ThrowIfNull(services);
            _ = services.AddLogging();
            services.TryAddSingleton<EntraDirectoryAutoRegistration>();
            return services;
        }
    }
}
