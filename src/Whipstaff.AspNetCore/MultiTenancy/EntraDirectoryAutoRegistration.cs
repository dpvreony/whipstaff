// Copyright (c) 2022 DHGMS Solutions and Contributors. All rights reserved.
// This file is licensed to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using Microsoft.Extensions.Logging;

namespace Whipstaff.MultiTenancy
{
    /// <summary>Its registration enables adding Entra ID directories to tenants which pin the user's email domain.</summary>
    public sealed class EntraDirectoryAutoRegistration
    {
        private static readonly Action<ILogger, string, string, string, Exception?> Registered = LoggerMessage.Define<string, string, string>(
            LogLevel.Warning,
            new EventId(4, nameof(Registered)),
            "Registered Entra ID directory {DirectoryId} to tenant {TenantId} from verified email domain {Domain}.");

        private readonly ILogger<EntraDirectoryAutoRegistration> _logger;

        /// <summary>Initializes a new instance of the <see cref="EntraDirectoryAutoRegistration"/> class.</summary>
        /// <param name="logger">The logger.</param>
        public EntraDirectoryAutoRegistration(ILogger<EntraDirectoryAutoRegistration> logger)
        {
            ArgumentNullException.ThrowIfNull(logger);
            _logger = logger;
        }

        /// <summary>Records that a directory was registered.</summary>
        /// <param name="directoryId">The Entra ID directory.</param>
        /// <param name="tenantId">The tenant.</param>
        /// <param name="domain">The pinned email domain.</param>
        public void LogRegistered(string directoryId, string tenantId, string domain)
        {
            Registered(_logger, directoryId, tenantId, domain, null);
        }
    }
}
